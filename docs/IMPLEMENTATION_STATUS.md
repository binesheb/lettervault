# Current PostgreSQL clean-install work — 2026-12-19

Branch: feat/postgresql-clean-reinstall. This work is separate from main; do not pull it on the production host until the pull request is reviewed and merged.

Implementation added on this branch:
- Npgsql EF Core provider and PostgreSQL 18 Compose service.
- Initial PostgreSQL schema migration and startup Database.MigrateAsync().
- Dedicated non-superuser lettervault_app role created by the PostgreSQL init script.
- PostgreSQL row locks for letter approval/submission and transaction advisory locks for first-run setup and Superadmin governance.
- Atomic INSERT ... ON CONFLICT reference counter allocation.
- PostgreSQL-aware installer, updater, destructive reinstall guard, environment example and deployment/security documentation.
- CI updated for PostgreSQL container smoke tests, migration history/schema assertions, role privilege assertion and shell syntax checks.

**Verification status: NOT YET VERIFIED.** No GitHub Actions run for this branch has been inspected yet. No production host, existing SQL Server database, Docker volume, firewall or reverse proxy has been changed. The migration is a fresh PostgreSQL baseline only; it does not import existing SQL Server data. Do not run reinstall.sh until the branch CI is green and the final release instructions are confirmed.

Last updated: 2026-12-19

Architecture and security references: [Current-state architecture](ARCHITECTURE.md), [Security policy](../SECURITY.md), [Canonical implementation roadmap](IMPLEMENTATION-ROADMAP.md).

LetterVault is an active development build. The requested first-run setup, Superadmin governance, custom role permissions, showroom master data, scoped correspondence access and reference numbering are implemented in source. The GitHub workflow exercises these features against a disposable SQL Server container, including PDF generation, concurrent setup submission and concurrent reference allocation. CI run #282 passed the full smoke-test suite for that earlier code checkpoint. **The production instance on jsplserver has not been updated or acceptance-tested.**

## Feature status

| Area | Status | Notes |
|---|---|---|
| First-run setup | Implemented; CI smoke-tested | Fresh database routes to Setup. Company identity and initial Superadmin are committed atomically under a SQL application lock. A 192-bit one-time installer token is required, setup POST is rate-limited, invalid tokens are rejected, and setup closes after completion. CI exercises invalid-token rejection and concurrent valid setup submissions; only one initial account is created. |
| Superadmin | Implemented; CI smoke-tested | Global module and record access; server-side bypass; legacy upgrade promotes the first active Administrator; last active Superadmin cannot be disabled or demoted; additional Superadmins can be granted/revoked by an existing Superadmin; stale sessions are invalidated; last-admin protection is serialized with a SQL application lock. |
| Custom roles and permissions | Implemented; unit-tested and CI smoke-tested | Explicit module/action permission list stored with each role; controller policies enforce permissions; role changes invalidate stale sessions; delegated user managers cannot assign permissions they do not hold. |
| User organization scope | Implemented; CI smoke-tested | Non-Superadmin accounts remain limited to own letters or matching department AND showroom assignments. CI verifies list/details/PDF scope, server-side Create/Edit validation and Archive/Restore scope. |
| Authentication | Implemented, basic | Cookie auth and BCrypt password hashing; role and permission claims are checked against current database state on each request. Secure cookies are the default; the explicit trusted-LAN HTTP installer mode uses SameAsRequest and therefore does not encrypt credentials/session cookies on HTTP. |
| Login protection | Implemented, basic | Five POST attempts per client IP per minute; no persistent account lockout or alerting. |
| Reverse proxy support | Implemented, configurable | Only explicitly trusted proxy IP is accepted through LETTERVAULT_TRUSTED_PROXY. |
| User administration | Implemented; CI smoke-tested | Create, disable/enable, reset password, update role/organization assignments and optionally assign an active Reporting Manager with approval permission. Self/circular reporting is rejected; pending approvers cannot be disabled or stripped of approval permission. |
| Department/showroom master | Implemented | Unique shortcodes, display name, address, state, GSTIN and individual phone fields. |
| Letter creation/edit | Implemented; CI smoke-tested | Date → Showroom → Department; new letters save as unnumbered Drafts; only the creator can edit Draft/Rejected letters; content is sanitized. |
| Reference numbering | Implemented; CI smoke-tested | Configurable template defaults to `JSPL/{SHOWROOM}/{DEPARTMENT}/{YEAR}/{SEQ}`; per showroom/department/FY counter derived from letter date; allocated only during successful approval; approval, counter, reference and audit event commit in one transaction. CI verifies sequential and concurrent allocation. |
| Approval workflow | Implemented on main; CI smoke-tested | Optional Reporting Manager routing; creator self-approval only when no manager is assigned; manager-only approval/rejection, reasoned rejection/resubmission, approval inbox and narrow approver access. |
| Search and archive | Implemented; CI smoke-tested | Server-side scope, Draft/Pending/Rejected/Approved/Archived filters, pagination; only approved letters can be archived/restored. |
| Company branding | Implemented | Logo stored in persistent volume; file-signature checks and 2 MB limit. |
| Letterhead | Partially implemented | Showroom-specific details render in preview/PDF; final approved stationery geometry and print fidelity still require business approval. |
| PDF generation | Partially implemented; generation smoke-tested | Private PDF storage, valid PDF output and sanitised content; rich-text rendering and print acceptance still need work. |
| Audit | Partially implemented | Draft creation/update, submission, approval/rejection, reference allocation, manager assignment, PDF download and archive/restore are recorded; broader login/view/search and security-event coverage remains. |
| Database schema lifecycle | Not production-ready | Existing schema is upgraded with additive SQL and EnsureCreated; a formal EF Core migration/adoption process is still required. `ops/sqlserver-preflight.sql` provides read-only inventory before planning adoption. |
| Docker deployment | Implemented, not production-certified | Installer publishes the app on all host interfaces for trusted-LAN HTTP with an explicit cookie-policy opt-in; SQL Server remains unpublished. Firewall rules are operator-managed; Nginx HTTPS is a later deployment step. CI uses disposable containers only. |
| CI | .NET 10 pipeline passed; security and dependency checks passed | Run #466 passed NuGet vulnerability audit, Release build, authorization/approval policy tests, installer syntax and full SQL Server/Docker Compose workflow smoke test for the merged Reporting Manager workflow. No staging or restored-legacy-database rehearsal has been performed. |

