# lettervault — Implementation Roadmap

**Canonical implementation roadmap** · Baseline: 2026-12-19 · **Code CI-verified; production release gates remain open**

Repository: `binesheb/lettervault`. This roadmap governs requirements, implementation, security, testing, release and operations. Establish project scope, users, data classes, supported platforms and integrations from repository evidence; unknowns remain NOT ASSESSED.

## Current database platform — 2026-12-20

The PostgreSQL 18 clean-install conversion is merged into `main`. Earlier references below to branch `feat/postgresql-clean-reinstall` and PR #24 describe the historical implementation phase, not the current release state. PostgreSQL supersedes the earlier SQL Server production-edition and SQL TLS work items as the active database direction. The old SQL Server notes below are historical evidence for the previous deployment, not requirements for the current PostgreSQL stack.

- Provider: Npgsql EF Core 10.
- Database: PostgreSQL 18, private Compose service, no host-published database port.
- Runtime role: lettervault_app, non-superuser, owns application schema for EF migrations.
- Schema lifecycle: checked-in initial PostgreSQL migration and model snapshot; startup uses Database.MigrateAsync().
- Reference numbering: atomic PostgreSQL ON CONFLICT upsert in the approval transaction.
- Setup and Superadmin governance: transaction-scoped PostgreSQL advisory locks.
- Correspondence state changes: PostgreSQL FOR UPDATE row locks.
- Reset boundary: clean reinstall only; existing SQL Server database/PDF/branding data is not imported and is permanently removed only after explicit reset confirmation.

Verification must include PostgreSQL Compose startup, migration history/schema assertions, non-superuser role assertion, end-to-end approval/PDF tests, concurrent reference allocation and clean-reinstall shell checks. Production host, off-host backup/restore, HTTPS/firewall, physical print and business acceptance remain separate gates.

> **Current-state notice (2026-12-20):** The original work register below is a dated audit snapshot and contains historical statuses that may no longer describe `main`. The authoritative current disposition is maintained in [Implementation Status](IMPLEMENTATION_STATUS.md) and [Requirements Traceability](REQUIREMENTS_TRACEABILITY.md). Do not use historical rows below as current release evidence without checking those documents.

## Repository consistency audit addendum — 2026-12-20

