import http from 'k6/http';
import { check, sleep } from 'k6';
import { Trend, Rate } from 'k6/metrics';

const base = (__ENV.BASE_URL || '').replace(/\/$/, '');
const username = __ENV.LETTERVAULT_USERNAME || '';
const password = __ENV.LETTERVAULT_PASSWORD || '';
if (!base || !username || !password) throw new Error('Set BASE_URL, LETTERVAULT_USERNAME and LETTERVAULT_PASSWORD.');

const dashboardDuration = new Trend('dashboard_duration', true);
const searchDuration = new Trend('search_duration', true);
const createDuration = new Trend('create_duration', true);
const pdfDuration = new Trend('pdf_duration', true);
const failedChecks = new Rate('failed_checks');

export const options = {
  scenarios: {
    normal_workload: {
      executor: 'ramping-vus',
      startVUs: 1,
      stages: [
        { duration: '1m', target: 25 },
        { duration: '2m', target: 100 },
        { duration: '2m', target: 100 },
        { duration: '1m', target: 0 },
      ],
      gracefulRampDown: '30s',
    },
  },
  thresholds: {
    dashboard_duration: ['p(95)<3000'],
    search_duration: ['p(95)<3000'],
    create_duration: ['p(95)<2000'],
    pdf_duration: ['p(95)<5000'],
    failed_checks: ['rate<0.01'],
    http_req_failed: ['rate<0.01'],
  },
};

function tokenFrom(html) {
  const match = html.match(/name="__RequestVerificationToken"[^>]*value="([^"]+)"/);
  return match ? match[1] : '';
}

export function setup() {
  const loginPage = http.get(base + '/Account/Login');
  const loginToken = tokenFrom(loginPage.body || '');
  if (!loginToken) throw new Error('Could not retrieve the login anti-forgery token.');
  const login = http.post(base + '/Account/Login', {
    __RequestVerificationToken: loginToken,
    username,
    password,
  }, { redirects: 0 });
  const authCookie = login.cookies['LetterVault.Auth']?.[0]?.value;
  if (login.status !== 302 || !authCookie) throw new Error('Load-test account login failed.');
  return { authCookie };
}

export default function (data) {
  // Authenticate once in setup and reuse the signed cookie across VUs so the
  // per-IP login throttle is not mistaken for application workload capacity.
  http.cookieJar().set(base, 'LetterVault.Auth', data.authCookie, { path: '/', secure: base.startsWith('https://') });
  const dashboard = http.get(base + '/Dashboard');
  dashboardDuration.add(dashboard.timings.duration);
  const dashboardOk = check(dashboard, { 'dashboard available': r => r.status === 200 });
  failedChecks.add(!dashboardOk);

  const search = http.get(base + '/Letters?q=LOADTEST&status=Approved&page=1');
  searchDuration.add(search.timings.duration);
  const searchOk = check(search, { 'search available': r => r.status === 200 });
  failedChecks.add(!searchOk);
  const letterIdMatch = (search.body || '').match(/href="\\/Letters\\/Details\\/(\\d+)"/);
  if (letterIdMatch) {
    const pdf = http.get(base + '/Letters/Pdf/' + letterIdMatch[1]);
    pdfDuration.add(pdf.timings.duration);
    const pdfOk = check(pdf, { 'approved PDF available': r => r.status === 200 && (r.body || '').startsWith('%PDF') });
    failedChecks.add(!pdfOk);
  } else {
    failedChecks.add(true);
  }

  const createPage = http.get(base + '/Letters/Create');
  const createToken = tokenFrom(createPage.body || '');
  const create = http.post(base + '/Letters/Create', {
    __RequestVerificationToken: createToken,
    LetterDate: new Date().toISOString().slice(0, 10),
    Showroom: __ENV.LETTERVAULT_SHOWROOM || '',
    Department: __ENV.LETTERVAULT_DEPARTMENT || '',
    Subject: 'Load test draft VU ' + __VU + ' iteration ' + __ITER,
    ContentHtml: '<p>Synthetic load-test draft. Safe to archive or delete after testing.</p>',
  }, { redirects: 0 });
  createDuration.add(create.timings.duration);
  const createOk = check(create, { 'draft create accepted': r => r.status === 302 });
  failedChecks.add(!createOk);

  sleep(1);
}