## Required before production rollout

1. Confirm the latest CI run passes, including concurrent first-run requests, invalid token rejection, Superadmin promotion/revocation, role escalation protection, correspondence numbering, PDF generation and all scope checks.
2. Run the first-run and existing-database upgrade test plan in an isolated environment with a copy of the current SQL database.
3. Deploy to a staging instance on jsplserver and complete the access-control acceptance matrix, including direct URL tests and showroom/department scope.
4. Adopt a controlled EF Core migration strategy for future schema changes.
5. Before staff/public access beyond a secured LAN, configure and verify Nginx HTTPS, the exact trusted proxy IP, forwarded HTTPS headers and firewall restrictions. The cookie policy defaults to Secure=Always; the installer-managed LAN HTTP exception uses SameAsRequest only because the operator explicitly opted in. Plain HTTP must remain limited to a trusted isolated LAN.
6. Run `ops/sqlserver-preflight.sql` against the existing database and confirm production SQL Server edition/licensing. Compose supports `MSSQL_PID`; it still defaults to Developer, which is not for production.
7. Validate PDF output and letterhead geometry against the approved company stationery.
8. Complete audit coverage and operational monitoring.
9. Back up SQL, PDF and branding volumes; test restoration.
10. Load-test expected concurrent users, document volumes, search, numbering and PDF generation.

## Data safety

Never use docker compose down -v, volume pruning, database recreation or reset commands against production. The SQL database, PDF archive and branding are separate persistent volumes and must be backed up and restored together.


## Runtime upgrade status — 2026-12-14

A .NET 10 migration has been committed to the application and test project, with EF Core SQL Server provider 10.0.16 and .NET 10 Docker build/runtime images. See [the canonical implementation roadmap](IMPLEMENTATION-ROADMAP.md) for commit references and verification gates.

**Status: FIXED—UNVERIFIED pending staging acceptance.** The workflow selects `10.0.x`; runs #342, #358 and #359 passed restore, Release build, authorization tests, installer syntax and Compose/container smoke test. Run #358 also verifies Secure, HttpOnly and SameSite=Lax on the authentication cookie; run #359 includes HTML sanitization regression tests. This environment has no local .NET SDK or Docker CLI, and staging validation has not been performed. Do not deploy until the existing-database upgrade, production SQL edition, HTTPS/network topology, backup/restore and rollback are validated in staging.


## Follow-up implementation and CI — 2026-12-14

