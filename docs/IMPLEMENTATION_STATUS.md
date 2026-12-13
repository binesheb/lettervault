# Implementation status — LetterVault

Last reviewed: 2026-12-13  
PRD: [PRD.md](PRD.md) v2.0  
Traceability: [REQUIREMENTS_TRACEABILITY.md](REQUIREMENTS_TRACEABILITY.md)  
Reviewed main commit: `f2deab1db3a4c7856c471726bfd2291f56aec810`

> This is an evidence-based engineering snapshot, not a production certification. A feature can be implemented in source and still require integration, business acceptance or production verification.

## Current assessment

LetterVault has a working ASP.NET Core MVC application foundation with local authentication, user/organisation administration, correspondence CRUD, scoped access, annual reference numbering, PDF generation, search, archive controls, audit events and Docker packaging.

The repository is still an active development baseline. Production rollout is blocked until the critical database lifecycle, production licensing, security, PDF acceptance and backup/restore work is completed.

## Feature status

| Area | Status | Evidence / qualification |
|---|---|---|
| Local authentication | Implemented, basic | Cookie authentication and BCrypt password hashing |
| Login abuse protection | Partial | Five POST attempts per client IP per minute; proxy-path and operational monitoring need validation |
| Roles / permission profiles | Implemented, basic | Administrator, User and ReadOnly profiles; named roles map to permission profiles |
| User administration | Implemented, basic | Create, activate/deactivate and password reset |
| Multiple department assignments | Implemented | UserDepartment assignments and legacy single assignment support |
| Multiple showroom assignments | Implemented | UserShowroom assignments and legacy single assignment support |
| Combined access scope | Implemented in main; acceptance pending | Own letter OR department AND showroom; shared access uses active assignments |
| Stale account/role revalidation | Implemented in main | Active account/role revalidated by cookie event service; end-to-end test remains required |
| Department/showroom administration | Implemented, basic | Admin-managed active entities |
| Letter creation/editing | Implemented, basic | Required date, department, showroom, subject and HTML body |
| Reference numbering | Implemented for current policy | Calendar-year shared counter; configurable prefix, format and padding; serializable transaction |
| Financial-year / per-showroom / per-department numbering | Not approved / not implemented in main | Treat PR #12 as a proposal until product owner decision and merge |
| Search and pagination | Implemented, basic | Server-side filters and pagination; no body full-text search |
| Archive and restore | Implemented, basic | Administrator actions; archive records remain in database |
| Rich-text authoring | Partial | Editor integration exists; Word paste and complex content require acceptance |
| A4 preview | Implemented, visual validation pending | Browser preview must be compared to generated output |
| Letterhead/logo administration | Partial | Header/footer settings and logo upload exist; approved stationery geometry not signed off |
| PDF generation | Partial | QuestPDF; rich formatting, tables, images, fonts and page breaks need validation |
| Private PDF storage | Implemented in application design | App_Data path mounted in persistent volume outside wwwroot; verify deployed mount and access |
| Audit trail | Partial | Several letter and admin events recorded; full authentication/security audit and retention policy remain |
| Docker installer | Implemented, not production-certified | Compose stack and persistent SQL/PDF/branding volumes |
| SQL edition/licensing | Production blocker | Compose currently selects SQL Server Developer; production edition/licence required |
| Database schema lifecycle | Production blocker | EnsureCreated plus startup SQL; migration/adoption strategy required |
| HTTPS / reverse proxy | Partial | Forwarded-header trust configuration and HSTS; production TLS/cookie path must be validated |
| CI | Implemented, limited coverage | Build/container checks and policy tests exist; verify latest workflow run before release |
| Deployment automation | Not production-accepted | Review open deployment PR/workflow, credentials, rollback and jsplserver test |
| Backup/restore | Not verified | SQL, PDF and branding volumes need consistent backup and successful restore rehearsal |
| Capacity/performance | Not verified | 100 concurrent users and 100k records remain untested |
| Third-party licensing | Decision required | Confirm CKEditor and QuestPDF terms for intended company use |

## Release blockers (P0)

1. Design and test EF Core migrations/adoption for existing installations; remove dependence on ad-hoc startup schema changes as the long-term upgrade strategy.
2. Select and configure a production-licensed SQL Server edition.
3. Implement and test password-reset session invalidation.
4. Complete access-control integration tests against SQL Server and the deployed application, including direct PDF URLs, counts, pagination and assignment revocation.
5. Approve the official letterhead and validate PDF output for normal, long, table-heavy and image-containing letters.
6. Implement and rehearse backups/restores for SQL data, generated PDFs and branding assets.
7. Enforce and verify HTTPS, secure cookies, trusted proxy configuration and secret handling.
8. Confirm production licence eligibility for all relevant third-party components.

## P1 operational completion

- Complete audit coverage for login events, user/role/assignment/letterhead/numbering administration and relevant document access.
- Define audit retention, export and review ownership.
- Add integration tests for CRUD, archive/restore, reference concurrency and PDF access.
- Add health checks, monitoring and operational alerting.
- Load-test search, reference allocation and PDF generation.
- Reconcile deployment automation with the production host and prove safe rollback/forward recovery.
- Update operational documentation with tested commands and recovery evidence.

## Verification log

| Date | Commit / environment | Verification | Result |
|---|---|---|---|
| 2026-12-13 | `f2deab1`, GitHub main | Repository source/document review for PRD baseline | Completed; not a runtime test |
| Pending | PR CI run | Build, unit tests, container smoke test | To be recorded after PR checks |
| Pending | Isolated jsplserver test environment | Access, PDF, migrations, backup/restore and proxy acceptance | Not run in this documentation change |

## Maintenance rules

- Update this file only when new code/test/deployment evidence exists.
- Record the exact commit SHA and environment for each verification.
- Keep requirement-level details in REQUIREMENTS_TRACEABILITY.md.
- Do not claim production acceptance from compilation, unit tests or container startup alone.
- Update this file and the traceability matrix alongside significant feature pull requests.
