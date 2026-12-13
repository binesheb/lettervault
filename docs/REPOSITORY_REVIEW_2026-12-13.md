# Repository review — 2026-12-13

Repository: `binesheb/lettervault`
Branch reviewed: `main`
Reviewed commit: `22c528ee71deab6dfffae8fb28b7c93c6ba1d4ed`
Review type: read-only source review; no production host inspection and no application code changed.

## Scope reviewed

Reviewed the complete recursive Git tree and the application source/configuration, including:
- ASP.NET Core startup, authentication, authorization, controllers and Razor views
- Entity Framework Core models, DbContext and database bootstrap/seeding
- Letter access policy and services, reference numbering, PDF generation and audit logging
- Dockerfile, Compose file, installer and environment example
- CI workflow, authorization tests, README and deployment/implementation/access-control documentation
- Production deployment inventory already maintained in this repository

The recursive Git tree response was not truncated.

## Current CI evidence

The latest workflow on the reviewed `main` commit completed successfully:
- .NET restore and Release build
- Authorization policy unit tests
- Installer shell syntax validation
- Docker Compose configuration and container startup smoke test

Workflow run: https://github.com/binesheb/lettervault/actions/runs/49093543615

Important limitation: the smoke test verifies that `/Account/Login` responds. It does not submit login credentials, establish an authenticated session, request `/Letters`, execute the letter-list database query, or verify the rendered Razor page. A passing CI run therefore does not establish that the post-login correspondence page works.

## Finding relevant to the reported blank /Letters page

The application is server-rendered ASP.NET Core MVC with Razor views; `/Letters` maps to `LettersController.Index` and `Views/Letters/Index.cshtml`. The list page does not depend on a client-side SPA or JavaScript framework to render its main content.

After authentication, the Index action:
1. Calls `LetterAccessService.ApplyAsync`.
2. For non-Administrator users, reads active department and showroom assignments from SQL Server and builds the scoped letter query.
3. Applies optional filters, counts records, orders/pages the query, and renders the Razor view.

Consequently, if the login POST succeeds but `/Letters` is completely blank, a server-side HTTP 500 / unhandled exception during authorization-scope lookup, SQL query execution, or Razor rendering is a stronger code-path hypothesis than a client-side rendering failure. This is not a confirmed root cause: no production logs, HTTP status, browser response, or deployed-image source were inspected as part of this review.

### Observability gap

`Program.cs` does not configure a production exception handler or status-code pages. An unhandled exception can therefore fail the request without a useful user-facing diagnostic page. Add structured exception handling and correlation IDs, while ensuring sensitive exception details are logged server-side and never exposed to users.

### Required regression coverage

Extend CI with an authenticated integration test that:
- starts the app against SQL Server;
- signs in using the seeded CI administrator;
- follows the authenticated redirect;
- requests `GET /Letters`;
- asserts HTTP 200 and expected correspondence-list markup;
- exercises a non-Administrator account with assigned department/showroom scope and an account with no assignments;
- verifies the database-backed page renders when the letter table is empty and when it contains records.

The existing policy unit tests are useful but do not exercise MVC, authentication cookies, EF Core SQL translation, or Razor rendering.

## Additional engineering findings

### High priority — production security and operations

1. **HTTP deployment:** the reported production URL uses plain HTTP. Cookie configuration uses `CookieSecurePolicy.SameAsRequest`, so the application does not itself force a secure cookie when accessed over HTTP. Production access should be placed behind HTTPS, with secure cookies and a correctly configured trusted proxy. Do not expose credentials or authenticated sessions over untrusted networks using plain HTTP.
2. **SQL Server edition:** Compose sets `MSSQL_PID: Developer`. The deployment documentation correctly warns that Developer edition is for development/testing and is not licensed for production use. Confirm an appropriate production SQL Server edition/licence before staff rollout.
3. **Schema lifecycle:** startup uses `EnsureCreated` plus hand-written additive SQL in `Program.cs`, not EF Core migrations. This is fragile for long-term upgrades and needs a reviewed migration/adoption plan before production schema evolution.
4. **Production readiness:** HTTPS, backup/restore validation, monitoring, full audit coverage, performance testing and PDF/stationery acceptance are still marked incomplete in `docs/IMPLEMENTATION_STATUS.md`.

### Medium priority — correctness and user experience

1. **Dashboard role UI:** `Views/Dashboard/Index.cshtml` displays the New letter link to every authenticated role, including ReadOnly, while the Create action permits only Administrator/User. ReadOnly users can be shown an action they cannot use.
2. **Legacy HTML trust boundary:** `Views/Letters/Details.cshtml` outputs stored `ContentHtml` with `Html.Raw`. New create/edit paths sanitize content before saving, but legacy records created before sanitization are not re-sanitized at display time. Review/clean existing stored HTML or sanitize on output before relying on this trust boundary.
3. **Logo validation:** upload checks file signatures and size but does not fully decode/re-encode the image. Malformed image payloads may still fail later during PDF generation.
4. **Audit atomicity:** business operations and audit writes are separate saves. If audit persistence fails after the primary operation commits, the request can fail even though the business change was saved.
5. **Reference numbering:** numbering uses the server's current calendar year rather than the letter's entered `LetterDate`. Confirm that this is the intended business rule for backdated or future-dated correspondence. A failed save after number allocation can also leave a gap.

### Documentation / test alignment

- `docs/IMPLEMENTATION_STATUS.md` says the application is an active development build and not a production release; keep that warning visible.
- `docs/ACCESS_CONTROL_TEST_PLAN.md` contains useful required acceptance scenarios, but the current automated suite tests the pure access predicate only. The listed HTTP/EF/Razor integration cases are not yet covered by CI.
- Deployment documentation warns about destructive `docker compose down -v`, describes persistent volumes, and states that the installer does not modify host firewall, reverse proxy, Mailcow or MikroTik settings.

## Recommended order of work

1. Add production-safe exception handling, structured request logging and correlation IDs.
2. Add authenticated MVC integration tests for `/Letters` (administrator and scoped non-admin) and run them in CI.
3. Reproduce the blank page from the exact deployed build using the returned HTTP status and server exception log before changing production.
4. Correct any verified runtime/schema issue, test it against a disposable database, then deploy with an explicit rollback plan.
5. Complete HTTPS/cookie hardening, production SQL licensing, EF migration strategy and backup/restore acceptance before general staff rollout.

## Review boundaries

- This review examined GitHub `main` only. It did not inspect the production host, running container image, live SQL schema/data, reverse proxy, browser console, or server logs.
- No production commands were run.
- No containers, volumes, databases, files, network settings, or host configuration were changed.
- No root cause for the live blank page is claimed.