- `Program.cs` originally set authentication cookies to `CookieSecurePolicy.Always` (commit `3eef25d1c11d98c07fae63c1cb2e58d76af5cd0a`). The trusted-LAN HTTP change preserves Always as the default and uses SameAsRequest only when `LETTERVAULT_ALLOW_INSECURE_HTTP=true`.
- `docs/DEPLOYMENT.md` and `README.md` describe trusted-LAN HTTP for initial installation, its transport-security limitations, and the planned Nginx HTTPS transition; the initial Superadmin password is created in the browser wizard, not printed by the installer.
- Source review confirmed `LettersController.Details` sanitizes stored HTML before the Razor view renders it. Legacy HTML regression tests remain a gap.
- Production is still NOT READY: no staging or live-host test has been performed. SQL Server Developer licensing, formal EF Core migrations, proxy/firewall/host-port validation, container hardening, PDF licensing/fidelity, audit completeness and recovery/load testing remain open.


## Security regression coverage — 2026-12-14

- Added `tests/LetterVault.Tests/HtmlSanitizerTests.cs` for script removal, event-handler removal, JavaScript URL removal and preservation of safe formatting. Run #359 passed.
- Added a GitHub Actions login-response assertion for the `LetterVault.Auth` cookie attributes Secure, HttpOnly and SameSite=Lax. Run #358 passed.
- Added NuGet direct/transitive vulnerability reporting to CI; run #360 is the verification run for this step.
- These tests do not replace authenticated MVC tests, forwarded-header spoofing tests or production network verification.


## Database and dependency preflight — 2026-12-14

- Added `ops/sqlserver-preflight.sql` as a read-only inventory for edition/version, LetterVault data/log file sizes, recovery model, compatibility level and approximate table row counts. It has not been executed against production.
- Compose now allows an explicit `MSSQL_PID` override; Developer remains the default for existing deployments and is not a production edition. Production edition selection remains blocked pending actual database-size/workload measurement and licensing approval.
- GitHub Actions run #360 reported no vulnerable direct or transitive NuGet packages for the application or test project in the configured NuGet sources. This is a point-in-time dependency scan, not a guarantee against future advisories.


## Network exposure default — 2026-12-14

- Compose now binds the published application port to `127.0.0.1` by default. New installs receive this default; existing `.env` files receive it only when `LETTERVAULT_BIND_ADDRESS` is absent. An explicit existing binding is preserved. GitHub Actions run #383 passed the runtime `docker compose port lettervault 8080` assertion confirming the loopback binding.
- Host-based reverse proxies can connect through loopback. A proxy in Docker must use a dedicated private Docker network or a private host-interface binding with firewall rules limited to the proxy source; do not expose the app port publicly.
- Run #383 (`49340270125`) passed the actual runtime binding assertion. This is proof of the CI Compose configuration only, not the effective binding on `jsplserver`. Verify the running Compose configuration and host firewall before staff access.


## Container runtime privilege reduction — 2026-12-14

- Compose now enables an init process, `no-new-privileges:true`, and drops all Linux capabilities from the LetterVault application container.
- CI run #389 (`49340839306`) inspected the running container HostConfig and passed assertions that `CapDrop=[ALL]` and `SecurityOpt` contains `no-new-privileges:true`. Run #388 (`49340802185`) also passed the full container smoke test with the runtime restrictions active.
- The application is not yet non-root and root filesystem is not read-only. Those changes need a tested persistent-volume ownership and ASP.NET Data Protection key strategy; do not claim full container hardening.


## EF Core migration planning — 2026-12-14

- Added `docs/EF-CORE-MIGRATION-ADOPTION.md` with staged discovery, fresh-database migration, existing-database baseline/adoption, backup, recovery and release gates.
- This is a planning artifact only. No migration classes have been generated, no migration has been applied, and no production/staging database was accessed.

## Release-gate revalidation — 2026-12-15

