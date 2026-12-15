# lettervault — Implementation Roadmap

**Canonical implementation roadmap** · Baseline: 2026-12-14 · **IN PROGRESS — security findings identified**

Repository: `binesheb/lettervault`. This roadmap governs requirements, implementation, security, testing, release and operations. Establish project scope, users, data classes, supported platforms and integrations from repository evidence; unknowns remain NOT ASSESSED.

## Industry baseline

- [NIST SSDF SP 800-218 v1.1](https://csrc.nist.gov/pubs/sp/800/218/final) — secure development lifecycle.
- [OWASP ASVS 5.0.0](https://asvs.owasp.org/), [OWASP Top 10](https://owasp.org/www-project-top-ten/) and [Cheat Sheets](https://cheatsheetseries.owasp.org/) — web/API verification at a risk-appropriate level.
- [CWE](https://cwe.mitre.org/) — weakness classification.
- [SLSA v1.2](https://slsa.dev/spec/v1.2/) and [OpenSSF Scorecard](https://scorecard.dev/) — supply-chain security.
- Applicable [CIS Benchmarks](https://www.cisecurity.org/cis-benchmarks) and vendor hardening guidance.
- Adapt to infrastructure, mobile, firmware, data and documentation scope. No certification claim is implied.

## Requirements and architecture traceability

- [ ] Identify authoritative PRD and map each requirement to code/config, tests and acceptance evidence.
- [ ] If PRD is absent, record it and decide whether a PRD is required before further delivery.
- [ ] Reconcile stale/contradictory docs; maintain one authoritative source per topic.
- [x] Document current system context, roles, data stores, trust boundaries and principal data flows in [ARCHITECTURE.md](ARCHITECTURE.md); production topology and threat-model validation remain open.
- [ ] Maintain architecture decision records and validate the documented design against the live deployment; link security findings, release and operations documents.

## Delivery phases

| Phase | Deliverable / exit gate | Status |
|---|---|---|
| P0 Discovery | Inventory PRD, source, tests, dependencies, CI, deployment and docs | NOT ASSESSED |
| P1 Design | Architecture, threat model, data flows, ADRs and acceptance criteria | NOT ASSESSED |
| P2 Foundation | Reproducible build, secure config/secrets, CI and test harness | NOT ASSESSED |
| P3 Implementation | Traceable features, migrations and acceptance tests | NOT ASSESSED |
| P4 Assurance | Security, SCA, static, integration, privacy and recovery tests | NOT ASSESSED |
| P5 Release | Version, notes, SBOM, provenance/signing where feasible, deployment and rollback | NOT ASSESSED |
| P6 Operations | Monitoring, audit, backup/restore, incident response and vulnerability handling | NOT ASSESSED |

## Security, privacy and reliability

- [ ] Threat model critical assets, attack surface, trust boundaries and abuse cases.
- [ ] Verify authentication, server-side authorization, role separation and least privilege.
- [ ] Validate inputs/outputs, injection, file handling, CSRF/session protections and rate limits as applicable.
- [ ] Scan secrets and protect credentials in source, logs, images, CI and release artifacts.
- [ ] Review encryption, key/certificate lifecycle, PII minimization, retention, deletion and audit logs.
- [ ] Review dependencies, licenses, provenance, patching, CI permissions, branch protection and workflow pinning.
- [ ] Review network exposure, container/host hardening, service accounts, filesystem permissions and backup/recovery.
- [ ] Track each issue with ID, severity, confidence, exact path/line, evidence, impact, standard mapping, remediation, verification and residual risk.

## Quality and release gates

- [ ] Unit, integration, end-to-end, authorization and negative tests.
- [ ] Static analysis, lint/type checks, dependency/SCA, license and secret scanning.
- [ ] IaC/container/configuration scans where applicable.
- [ ] SBOM and artifact integrity/provenance; signing where supported.
- [ ] Performance, compatibility, resilience and privacy checks as applicable.
- [ ] Migration, backup restore, rollback and disaster-recovery rehearsal for stateful systems.
- [ ] Release requires CI evidence and no unresolved release-blocking findings.

## Deployment and documentation

Document prerequisites, environments, ports/network flows, configuration and secret provisioning, persistent data, migrations, health checks, logging/monitoring, backup/restore, upgrade, rollback, support and incident response. Maintain authoritative PRD, architecture/ADR, SECURITY, test, install, operations/recovery and troubleshooting docs; cross-link existing materials and consolidate duplicate plans.

## Work register

Statuses: **NOT ASSESSED, OPEN, PLANNED, IN PROGRESS, BLOCKED, FIXED—UNVERIFIED, VERIFIED, ACCEPTED RISK**. VERIFIED requires implemented fix, test/evidence, reviewer and date. Accepted risk requires rationale, approver and review date.

| ID | Task | Priority | Status | Acceptance evidence |
|---|---|---|---|---|
| ENG-001 | PRD, architecture and repository traceability | High | NOT ASSESSED | Requirements-to-code/test map |
| SEC-001 | Threat model and security verification | Critical | NOT ASSESSED | Control matrix and test evidence |
| QA-001 | Automated quality/security gates | High | NOT ASSESSED | Passing CI reports |
| OPS-001 | Production deployment, rollback and recovery | High | NOT ASSESSED | Approved rehearsal evidence |

Each finding includes severity, confidence, exact path/line, evidence, impact, control mapping, fix, verification, dependencies, known owner and residual risk.

## Change control

Documentation-only changes may proceed. Production, credentials, customer/employee data, network exposure, destructive migrations and persistent storage changes require explicit approval, backup, change plan and rollback. Never claim fixes without implementation and verification. Review every audit cycle; preserve evidence and history.

## Review log

| Date | Result |
|---|---|
| 2026-12-14 | Canonical roadmap baseline created; project-specific status NOT ASSESSED pending evidence-based review |


## Evidence-based project review — 2026-12-14

Review scope: current `main` tree, PRD, README, implementation status, deployment guide, access-control and first-run test plans, deployment inventory, repository review, project file, Dockerfile, Compose file, installer and application startup source. This is a repository-level review only: no production host, live database, running image, browser session or fresh CI run was inspected. Findings below are OPEN unless explicitly stated otherwise; historical CI claims are not treated as evidence for the current commit.

### Product and requirements baseline

Authoritative product requirements: [PRD](PRD.md). Current-state architecture: [Architecture](ARCHITECTURE.md). EF migration adoption runbook: [EF Core migration plan](EF-CORE-MIGRATION-ADOPTION.md). Security reporting and deployment baseline: [SECURITY.md](../SECURITY.md). Delivery/status source: [Implementation status](IMPLEMENTATION_STATUS.md). Operational instructions: [Deployment](DEPLOYMENT.md). Security acceptance: [Access-control test plan](ACCESS_CONTROL_TEST_PLAN.md) and [First-run setup test plan](FIRST_RUN_SETUP_TEST_PLAN.md). Preserve the [13 Dec repository review](REPOSITORY_REVIEW_2026-12-13.md) as historical evidence, not as a current production assessment.

| PRD area | Repository evidence | Roadmap disposition |
|---|---|---|
| Correspondence creation, editing, numbering, search, archive and PDF | MVC controllers/services and feature documentation exist | Implemented claims require current-commit CI and staging acceptance; PDF/stationery remains partial |
| Roles, permissions and department + showroom access | Access service, permission catalog, test plans and implementation-status claims exist | High-risk HTTP integration and direct-route regression tests remain a release gate |
| First-run setup and Superadmin | Setup controller/spec/test plan and status claims exist | Require fresh-install, race, restart and upgrade tests against the current commit |
| Company/showroom branding and letterhead | Branding and organization configuration are documented | Business approval and print/PDF fidelity remain outstanding |
| Audit trail | Audit service and event descriptions exist | Coverage and transaction consistency remain incomplete |
| Operations, availability, 100 concurrent users / 100,000 documents | Deployment guide and PRD NFRs exist | Load, resilience, restore and operational acceptance evidence is not present in reviewed docs |

### Prioritised engineering work register

| ID | Finding / required work | Priority | Status | Acceptance evidence |
|---|---|---:|---|---|
| LV-PLAT-001 | Upgrade .NET 8 / ASP.NET Core 8 / EF Core 8 to supported .NET 10 LTS, including SDK/runtime images, package versions, tests and deployment compatibility. Project, test project, Dockerfile and workflow now target .NET 10; CI run #342 passed all workflow steps, including container smoke test. Staging compatibility and rollback are still unverified. | Critical | FIXED—UNVERIFIED | Run #342 success; staging smoke/upgrade and rollback evidence still required |
| LV-DB-001 | Replace startup `EnsureCreated` plus hand-written schema alterations with reviewed, versioned EF Core migrations and a safe adoption path for existing databases. A read-only preflight inventory script and a detailed adoption runbook now support the discovery and planning phases; no migrations have been created or applied. | Critical | OPEN | Migration from empty DB and representative restored legacy DB; idempotency, data preservation, rollback/forward recovery documented |
| LV-OPS-001 | Resolve production SQL Server edition/licensing. Compose now supports `MSSQL_PID` override but defaults to Developer for compatibility; Developer cannot be used for production. A read-only SQL preflight script reports current edition, version, data/log size, recovery model, compatibility level and approximate table counts. | Critical | IN PROGRESS | Run `ops/sqlserver-preflight.sql` on the current database, select Express only if 10 GB/compute/memory limits and measured workload fit, otherwise select licensed Standard; validate backup/restore |
| LV-SEC-001 | Enforce HTTPS at the production edge and secure authentication cookies. Application cookie policy is now `CookieSecurePolicy.Always` (commit `3eef25d1c11d98c07fae63c1cb2e58d76af5cd0a`; run #346 passed). External HTTPS enforcement, trusted-proxy configuration, actual deployed host-port binding and production firewall remain unverified. Compose and the installer now default the host binding to loopback; run #383 will verify the effective Compose port mapping. | Critical | IN PROGRESS | CI run #358 success for cookie attributes; HTTPS-only staging, trusted-proxy spoofing tests, host binding and firewall evidence still required |
| LV-QA-001 | Add authenticated MVC + EF Core integration coverage for `GET /Letters`, login/session, scoped and unscoped users, empty and populated DB, rendered Razor markup, direct PDF and negative authorization routes. Historical review notes existing CI's login-endpoint smoke test did not authenticate or request the correspondence list. | Critical | OPEN | CI runs against disposable SQL Server; assertions cover status, rendered content, cookies, scope and direct endpoints |
| LV-SEC-002 | Maintain output sanitization before `Html.Raw` rendering and add regression tests for legacy stored correspondence HTML. Current `LettersController.Details` sanitizes stored content before the Razor view renders it; create/edit paths also sanitize. Regression tests cover script elements, event handlers, JavaScript URLs and supported safe formatting. | High | VERIFIED | Source rechecked; HtmlSanitizerTests passed in GitHub Actions run #359 (`49337499304`) on 2026-12-14 |
| LV-SEC-003 | Add production exception handling, structured request logging and correlation IDs; never expose stack traces, SQL details, secrets or personal data to clients. | High | OPEN | Integration tests for safe error responses; structured logs correlate failed request without sensitive values |
| LV-AUD-001 | Make audit records transactionally consistent with the business action, or use a durable outbox; expand audit coverage to authentication, viewing/download policy, permission changes, user/role changes and organization settings as risk requires. | High | OPEN | Failure-injection tests prove no silent unaudited commit; event coverage matrix and tamper/access controls |
| LV-REF-001 | Confirm reference year is derived from the letter's financial-year date, not wall-clock year; review counter allocation/save failure semantics and document gap policy. Historical review reported current-year allocation and possible gaps. | High | OPEN | Backdated/future-dated, FY-boundary, concurrency and failed-save tests; approved numbering policy |
| LV-UX-001 | Hide or disable the New Letter action for ReadOnly users; historical review identified a dashboard link visible to a role that cannot use Create. | Medium | OPEN | Role-based UI tests plus server-side authorization remains enforced |
| LV-IMG-001 | Decode/re-encode uploaded logo images and validate actual image dimensions/content before PDF use; file-signature/size checks alone are insufficient. | Medium | OPEN | Malformed/polyglot/oversized image tests and PDF rendering regression suite |
| LV-DOC-001 | Reconcile first-install instructions so they describe the one-time setup token and browser-created Superadmin consistently. README and deployment guide now state that the installer displays the token, not an admin password; deployment guide was re-fetched after correction. | Medium | VERIFIED | README, deployment guide and install.sh agree on browser-created Superadmin and one-time setup token |
| LV-SEC-004 | Run container hardening review: add non-root runtime user where compatible, read-only filesystem where feasible, drop capabilities, pin images by digest or controlled update policy, and scan images. Dockerfile currently has no explicit non-root `USER`. | High | OPEN | Container security scan and runtime checks; app writes only to intended persistent paths |
| LV-PDF-001 | Complete QuestPDF licensing review and approve the Community licence eligibility for the intended proprietary internal deployment; implement and validate approved letterhead geometry, fonts, tables, images, pagination and rich text. | High | OPEN | Documented legal/licence decision and signed business acceptance against approved stationery samples |
| LV-REL-001 | Establish reproducible release evidence: current CI status, dependency/SCA and secret scans, SBOM, artifact provenance/signing where feasible, versioned release notes and rollback package. | High | OPEN | Protected release workflow with retained, attributable reports and verified rollback rehearsal |
| LV-OPS-002 | Test backup/restore of SQL, PDF and branding volumes together; load-test PRD targets (100 concurrent users, 100,000 documents, response-time goals) and define monitoring/incident procedures. | High | OPEN | Restore rehearsal, load-test report, agreed SLO/error budget and operational runbook |

### Delivery sequence and release gates

1. **P0 — Contain platform risk:** plan and execute supported .NET LTS upgrade; decide production SQL licensing; prohibit general staff rollout on unsupported runtime or unlicensed SQL edition.
2. **P1 — Database and security foundations:** controlled EF migrations; HTTPS and secure cookies; exception handling; legacy HTML safety; container hardening.
3. **P2 — Correctness and verification:** authenticated MVC/EF integration suite; access-control negative tests; numbering/FY policy; audit consistency; logo validation and role-aware UI.
4. **P3 — Business acceptance:** approve letterhead/PDF rendering, QuestPDF licensing, showroom data and legacy letter access; run user acceptance with representative roles.
5. **P4 — Production operations:** backup/restore rehearsal, load/resilience tests, monitoring, SBOM/provenance and rollback rehearsal.
6. **Release gate:** no unresolved Critical findings; High findings either fixed and verified or formally accepted by an authorised risk owner with rationale and expiry; all mandatory tests green on the exact release commit; production change and rollback approved.

### Review status and limitations

- PRD and core implementation documentation exist; the roadmap is now linked to those sources rather than duplicating their full contents.
- A recursive repository tree and key application/deployment files were inspected. This review did not execute the code, run tests, inspect current CI run state, inspect a live production system or prove any vulnerability exploitable.
- Findings inherited from the 2026-12-13 repository review remain historical observations until rechecked against the exact current source and deployment.
- No application code, production configuration, database, container, volume or host setting was changed in this review.
- NIST SP 800-218 v1.1 remains the final SSDF baseline. NIST SP 800-218 Rev. 1 v1.2 is an Initial Public Draft (Dec 2025), so monitor it and do not represent it as final. OWASP ASVS 5.0.0 is the stable web application verification baseline.


## .NET 10 upgrade execution — 2026-12-14

### Changes committed to main

| File | Change | Commit |
|---|---|---|
| `LetterVault.csproj` | Target `net10.0`; upgrade EF Core SQL Server provider from 8.0.11 to 10.0.16 | `6dcbf6ac4fdfa065626ac0c7471b06487b90038a` |
| `Dockerfile` | Build and runtime stages use .NET 10 images | `15e1c7054f6649a723a06d0b71aa514b362c68c6` |
| `tests/LetterVault.Tests/LetterVault.Tests.csproj` | Test project targets `net10.0` | `94ac962f3b253abcfe4c71192a04aabc785e8877` |
| `README.md` | Documents .NET 10 developer tooling and CI alignment requirement | `92bcdea8017069d42275241e5f1584780d24ed23` |

### Blockers and verification state

- `.github/workflows/build.yml` now selects `dotnet-version: 10.0.x`, committed as `9a99a4aac54fa1a2ce6d25ade06f468676f7e236` and re-fetched to verify the exact content. The earlier workflow mismatch is resolved.
- The execution environment has no `dotnet` or Docker CLI, so local restore/build/test/container validation could not be run. GitHub Actions provides the CI/container evidence recorded below.
- GitHub Actions run #342 (`49335333723`) completed successfully after workflow alignment, including the Compose/container smoke test. Run #346 (`49336341584`) also passed after the Secure-cookie change. The .NET upgrade remains **FIXED—UNVERIFIED** pending staging compatibility, upgrade and rollback evidence.
- The selected EF Core provider version is 10.0.16. GitHub Actions run #342 completed restore/build/tests/container smoke successfully on .NET 10.
- Existing third-party packages were intentionally not bulk-upgraded. Run NuGet vulnerability/license review and compatibility tests after restore.
- Do not deploy this branch to production until workflow alignment, clean restore/build/tests, container smoke tests, and staging acceptance are complete.

### Next verification sequence

1. Preserve run #342 and run #346 as passing CI evidence; inspect package advisories and license metadata.
2. Test first-run setup, login, `/Letters`, PDF generation and existing-database compatibility in an isolated staging environment.
3. Validate the formal EF Core migration/adoption path against disposable fresh and restored legacy databases.
4. Validate SQL Server production edition/licensing, HTTPS, secure cookies, reverse-proxy trust, host-port binding and container hardening.
5. Complete staging acceptance, backup/restore rehearsal and release rollback evidence.


## Evidence-based security findings — 2026-12-14

| ID | Severity | Finding | Evidence | Status | Tracking |
|---|---|---|---|---|---|
| LETTERVAULT-SEC-001 | P1 | Production HTTPS cookie and network exposure controls | Program.cs now uses CookieSecurePolicy.Always (commit 3eef25d1c11d98c07fae63c1cb2e58d76af5cd0a; CI run #346 passed). HSTS is enabled but HTTPS is expected at the reverse-proxy edge; LETTERVAULT_TRUSTED_PROXY is configurable; docker-compose publishes the app port on host interfaces by default. Live proxy/firewall/host binding remain unverified. | IN PROGRESS — cookie configuration fixed; network exposure remains | https://github.com/binesheb/lettervault/issues/15 |

### Required release gate
Do not consider the production deployment security-approved until the linked issue is remediated and verified with automated negative tests, configuration/network validation, and recorded evidence. The risk is deployment-dependent where noted; validate the live topology before closure.


## Follow-up verification and corrections — 2026-12-14

- GitHub Actions run #342 (`49335333723`) completed successfully after the .NET 10 workflow alignment. Restore, build, authorization tests, installer syntax and Compose/container smoke test passed.
- GitHub Actions run #358 (`49337348249`) passed the new authentication-cookie response assertion: Secure, HttpOnly and SameSite=Lax.
- GitHub Actions run #359 (`49337499304`) passed the new HtmlSanitizer regression tests for script elements, event handlers, JavaScript URLs and safe formatting.
- GitHub Actions run #360 (`49337852629`) passed NuGet vulnerability reporting for both application and test projects; neither project had vulnerable direct or transitive packages in the configured NuGet sources at scan time. The same run built with 0 warnings/0 errors, passed all 38 unit tests, installer syntax and Compose/container smoke test.
- Compose accepts an `MSSQL_PID` override while retaining Developer as the default; `.env.example` documents that Developer is development/test only. Installer output directs setup/login through the HTTPS reverse-proxy hostname.
- Application port now defaults to `127.0.0.1` in Compose and newly generated `.env` files. Installer adds this safe default to existing `.env` files only when no explicit binding exists; it does not overwrite a chosen bind address. Runs #381 (`49340205484`) and #383 (`49340270125`) passed the full CI/container suite; #383 verified the runtime loopback binding. A host-based HTTPS proxy can reach loopback; a containerized proxy requires a dedicated private network or a private-interface binding protected by firewall rules. Run #382 failed due to an incorrectly constructed test that parsed rendered Compose YAML as a single port string; the assertion was corrected to query `docker compose port` and passed in #383.
- Added `ops/sqlserver-preflight.sql`, a read-only inventory query to support production edition selection and EF migration planning.
- Authentication cookie policy changed from `SameAsRequest` to `Always` in `Program.cs`, commit `3eef25d1c11d98c07fae63c1cb2e58d76af5cd0a`. GitHub Actions run #346 (`49336341584`) passed restore, build, authorization tests, installer syntax and Compose/container smoke test.
- `Controllers/LettersController.cs` was rechecked: create/edit sanitize submitted HTML and `Details` sanitizes stored HTML before `Views/Letters/Details.cshtml` uses `Html.Raw`. The earlier unsanitized-legacy-output finding is stale against current source; regression tests remain required.
- `docs/DEPLOYMENT.md` was corrected to describe the one-time setup token and browser-created Superadmin, and malformed literal newline sequences were repaired. README now instructs operators to use the HTTPS reverse-proxy URL for first-run setup.
- The .NET upgrade and cookie configuration have passing CI evidence, but no staging or production-host validation was performed. SQL Server production licensing, formal EF Core migrations, direct-port exposure, proxy/firewall verification, container hardening, PDF/licensing acceptance, audit completeness, and backup/restore/load tests remain release blockers.


- App container hardening step: Compose now sets `init: true`, `no-new-privileges:true` and drops all Linux capabilities. GitHub Actions run #389 (`49340839306`) passed the running-container HostConfig assertions for `CapDrop=[ALL]` and `no-new-privileges:true`, as well as the full Compose smoke test. Run #388 (`49340802185`) also passed the full app/container smoke test with these restrictions. Non-root and read-only-rootfs work remains open pending persistent-volume ownership and Data Protection key migration design.


## Targeted re-review — 2026-12-14

Re-fetched and rechecked current default-branch source for Program.cs, Controllers/AccountController.cs, Controllers/LettersController.cs, Services/LetterAccessService.cs, Services/ActiveUserCookieEvents.cs and Services/PermissionCatalog.cs.

- Positive source evidence: cookie SecurePolicy is Always; login POST has anti-forgery validation and a login rate-limit policy; authorization policies are permission-claim based with a Superadmin override; stale cookies are rejected when the active user/role/permissions change; letter list/detail/edit/archive/restore/PDF paths apply user access scoping; submitted and legacy-rendered HTML are sanitized.
- These source observations do not prove deployment configuration, database correctness, or complete authorization coverage across every controller. Existing release blockers and the production topology finding remain open.
- No new source finding was added from this limited re-review. The existing LETTERVAULT-SEC-001 network/proxy finding remains IN PROGRESS until live host/proxy/firewall tests are recorded. Existing migration, SQL licensing, backup/restore, load, audit completeness, and non-root/read-only-rootfs work remain OPEN.
- No tests were executed in this review and no application, database, container or production configuration was changed. No status was promoted to VERIFIED.


## Targeted SQL transport review — 2026-12-15

| ID | Severity / confidence | Evidence | Impact | Required remediation and verification | Status |
|---|---|---|---|---|---|
| LETTERVAULT-SEC-002 | Medium / High | `docker-compose.yml` and `appsettings.json` now set `Encrypt=True;TrustServerCertificate=True` (commits `f6b8878f3c068b01aeae43e7b410b7cb688a9d45` and `7befab6d73a1ae7e769fb494ed6a22cf4083cdce`). This enables TLS encryption but still bypasses server-certificate validation. | SQL Server traffic between the application and database containers is explicitly configured without TLS encryption. On the current Compose topology this is an internal Docker network, so exposure depends on host/network isolation; the setting is nevertheless unsafe as a production default for employee/company correspondence data. | Enable SQL transport encryption, deploy a certificate whose SAN matches the SQL service DNS name, install/trust its issuing CA in the application container, and remove the certificate-validation bypass. Add a negative integration test proving untrusted/expired/mismatched certificates fail, plus a positive test proving the trusted SQL certificate succeeds. Verify the effective connection string at runtime without logging secrets. | OPEN — no change made. |

This is a source/configuration finding only. The current review did not inspect live Docker network membership, host firewall rules, SQL Server certificate configuration or production traffic. Do not treat this as evidence of observed interception or external reachability.

## Release-gate evidence update — 2026-12-15

- CI run #401 passed for the source-level EF model inventory commit. This is repository CI evidence only; it does not validate a deployed host or database.
- `LV-OPS-001` remains Critical / IN PROGRESS: Compose still defaults to SQL Server Developer and the installer warns rather than enforcing an explicitly licensed production edition. Require a production edition selection and verify the live edition before release.
- `LV-PDF-001` remains High / OPEN: source sets QuestPDF Community, but eligibility for the legal licensee has not been documented. Under the current 6 July 2026 Community License v3.0, ordinary businesses must be below USD 1,000,000 consolidated annual gross revenue; publicly traded and public-sector entities are excluded. Finance/legal must confirm eligibility or procure a paid licence. The code must select and test the corresponding licence.
- `LV-SEC-004` remains High / OPEN: app container still runs as root; read-only root filesystem and durable Data Protection key storage remain unresolved. Capability-drop and no-new-privileges assertions are verified, not full container hardening.
- Sanitization source paths were rechecked: create/edit sanitize before storage, details sanitizes legacy content before `Html.Raw`, and PDF generation sanitizes before parsing. Dedicated regression tests for legacy persisted HTML and PDF conversion remain outstanding.
- Production readiness remains BLOCKED pending migration adoption, edition/licence decisions, host/proxy/firewall validation, non-root/container filesystem strategy, backups/restore, staging acceptance and PDF fidelity review.


**SQL transport partial remediation — 2026-12-15:** Changed both Compose and fallback appsettings connection strings from `Encrypt=False` to `Encrypt=True`. `TrustServerCertificate=True` remains temporarily because no trusted SQL certificate/CA has yet been provisioned. This encrypts the connection but does not authenticate the SQL Server certificate; do not mark LETTERVAULT-SEC-002 fixed. CI must prove the SQL container still starts and application DB operations succeed with encryption enabled. Full remediation requires a trusted certificate with `sqlserver` DNS SAN, CA trust in the app image, and positive/negative certificate-validation tests.