Latest code baseline covered by a fully successful workflow: [commit `11ebc6b65bb2b60cb70465879722587bc1ec4b57`](https://github.com/binesheb/lettervault/commit/11ebc6b65bb2b60cb70465879722587bc1ec4b57), [CI run #50631353730](https://github.com/binesheb/lettervault/actions/runs/50631353730). Later commits in this documentation set reconcile the roadmap and traceability files; they do not change application code.

The repository consistency review checked the tracked deployment scripts, PostgreSQL init scripts, all inline-JavaScript-bearing Razor views, primary controllers/services/models, migration/snapshot, tests, workflow and current product/operations documentation. CI verified the code baseline with a clean Release build, 81 passing tests, no reported NuGet vulnerabilities, inline and k6 JavaScript checks, installer checks, A4/image PDF checks, non-root container assertions and a PostgreSQL Compose smoke test including coordinated backup/restore.

Corrections made during the review:
- Reconciled PostgreSQL-on-main status and clean-install/destructive-reset instructions across README, architecture, deployment, setup and status documents.
- Removed the obsolete SQL Server-only operational preflight script.
- Corrected non-Superadmin scope tests and implementation; retained only the PRD's narrow Administrator exception for legacy letters without showroom metadata.
- Aligned required organization assignments with role permissions; protected historical letter scope from department/showroom renames or deactivation.
- Prevented active Reporting Managers from being disabled or losing approval permission while active direct reports remain assigned.
- Added password-reset session invalidation and initial Superadmin setup audit event; classified audit modules.
- Corrected Letterhead Studio hidden/shrink placeholder behaviour, effective-boundary dragging, preview/PDF fallback values and artwork authorization.
- Removed nonfunctional legacy HTML header/footer controls while retaining old database columns for compatibility.
- Added fail-closed NuGet vulnerability audit, read-only CI token permissions, inline-JavaScript regression checks and safe reference-prefix/format validation.

Remaining material gaps: physical A4 print comparison, QuestPDF and CKEditor licence decisions, complete audit failure-injection coverage, production HTTPS/firewall deployment, off-host backup/recovery rehearsal, execution of the 100-user/100,000-record load test, uptime monitoring and CKEditor CDN integrity review. Image upload/PDF embedding, coordinated CI backup/restore, non-root runtime and immutable action pins are now implemented and CI-tested. See the two authoritative status documents above.

## Industry baseline

- [NIST SSDF SP 800-218 v1.1](https://csrc.nist.gov/pubs/sp/800/218/final) — secure development lifecycle.
- [OWASP ASVS 5.0.0](https://asvs.owasp.org/), [OWASP Top 10](https://owasp.org/www-project-top-ten/) and [Cheat Sheets](https://cheatsheetseries.owasp.org/) — web/API verification at a risk-appropriate level.
- [CWE](https://cwe.mitre.org/) — weakness classification.
- [SLSA v1.2](https://slsa.dev/spec/v1.2/) and [OpenSSF Scorecard](https://scorecard.dev/) — supply-chain security.
- Applicable [CIS Benchmarks](https://www.cisecurity.org/cis-benchmarks) and vendor hardening guidance.
- Adapt to infrastructure, mobile, firmware, data and documentation scope. No certification claim is implied.

## Requirements and architecture traceability

- [x] Identify the authoritative [PRD](PRD.md) and create the [requirements traceability matrix](REQUIREMENTS_TRACEABILITY.md), mapping requirements to source and test evidence; business/staging acceptance remains open.
- [x] Reconcile current operator-facing docs; dated audit snapshots remain explicitly historical.
- [x] Document current system context, roles, data stores, trust boundaries and principal data flows in [ARCHITECTURE.md](ARCHITECTURE.md); production topology and threat-model validation remain open.
- [ ] Maintain architecture decision records and validate the documented design against the live deployment; link security findings, release and operations documents.

## Delivery phases

| Phase | Deliverable / exit gate | Status |
|---|---|---|
| P0 Discovery | Repository consistency review of tracked deployment scripts, inline JS views, primary source, tests, workflow and current docs | COMPLETED — production host and physical stationery not audited |
| P1 Design | Architecture and data flows documented; threat model, ADRs and acceptance criteria still require completion | IN PROGRESS |
| P2 Foundation | .NET 10 build, fail-closed NuGet audit, policy tests and Docker/PostgreSQL smoke harness | COMPLETED — further supply-chain hardening remains |
| P3 Implementation | Core correspondence and approval workflows implemented; migration and several acceptance items remain | IN PROGRESS |
| P4 Assurance | Dependency audit, policy tests and CI smoke tests exist; broader security/integration/recovery evidence remains | IN PROGRESS |
| P5 Release | Production release blocked by open critical/high gates, licensing, staging and recovery evidence | BLOCKED |
| P6 Operations | Installer/updater and operational docs exist; monitoring, backup/restore and incident rehearsal remain | IN PROGRESS |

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
| ENG-001 | PRD, architecture and repository traceability | High | IN PROGRESS | Requirements-to-code/test map exists; continue linking exact test/acceptance evidence |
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
| LV-DB-001 | Implement and verify a versioned PostgreSQL clean-install migration and model snapshot; startup now uses Database.MigrateAsync(). This branch does not provide SQL Server data import. | Critical | IN PROGRESS | CI fresh-database migration, schema parity, role privilege and end-to-end PostgreSQL tests; production backup/restore and staging acceptance |
| LV-OPS-001 | Harden PostgreSQL 18 operations: verified backup/restore, monitoring, resource limits, patching and staging acceptance. The database is private to Compose and the app uses a non-superuser role. | Critical | IN PROGRESS | Rehearse PostgreSQL/PDF/branding backup and restore, set resource/monitoring policy, verify staging and production network controls |
| LV-SEC-001 | Enforce HTTPS at the production edge and secure authentication cookies. Cookie policy remains Secure by default; installer explicitly enables trusted-LAN HTTP and binds the application on all host interfaces. | Critical | IN PROGRESS | Trusted-LAN firewall restriction, HTTPS-only staging, trusted-proxy spoofing tests and host binding evidence required |
| LV-QA-001 | Add authenticated MVC + EF Core integration coverage for `GET /Letters`, login/session, scoped and unscoped users, empty and populated DB, rendered Razor markup, direct PDF and negative authorization routes. Historical review notes existing CI's login-endpoint smoke test did not authenticate or request the correspondence list. | Critical | OPEN | CI runs against disposable PostgreSQL; assertions cover status, rendered content, cookies, scope and direct endpoints |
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
| `LetterVault.csproj` | Target `net10.0`; PostgreSQL branch replaces SQL Server provider with Npgsql EF Core 10 | PR #24 |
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
| LETTERVAULT-SEC-002 | Medium / High | `docker-compose.yml` and `appsettings.json` now set `Encrypt=True;TrustServerCertificate=True` (commits `f6b8878f3c068b01aeae43e7b410b7cb688a9d45` and `7befab6d73a1ae7e769fb494ed6a22cf4083cdce`). TLS encryption is requested; certificate identity validation is still bypassed. | Application-to-SQL traffic is encrypted when the SQL Server endpoint negotiates TLS, but the client does not authenticate the server certificate. This leaves a certificate-spoofing / interception risk if the internal Docker network is compromised. | Provision a SQL certificate with SAN `sqlserver`, install its issuing CA in the app container, disable the certificate-validation bypass, and add positive trusted-certificate plus negative untrusted/expired/name-mismatch integration tests. Verify effective settings at runtime without logging secrets. | IN PROGRESS — encryption enabled in client configuration; certificate validation and runtime verification remain open. |

This is a source/configuration finding only. The current review did not inspect live Docker network membership, host firewall rules, SQL Server certificate configuration or production traffic. Do not treat this as evidence of observed interception or external reachability.

## Release-gate evidence update — 2026-12-15

- CI run #401 passed for the source-level EF model inventory commit. This is repository CI evidence only; it does not validate a deployed host or database.
- LV-OPS-001 remains Critical / IN PROGRESS for PostgreSQL backup/restore, monitoring, resource limits, patching and staging acceptance. The former SQL Server Developer-edition/licensing issue is historical and superseded.
- `LV-PDF-001` remains High / OPEN: source sets QuestPDF Community, but eligibility for the legal licensee has not been documented. Under the current 6 July 2026 Community License v3.0, ordinary businesses must be below USD 1,000,000 consolidated annual gross revenue; publicly traded and public-sector entities are excluded. Finance/legal must confirm eligibility or procure a paid licence. The code must select and test the corresponding licence.
- `LV-SEC-004` remains High / OPEN: app container still runs as root; read-only root filesystem and durable Data Protection key storage remain unresolved. Capability-drop and no-new-privileges assertions are verified, not full container hardening.
- Sanitization source paths were rechecked: create/edit sanitize before storage, details sanitizes legacy content before `Html.Raw`, and PDF generation sanitizes before parsing. Dedicated regression tests for legacy persisted HTML and PDF conversion remain outstanding.
- Production readiness remains BLOCKED pending migration adoption, edition/licence decisions, host/proxy/firewall validation, non-root/container filesystem strategy, backups/restore, staging acceptance and PDF fidelity review.


**SQL transport partial remediation — 2026-12-15:** Changed both Compose and fallback appsettings connection strings from `Encrypt=False` to `Encrypt=True`. `TrustServerCertificate=True` remains temporarily because no trusted SQL certificate/CA has yet been provisioned. This encrypts the connection but does not authenticate the SQL Server certificate; do not mark LETTERVAULT-SEC-002 fixed. CI must prove the SQL container still starts and application DB operations succeed with encryption enabled. Full remediation requires a trusted certificate with `sqlserver` DNS SAN, CA trust in the app image, and positive/negative certificate-validation tests.

## Targeted governance, release and security reassessment — 2026-12-16

### Review scope and evidence

Fresh inventory of the connected account returned 55 repositories: 43 public, 12 private, 0 archived and 0 zero-size. Code-search indexing was unavailable for all 55, so repository source was retrieved directly. This cycle performed a fresh source-level review of LetterVault only; it does not represent a fresh review of the other 54 repositories.

LetterVault's recursive `main` tree was retrieved with `truncated=false`. The following current-default-branch files were inspected: `README.md`, `SECURITY.md`, `docs/PRD.md`, `docs/ARCHITECTURE.md`, `docs/DEPLOYMENT.md`, `docs/IMPLEMENTATION-STATUS.md`, `docs/IMPLEMENTATION-ROADMAP.md`, `docs/ACCESS_CONTROL_TEST_PLAN.md`, `docs/FIRST_RUN_SETUP_TEST_PLAN.md`, `Program.cs`, `Controllers/AccountController.cs`, `Controllers/LettersController.cs`, `Controllers/SetupController.cs`, `Controllers/AdminController.cs`, `Services/LetterAccessPolicy.cs`, `Services/LetterAccessService.cs`, `Services/ActiveUserCookieEvents.cs`, `Services/PdfService.cs`, `Services/ReferenceNumberService.cs`, `Data/DbSeeder.cs`, `LetterVault.csproj`, `Dockerfile`, `docker-compose.yml`, `.env.example`, `appsettings.json`, `install.sh`, `.github/workflows/build.yml` and selected access-control tests.

The product is a proprietary internal correspondence-management web application for Jayalakshmi Silks Pvt Ltd. Its data includes user accounts, organization/department/showroom assignments, correspondence content, generated PDFs, branding and audit records. The repository contains an authoritative PRD, architecture, deployment guide, security policy, test plans, implementation status and this canonical roadmap. No separate ADR directory was found in the complete tree; architecture decisions should be recorded as ADRs when material design choices are made. Production host, live database, proxy/firewall, volumes, SQL certificate, legal licence eligibility and employee/customer data were not accessed.

### Revalidated positive controls (source-level only)

- `Program.cs:38`: authentication cookie uses `CookieSecurePolicy.Always`; cookie is HttpOnly and SameSite=Lax.
- `Controllers/AccountController.cs`: login POST validates anti-forgery and applies the login rate-limit policy; successful authentication checks active user and active role.
- `Controllers/SetupController.cs`: first-run token comparison uses fixed-time comparison, password policy is enforced, setup POST is anti-forgery protected and rate-limited, and a serializable transaction/application lock prevents concurrent first-run claims.
- `Services/ActiveUserCookieEvents.cs`: existing cookies are rejected when account, role, permissions or Superadmin state no longer matches current database state.
- `Services/LetterAccessService.cs` and `Services/LetterAccessPolicy.cs`: non-Superadmin access is scoped to creator or the intersection of assigned department and showroom.
- `Controllers/LettersController.cs`: list/detail/edit/create paths apply access scoping and server-side authorization; create/edit sanitize submitted HTML and Details sanitizes legacy stored HTML before rendering.
- `Services/PdfService.cs`: HTML is sanitized before PDF parsing.
- `docker-compose.yml:15-16`: application port defaults to loopback; application container drops all Linux capabilities and enables no-new-privileges.
- GitHub Actions run #415 (run ID `49479812490`) for current head `b2aa83883e74acc8a3fab0afa0a600c9d9b84b38` completed with conclusion `success` on 2026-12-15. This is CI evidence for that exact commit only, not production/staging evidence.

These observations do not establish that every controller, deployment path, proxy or production host is correctly configured.

### New findings

| ID | Severity / confidence | Evidence | Impact / affected assets | Remediation | Testable acceptance criteria | Status / residual risk |
|---|---|---|---|---|---|---|
| LETTERVAULT-SUPPLY-001 | Medium / High | `.github/workflows/build.yml:12-13` uses mutable `actions/checkout@v4` and `actions/setup-dotnet@v4`; no explicit workflow/job `permissions` block is present. | Workflow dependency retargeting and default token permissions increase CI supply-chain and repository-write blast radius. | Pin actions to reviewed full commit SHAs; set workflow-level `permissions: contents: read`; grant narrowly scoped permissions only to a job that demonstrably needs them. Review transitive action dependencies and update them through reviewed PRs. | CI passes after SHA pinning; workflow permission inspection confirms read-only token; untrusted PR tests cannot access publishing credentials; dependency update process is documented. | OPEN. Residual risk remains until workflow is changed and CI/security review passes. |
| LETTERVAULT-GOV-002 | Medium / High | GitHub API branch response for `main` at commit `b2aa83883e74acc8a3fab0afa0a600c9d9b84b38` reports `protected=false` and protection `enabled=false`. | The default branch has no GitHub branch-protection/ruleset enforcement visible to this connection. Direct pushes or unreviewed changes may bypass required review/status checks. | Configure a branch ruleset or branch protection: require pull requests, at least one independent approval where staffing permits, required CI checks, stale-approval dismissal, conversation resolution, block force pushes/deletions, and restrict bypass actors. Verify organization/account policy compatibility. | Re-fetch ruleset/branch protection and confirm enabled enforcement; test a direct push is rejected and PR cannot merge before required checks/review. | OPEN. Residual risk until server-side GitHub rules are enabled and read-back verified. |
| LETTERVAULT-DOC-001 | Low / High | `README.md:31` correctly says the app/tests target .NET 10; `README.md:79` still describes the stack as ASP.NET Core 8 MVC. | Conflicting runtime documentation can cause incorrect support, patching and deployment assumptions. | Reconcile the stack section with the current `net10.0` project and .NET 10 Docker images; retain historical upgrade details only in the changelog/review record. | Search all maintained docs for ASP.NET Core 8/.NET 8 runtime claims and confirm only explicitly historical references remain. | OPEN. Residual risk is operator confusion until docs are corrected. |

### Existing finding reassessment

| Existing ID | Current evidence / assessment | Status |
|---|---|---|
| LV-PLAT-001 | `LetterVault.csproj` targets net10.0; Dockerfile uses .NET 10 SDK/runtime; current workflow selects .NET 10; run #415 passed. Staging upgrade/rollback is still not evidenced. | FIXED—UNVERIFIED |
| LV-DB-001 | PostgreSQL startup now calls MigrateAsync; initial migration and model snapshot are present on PR #24. CI and staging validation remain release gates. | IN PROGRESS |
| LV-OPS-001 | PostgreSQL 18 replaces SQL Server on PR #24. Backup/restore, resource limits, monitoring and staging acceptance remain open. | IN PROGRESS |
| LV-SEC-001 | Secure cookie defaults are present; the installer opts into trusted-LAN HTTP on all host interfaces. Actual HTTPS, proxy trust, host binding and firewall remain uninspected. | IN PROGRESS |
| LV-SEC-002 | SQL Server certificate-validation finding is historical and superseded by the PostgreSQL private Compose-network design on PR #24. No host PostgreSQL port is published; production network topology still requires verification. | SUPERSEDED — REASSESS TOPOLOGY |
| LV-QA-001 | Test project includes policy, reference-number and HTML sanitizer tests; CI run #415 succeeded. Comprehensive authenticated MVC/EF negative-route, production-like proxy and migration tests remain unproven. | OPEN |
| LV-SEC-003 | Production exception handling, structured safe logging and correlation-ID requirements remain open; this review did not exercise failure responses/logs. | OPEN |
| LV-AUD-001 | Audit service exists, but transactionally complete event coverage and failure-injection evidence remain absent. | OPEN |
| LV-REF-001 | PostgreSQL branch uses atomic INSERT ... ON CONFLICT counter allocation inside the approval transaction and FOR UPDATE row locks for workflow decisions. Financial-year, concurrency and failed-save semantics require current-commit PostgreSQL CI and staging evidence. | IN PROGRESS |
| LV-UX-001 | Role-aware visibility of New Letter link was not rechecked in this targeted pass. | NOT ASSESSED |
| LV-IMG-001 | Logo upload source validates size and file signature, but decode/re-encode and dimension/resource-bound tests were not established. | OPEN |
| LV-DOC-001 (historical first-run instructions) | Current README, deployment guide and installer now consistently describe one-time setup token and browser-created Superadmin. This older documentation issue is already recorded VERIFIED in prior evidence; distinct runtime-version contradiction is tracked as LETTERVAULT-DOC-001 above. | VERIFIED — prior evidence retained |
| LV-SEC-004 | Compose has capability drop and no-new-privileges, but Dockerfile has no `USER` instruction and Compose does not set read-only root filesystem. | OPEN |
| LV-PDF-001 | `Program.cs` selects QuestPDF Community. Legal eligibility for the actual licensee and approved PDF fidelity remain unverified. | OPEN |
| LV-REL-001 | Run #415 succeeded; workflow still lacks pinned action SHAs, explicit least-privilege permissions, SBOM, provenance/signing and complete security scans. | OPEN |
| LV-OPS-002 | Three persistent volumes are documented; independent backup/restore, load test, SLO and operational rehearsal evidence are absent. | OPEN |

### Owner, dependency and release-gate accountability

No accountable individual owner is assigned in the repository evidence for these tasks. Do not infer ownership from commit authorship. Until the project maintainer assigns an accountable owner, record owner as **UNASSIGNED**.

| Work package | Priority / status | Dependencies | Acceptance / release gate | Owner |
|---|---|---|---|---|
| SQL production edition/licensing (LV-OPS-001) | Critical / IN PROGRESS | Read-only SQL preflight, measured database size/workload, legal approval | Explicit production edition; live edition verified; backup/restore tested | UNASSIGNED |
| EF Core migration adoption (LV-DB-001) | Critical / OPEN | Schema inventory, representative encrypted backup, fresh/legacy DB fixtures | Versioned migrations create fresh DB and safely adopt legacy DB; restore/rollback rehearsal | UNASSIGNED |
| HTTPS/proxy/host ingress (LV-SEC-001) | Critical / IN PROGRESS | Production topology and proxy IP | HTTPS-only tests, forwarded-header spoof rejection, actual host firewall/port evidence | UNASSIGNED |
| SQL certificate validation (LV-SEC-002) | High / IN PROGRESS | Trusted certificate with `sqlserver` SAN, CA in app image | Set `TrustServerCertificate=False`; trusted cert succeeds; untrusted/expired/name mismatch fails | UNASSIGNED |
| Container hardening (LV-SEC-004) | High / OPEN | Persistent-volume ownership, Data Protection key persistence, PDF/branding write paths | Non-root runtime and read-only rootfs where feasible; writable paths explicitly scoped; image scan | UNASSIGNED |
| PDF legal and business acceptance (LV-PDF-001) | High / OPEN | Legal/finance decision, approved letterhead samples/fonts | Licence decision recorded; approved PDF output and pagination regression suite | UNASSIGNED |
| Authenticated MVC/EF test suite (LV-QA-001) | Critical / OPEN | Disposable SQL fixture, test identity/role fixtures | Direct GET/POST/PDF negative authorization tests, scope intersections, disabled/stale sessions | UNASSIGNED |
| CI and branch governance (LETTERVAULT-SUPPLY-001, LETTERVAULT-GOV-002) | High / OPEN | Reviewed action SHAs, required check names, maintainer policy | Read-only token, SHA pins, enforced PR/review/status checks and rejected direct push | UNASSIGNED |
| Backup, restore, load and monitoring (LV-OPS-002) | High / OPEN | SQL edition, migration plan, off-host destination, RPO/RTO decision | Restore SQL/PDF/branding together; load/resilience report; monitoring and rollback rehearsal | UNASSIGNED |

### Standards and control mapping

- **NIST SSDF 1.1:** PO.1/PO.3/PO.4 governance and risk; PS.1 protected source; PW.4 dependency management; PW.7 review; PW.8 testing; RV.1 vulnerability response. SSDF 1.1 is the finalized baseline; monitor SP 800-218 Rev. 1 / SSDF 1.2 as a draft until finalized.
- **OWASP ASVS 5.0.0 Level 2:** provisional target for authenticated admin/correspondence application. Relevant controls include authentication/session management, access control, validation/sanitization, error handling/logging, data protection and secure configuration. This is a planned verification target, not achieved conformance.
- **OWASP Top 10 / Cheat Sheets:** access control, cryptographic failures, injection, security misconfiguration, authentication, software integrity and logging/monitoring; use Authentication, Authorization, CSRF Prevention, Logging, File Upload and Docker Security guidance where applicable.
- **CWE:** CWE-862/863 authorization, CWE-352 CSRF, CWE-295 certificate validation, CWE-250 privilege management, CWE-1104 outdated/unpinned components, CWE-732 permissions, CWE-798 hard-coded credentials only if confirmed, and CWE-209 error disclosure where evidence supports.
- **SLSA / OpenSSF Scorecard:** immutable workflow references, least-privilege token, protected branch/review, SBOM and provenance/signing where feasible.
- **CIS / vendor:** Docker Engine/Compose and Ubuntu host hardening; Microsoft SQL Server edition, certificate and backup guidance; .NET container non-root and Data Protection key persistence.
- No certification/compliance claim is made from this mapping.

### Verification limitations

- Current default-branch recursive tree: complete, `truncated=false`.
- Current targeted source/docs: fetched and inspected as listed above.
- GitHub Actions run #415: completed successfully for commit `b2aa83883e74acc8a3fab0afa0a600c9d9b84b38` on 2026-12-15. No fresh test run was triggered by this audit.
- Branch protection: GitHub API reports `protected=false` for `main`.
- No build/test, SCA, secret scan, license scan, image scan, live SQL, production host, firewall, proxy, backup, restore or PDF business acceptance was performed in this review.
- No application code, credentials, database, container, volume or production configuration was changed.
- No new finding is VERIFIED. Existing VERIFIED claims remain only where their earlier exact CI evidence is recorded above.

### Review log

| Date | Review | Result |
|---|---|---|
| 2026-12-16 | Fresh inventory and LetterVault source, CI, branch governance and roadmap reassessment | 55 repositories enumerated; 1 source-level review; 3 new governance/supply-chain/documentation findings; 14 existing work items revalidated; no production changes. |


## Evidence-based audit reassessment — 2026-12-16

Scope: fresh account inventory plus targeted LetterVault review of README, PRD, architecture, SECURITY.md, deployment guide, access-control test plan, EF migration adoption runbook, project file, Program.cs, Dockerfile, Compose and GitHub Actions workflow. This was a source/document review only; no production host, database, browser session, container, backup, restore or live network was accessed. No application code or production configuration was changed.

### Inventory

The general accessible-repository listing returned 55 entries. The affiliation union returned 54 owned repositories, one collaborator repository (`cscthevara/cscthevara.github.io`) and one organization-member repository (`BNSH-Technologies/J-Ride`); J-Ride is also present in the general listing, so the unique union is 56. All returned entries reported archived=false and nonzero size. The inventory endpoints do not prove access to repositories outside the connected GitHub account/installation scope.

### Existing finding reassessment — LETTERVAULT-DOC-001

Status: IN PROGRESS. The specific README stack contradiction was corrected in commit `3eee7662d3da44dcc79c7171ec0143a41a955d3e`: the stack now names ASP.NET Core 10 MVC and Entity Framework Core 10. The updated README was fetched again and the corrected strings were confirmed; the stale ASP.NET Core 8 stack entry is absent. This is partial evidence against the existing finding, not a duplicate finding. Do not mark VERIFIED until all maintained documentation is searched and any remaining .NET 8 references are confirmed historical or corrected. Reviewer: automated repository audit; review date 2026-12-16.

### Security and operations observations

- Historical SQL Server TLS finding LETTERVAULT-SEC-002 is superseded by the PostgreSQL private Compose-network design. PostgreSQL is not host-published; confirm whether the actual Docker/network threat model requires database TLS before production rollout.
- Historical SQL Server edition/licensing finding is superseded by the PostgreSQL clean-install direction merged into main. Keep LV-OPS-001 IN PROGRESS for PostgreSQL operational hardening and backup/restore.
- The PostgreSQL branch adds an initial migration and model snapshot and uses MigrateAsync. Keep LV-DB-001 IN PROGRESS until PostgreSQL CI, staging and coordinated backup/restore are evidenced. SQL Server data import is not part of this clean-install conversion.
- install.sh creates .env with mode 0600 and, on a fresh install, defaults application binding to 0.0.0.0 with LETTERVAULT_ALLOW_INSECURE_HTTP=true for trusted-LAN access. This is an explicit plaintext HTTP exposure on all host interfaces; host firewall restriction and HTTPS reverse-proxy configuration remain mandatory and have not been verified on production.
- CI workflow .github/workflows/build.yml declares no explicit permissions block and uses mutable action tags (actions/checkout@v4, actions/setup-dotnet@v4). Dependency audit, build, authorization policy tests, installer syntax and Compose smoke test are present in workflow source. No fresh workflow execution was triggered by this audit.
- LetterVault.csproj references QuestPDF 2024.12.3 while deployment documentation says Community licence eligibility must be assessed for the actual licensee. Keep LV-PDF-001 OPEN pending finance/legal determination and approved output validation.

### Reassessment and release gates

Existing findings were not closed in this cycle. Certificate validation, production SQL edition, EF migration adoption, branch protection, non-root/read-only container posture, full MVC authorization integration tests, audit completeness, PDF licensing, backup/restore and release provenance remain unresolved or not independently verified. The roadmap's previously recorded branch-protection observation and workflow evidence are historical unless re-fetched against current GitHub settings and current default-branch commit.

Release remains blocked until the critical migration, production edition, HTTPS/reverse-proxy, access-control integration, backup/restore and licensing gates are evidenced. Do not infer production readiness from a successful CI run alone.

## Explicit milestones and operational observability — 2026-12-18

This section makes the existing phased plan measurable without changing any implementation status or assigning an unconfirmed owner. The PRD remains authoritative for product scope; the existing security register and architecture remain canonical for their subjects.

| Milestone | Dependencies | Owner | Status | Exit / acceptance evidence |
|---|---|---|---|---|
| M0 — Requirements baseline | PRD, current implementation inventory | TBD | NOT ASSESSED | Every PRD FR/NFR mapped to implementation path, test and acceptance result; exclusions and future versions preserved |
| M1 — Architecture and threat model | M0; current deployment and data-flow evidence | TBD | NOT ASSESSED | Reviewed context/data-flow diagram, trust boundaries, ADR index, data classification and abuse cases |
| M2 — Identity and authorization | M1; user/role model | TBD | NOT ASSESSED | Direct-route and PDF authorization matrix passes for Superadmin, Administrator, User and ReadOnly; anonymous/unauthorized requests denied |
| M3 — Data integrity and migrations | M0/M1; approved SQL edition and backup | TBD | NOT ASSESSED | Empty and representative restored databases migrate repeatably; unique numbering under concurrency; failure recovery and rollback/forward strategy evidenced |
| M4 — Correspondence and PDF acceptance | M2/M3; approved letterhead and licensing | TBD | NOT ASSESSED | FR-001–FR-010 and FR-013 acceptance tests pass; PDF fidelity, pagination, sanitization and immutable references verified |
| M5 — Release assurance | M2–M4 | TBD | NOT ASSESSED | CI tests, SAST, SCA, secret/license scans, container/IaC checks where applicable, SBOM, provenance/signing feasibility and release review recorded |
| M6 — Production operations | M5; approved production topology | TBD | NOT ASSESSED | HTTPS/proxy and firewall checks; monitored service health; encrypted backup; successful isolated restore; rollback rehearsal; incident and support runbooks approved |

### Operations and observability requirements

- Emit structured application logs with UTC timestamp, severity, service/version, correlation ID and outcome. Do not log letter bodies, PDF contents, passwords, session tokens, connection strings or unnecessary personal data.
- Monitor request rate, latency, 4xx/5xx rates, authentication failures, authorization denials, PDF-generation failures, database connection/pool saturation, migration failures, disk capacity and backup age/result.
- Record auditable actor/action/target/time/outcome for letter create/edit/archive/download, permission changes, user administration, numbering configuration and security-sensitive settings. Keep audit data access-controlled and retention-governed.
- Define alert thresholds and an operator response for sustained 5xx, failed backups, failed restores, storage pressure, unusual authentication failures and certificate expiry. Threshold values and alert destinations require operational approval; they are not assumed here.
- Provide health/readiness checks that do not disclose database credentials, schema details, employee/user information or internal exception messages.
- Document log retention, access, redaction, time synchronization, backup encryption/key custody and incident escalation in the operations runbook.

### Measurable release gates

A production release remains blocked until the release owner records evidence for: (1) all in-scope PRD requirements mapped to passing tests; (2) zero unresolved Critical findings and explicit disposition of High findings; (3) clean, reproducible build and integration test run on the release commit; (4) reviewed SAST, dependency/SCA, secret and license results; (5) container/IaC scan where applicable; (6) SBOM and artifact integrity/provenance evidence; (7) protected branch and least-privilege CI review; (8) successful fresh PostgreSQL migration rehearsal and coordinated backup/restore; (9) successful backup restore and rollback rehearsal; and (10) approved HTTPS, network-boundary, monitoring and incident-response evidence.

No owner, production deployment state, test result or verification status is inferred by this documentation addition. Existing findings and their status are unchanged.

## Reporting Manager approval workflow — approved requirement

The product decision is recorded in [the Reporting Manager Approval Workflow specification](REPORTING-MANAGER-APPROVAL-WORKFLOW.md) and [PRD v1.1](PRD.md).

| ID | Task | Priority | Status | Acceptance evidence |
|---|---|---:|---|---|
| LV-WF-001 | Implement optional Reporting Manager routing, unnumbered drafts, manager approval/rejection, self-approval only when no manager is assigned, and atomic reference allocation on approval. Preserve all existing issued references. | High | IN PROGRESS | Schema-upgrade tests; manager assignment/cycle tests; direct-route authorization tests; rejection/resubmission tests; concurrent numbering and rollback tests; audit assertions; current-commit CI and staging acceptance |

Historical note (2026-12-17, before PR #17 merged): the approval workflow was being implemented on a feature branch and an earlier CI run #459 passed the SQL Server/Docker Compose smoke test. The final merged-main verification is recorded below under 2026-12-19. New records remain unnumbered until approval; manager routing, self-approval without a manager, rejection/resubmission and concurrent numbering are exercised by CI. The work item remains **IN PROGRESS** because a restored pre-feature database upgrade rehearsal, failure-injection rollback verification, administrative edge-case tests and staging acceptance are still required. No production database or deployment has been changed.


## Repository review update — 2026-12-19

- Repository-level discovery is complete for the current `main` baseline. It does not include live-host, production-database, firewall, reverse-proxy or backup inspection.
- PR #17 merged the optional Reporting Manager workflow to `main`; CI run #466 passed restore, vulnerability audit, Release build, policy tests, installer syntax and the disposable SQL Server/Docker Compose smoke test.
- PR #18 merged the safe in-place updater. Its final CI run #479 passed all workflow steps. The merge deliberately retained `CookieSecurePolicy.Always` and loopback-only host binding; direct plaintext HTTP and default all-interface exposure were not adopted.
- PR #19 merged reference-template single-source formatting and duplicate-token validation. Its final CI run #480 passed all workflow steps.
- PR #21 merged the PRD/README/implementation-status reconciliation and the requirements traceability matrix into `main` at commit `0c6382fc2e9dae86a6f47a734ade1dc5511df344`.
- PR #22 merged updater serialization, configured-endpoint health checks and app-only recreation into `main` at commit `f0192aa9e7dbc028aed5e7cf386450c3031ec704`; CI run #503 passed all nine workflow steps. The updater preserves data volumes and does not restart SQL Server; automatic application rollback is not provided.
### Retired and unmerged work — merge disposition

- **PR #2 / `feature/github-auto-deployment`: CLOSED, NOT MERGED.** The old auto-deployment proposal has unresolved P2 review findings: deploy-account access to root-owned mode-600 `.env`, SSH port not configurable, lock file under shared `/tmp` susceptible to symlink abuse, and a same-SHA early exit that can report success while the service is unhealthy. Do not merge this branch as-is. The manual `update.sh` introduced in PR #18 and hardened in PR #22 is the current supported repository updater; a redesigned gated deployment can be proposed separately after these issues are addressed.
- **PR #3: CLOSED, NOT MERGED; superseded by PR #4**, which is merged. Do not merge PR #3 again.
- **PR #14 / `docs/rewrite-prd-baseline`: CLOSED, NOT MERGED.** Its calendar-year, organisation-wide numbering decision conflicts with the implemented showroom + department + financial-year model. The useful governance intent was recreated in PR #21 using the current product behaviour; do not merge the old PRD wholesale.
- **`feat/mailcow-https-deployment`: no merged PR.** Its script edits Mailcow configuration, changes Mailcow ACME SANs, writes an Nginx virtual host and restarts Mailcow Nginx. This is an external infrastructure change, not an approved LetterVault application change; keep it out of `main` unless separately approved and reviewed.
- **`feat/initial-foundation`: obsolete prototype tree** under `src/LetterVault.Web`, duplicating the current root application structure. Do not merge it.
- Branches associated with already merged PRs are historical refs. Because several PRs were squash-merged, Git commit ancestry may still show those branches as ahead/diverged; compare resulting file content and PR merge records rather than re-merging their commits.



## Rendering consistency remediation — 2026-12-25

- LV-RENDER-001 (High, confidence high; FIXED—UNVERIFIED for visual acceptance): CSS previously shrank the A4 sheet width but retained fixed mm padding and pt fonts (site.css), causing layout and header clipping to differ by viewport. Keep physical 210 × 297 mm geometry; scale the complete sheet as a unit. Studio text-box outlines no longer consume dimensions; body sample uses the same physical side margins and schema-2 minimum start.
- LV-RENDER-002 (High, confidence high; FIXED—UNVERIFIED for visual acceptance): the Create browser had pagination while Edit and Details had no continuation path. Route all three through the same browser implementation; fix over-escaped whitespace and wrapped-table insertion. Existing issued PDFs and captured snapshots unchanged. Acceptance: same draft body and active geometry produce the same browser page boundaries, continuation header and final-page attribution across stages; build and focused JavaScript tests pass. Residual risk: browser vs QuestPDF layout, exact typeface wrapping, image sizing, long blocks and physical A4 printing still require visual acceptance. Do not mark full document parity or production deployment ready on CI alone.

- Exact code commit `fe953a6f0e8a0217d32f2169db63de77b4b0e42b`: [Build #959](https://github.com/binesheb/lettervault/actions/runs/51713039351) passed all 15 steps on 2026-12-25, including .NET build, JavaScript fixtures, authorization tests, and PostgreSQL/container/PDF smoke. Reviewer: automated maintenance. This verifies compilation and the tested JavaScript and PDF regression paths; no browser screenshots or physical prints were compared.
- Owner-facing staging acceptance: use an isolated instance with synthetic showroom/address and letter data plus the approved master. Compare Studio and each draft stage at the same calibrated 100% A4 scale; repeat narrow/mobile widths and confirm the entire sheet scales uniformly. Include single page and multi-page rich text, explicit line breaks, tables, images, and long addresses. Compare body/subject positions within 1 mm, address on every continuation, identical page numbers and final-page attribution; verify printed and downloaded PDF via Actual size/100%. Confirm prior approved PDF bytes unchanged. Approved-PDF address disappearance as reported on the live environment remains unverified; the prior mandatory-header repair is retained, not replaced. Never infer live deployment or print readiness from CI. No production update should occur before acceptance.


## Deployment lifecycle audit — 2026-12-25

LV-OPS-RESTORE-001 | High | Restore accepted relative paths as Docker bind mounts and pg_restore could continue after errors; timeout left service running despite failure. | Resolve path, exit on first restore error, stop service on failed health. | Acceptance: relative/absolute backup path tests, malformed archive abort, failed health leaves app stopped, successful restore preserves data; isolated restore evidence required. | FIXED—UNVERIFIED; no live host changes.

Verification, 2026-12-25: Exact code commit 1d49179bd5e070ec560eef8e545b489453bc8c7a: all 12 shell files passed bash -n; Build #960 (https://github.com/binesheb/lettervault/actions/runs/51782215312) passed all 15 steps including installer and container smoke. This does not exercise a full restore fault-injection or live restore drill; issue remains FIXED—UNVERIFIED for full acceptance.


### Clean reinstall contract — 2026-12-25

LV-OPS-REINSTALL-001 | High | Implicit Compose overrides and legacy names previously were not checked for ownership before reset. | Require canonical project, known services/volumes, resource ownership and fail-closed inventory; typed destructive confirmation; no automatic backup; verify resources removed before deleting old `.env` and calling `install.sh`. | Acceptance: mocked cancellation, collision, inventory error, failed removal and fresh no-backup handoff, with no production execution. | VERIFIED for shell syntax and mocked cancellation, ownership rejection, inventory failure, deletion failure and fresh no-backup handoff: exact code `09ef8bb80b21e2ec7960013363aa0f48812b016c`, [Build #961](https://github.com/binesheb/lettervault/actions/runs/51784858857), installer syntax step passed on 2026-12-25. Full workflow was still running at the time of this record; no live Docker reset was executed, and isolated deployment rehearsal remains open. Normal update/restore retains backup behavior.