- CI run #401 for commit `9f8616da9db78dcd1ee2fc871d9e6f7cdfd1b2a5` completed successfully. It includes restore, vulnerability audit, Release build, authorization tests, installer syntax validation and the disposable SQL Server Compose/container smoke test.
- Re-fetched current source: `LettersController.Create/Edit` sanitizes rich-text HTML before persistence; `LettersController.Details` sanitizes legacy stored HTML before Razor rendering; `PdfService.GenerateAsync` sanitizes again before PDF parsing. This is source evidence; it does not replace dedicated legacy-content regression tests.
- Confirmed the application sets `QuestPDF.Settings.License = LicenseType.Community`. QuestPDF Community eligibility is not verified for the intended legal licensee. The current licence terms use a consolidated annual gross-revenue threshold of USD 1,000,000 for ordinary businesses and exclude publicly traded and public-sector entities. See [QuestPDF licence guide](https://www.questpdf.com/license/guide.html). This remains a production release blocker pending a documented finance/legal decision.
- Confirmed `docker-compose.yml` still defaults `MSSQL_PID` to `Developer`. Microsoft states Developer is for non-production; production SQL Server requires a valid production licence (Express is available as a free production edition subject to its limits). The installer warns but does not enforce a production edition selection. This remains a deployment safety gap; no production edition has been selected or changed.
- Rechecked that the application container still runs as root and does not have a read-only root filesystem. No change was made because existing PDF/branding volume ownership and ASP.NET Data Protection key persistence need a tested transition.
- No staging or production database, host, firewall, reverse proxy, backup, or Docker volume was accessed or changed.


## SQL transport security — 2026-12-15

- Changed Compose and fallback appsettings connection strings from `Encrypt=False` to `Encrypt=True` (commits `f6b8878f3c068b01aeae43e7b410b7cb688a9d45` and `7befab6d73a1ae7e769fb494ed6a22cf4083cdce`).
- `TrustServerCertificate=True` remains in place temporarily. Traffic encryption is requested, but SQL Server certificate identity is not validated. Finding LETTERVAULT-SEC-002 remains IN PROGRESS, not fixed. Tracked in [issue #16](https://github.com/binesheb/lettervault/issues/16).
- Full closure requires a trusted SQL Server certificate with `sqlserver` SAN, CA trust in the app container, `TrustServerCertificate=False`, and CI/runtime positive and negative certificate-validation tests.
- CI run #408 passed the full build, tests and disposable Compose smoke test with the Compose connection string requiring TLS encryption. This proves the test SQL container accepts the encrypted connection; it does not prove certificate identity validation. Do not deploy until the production certificate plan is implemented and verified.


## Reporting Manager approval workflow — 2026-12-17

- Product decision approved: Reporting Manager assignment is optional. If assigned, only the active assigned manager may approve/reject the creator's submitted letter. If no Reporting Manager is assigned, the creator may approve their own draft.
- Drafts, pending approvals and rejected letters must have no official reference number. Reference allocation occurs only on successful approval and must be atomic with the approval decision.
- Detailed state, authorization, manager assignment, deactivation, audit, migration and acceptance requirements are in [REPORTING-MANAGER-APPROVAL-WORKFLOW.md](REPORTING-MANAGER-APPROVAL-WORKFLOW.md).
- PRD updated to v1.1 and roadmap item LV-WF-001 added.
- Historical status at feature-branch development (2026-12-17, superseded by the PR #17 main merge below): implementation covered optional Reporting Manager assignment, cycle/self-assignment validation, approver snapshotting, draft/pending/rejected/approved states, manager-only decisions, transactional reference allocation, approval inbox, approver PDF access, audit events and legacy schema upgrade logic.
- GitHub Actions run #466 on implementation commit `729a353` passed restore, NuGet vulnerability audit, Release build, authorization-policy tests, installer syntax validation and the full SQL Server/Docker Compose smoke test. The smoke test covers unnumbered drafts, self-approval without a manager, assigned-manager routing, creator bypass denial, manager inbox and cross-scope review, approval/PDF, rejection, correction/resubmission and concurrent reference allocation. Existing production data and deployment have not been touched; a restored legacy-database upgrade rehearsal and staging acceptance remain outstanding.


## Main-branch merge verification — 2026-12-19

- PR #17 (optional Reporting Manager approval workflow) is merged into `main` at commit `09d644e87fe508c8fe1f471335786a79d16ba51c`; CI run #466 passed the full workflow.
- PR #18 (safe in-place updater) is merged into `main` at commit `38338833d893fc279b2b9941ad065fe8e3f090bd`; CI run #479 passed all nine workflow steps. `CookieSecurePolicy.Always` and loopback-only host binding remain in force.
- PR #19 (reference-template single-source formatting and duplicate-token validation) is merged into `main` at commit `fab860be43b6d84777a766fdbab5e9a0f23a657e`; CI run #480 passed all nine workflow steps.
- PR #21 merged the PRD v1.2, roadmap, README and requirements traceability reconciliation into `main` at commit `0c6382fc2e9dae86a6f47a734ade1dc5511df344`.
- PR #22 merged updater serialization and app-only recreation into `main` at commit `f0192aa9e7dbc028aed5e7cf386450c3031ec704`; CI run #503 passed restore, vulnerability audit, Release build, policy tests, shell syntax and SQL Server/Docker Compose smoke test. The updater does not automatically roll back application code.
- Production readiness remains separate from repository merge status. Staging acceptance, restored legacy-database rehearsal, SQL Server certificate validation, QuestPDF licensing, backup/restore and production network verification remain open.
