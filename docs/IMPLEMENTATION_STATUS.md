# Implementation status — active development

Last updated: 2026-12-13

LetterVault is an active development build. The requested first-run setup, Superadmin governance, custom role permissions, showroom master data, scoped correspondence access and reference numbering are implemented in source. The GitHub workflow exercises these features against a disposable SQL Server container, including PDF generation, concurrent setup submission and concurrent reference allocation. CI run #282 passed the full smoke-test suite for this code checkpoint. **The production instance on jsplserver has not been updated or acceptance-tested.**

## Feature status

| Area | Status | Notes |
|---|---|---|
| First-run setup | Implemented; CI smoke-tested | Fresh database routes to Setup. Company identity and initial Superadmin are committed atomically under a SQL application lock. A 192-bit one-time installer token is required, setup POST is rate-limited, invalid tokens are rejected, and setup closes after completion. CI exercises invalid-token rejection and concurrent valid setup submissions; only one initial account is created. |
| Superadmin | Implemented; CI smoke-tested | Global module and record access; server-side bypass; legacy upgrade promotes the first active Administrator; last active Superadmin cannot be disabled or demoted; additional Superadmins can be granted/revoked by an existing Superadmin; stale sessions are invalidated; last-admin protection is serialized with a SQL application lock. |
| Custom roles and permissions | Implemented; unit-tested and CI smoke-tested | Explicit module/action permission list stored with each role; controller policies enforce permissions; role changes invalidate stale sessions; delegated user managers cannot assign permissions they do not hold. |
| User organization scope | Implemented; CI smoke-tested | Non-Superadmin accounts remain limited to own letters or matching department AND showroom assignments. CI verifies list/details/PDF scope, server-side Create/Edit validation and Archive/Restore scope. |
| Authentication | Implemented, basic | Cookie auth and BCrypt password hashing; role and permission claims are checked against current database state on each request. |
| Login protection | Implemented, basic | Five POST attempts per client IP per minute; no persistent account lockout or alerting. |
| Reverse proxy support | Implemented, configurable | Only explicitly trusted proxy IP is accepted through LETTERVAULT_TRUSTED_PROXY. |
| User administration | Implemented, basic | Create, disable/enable, reset password and update role/organization assignments. |
| Department/showroom master | Implemented | Unique shortcodes, display name, address, state, GSTIN and individual phone fields. |
| Letter creation/edit | Implemented, basic | Date → Showroom → Department; options filtered by active user assignments; sanitized HTML. |
| Reference numbering | Implemented; CI smoke-tested | JSPL/SHOWROOM-CODE/DEPARTMENT-CODE/YYYY-YY/000001; per showroom/department/FY counter; SQL locking; CI verifies independent counters, sequential increments and concurrent allocations. |
| Search and archive | Implemented, basic | Server-side scope, filters, pagination, archive/restore. |
| Company branding | Implemented | Logo stored in persistent volume; file-signature checks and 2 MB limit. |
| Letterhead | Partially implemented | Showroom-specific details render in preview/PDF; final approved stationery geometry and print fidelity still require business approval. |
| PDF generation | Partially implemented; generation smoke-tested | Private PDF storage, valid PDF output and sanitised content; rich-text rendering and print acceptance still need work. |
| Audit | Partially implemented | Correspondence creation/update/download, archive and selected admin events; full login/view/search and permission-change coverage remains. |
| Database schema lifecycle | Not production-ready | Existing schema is upgraded with additive SQL and EnsureCreated; a formal EF Core migration/adoption process is still required. |
| Docker deployment | Implemented, not production-certified | Compose stack and installer preserve persistent volumes; CI uses disposable containers only. |
| CI | Passed on current code checkpoint | .NET 8 restore/build, permission unit tests, installer syntax and disposable SQL Server tests for first-run setup, invalid token rejection, Superadmin promotion/revocation, custom roles, role-assignment escalation prevention, correspondence numbering, PDF generation, department/showroom scope, Create/Edit validation and Archive/Restore. The latest commit still requires its own green run before release. |

## Required before production rollout

1. Confirm the latest CI run passes, including concurrent first-run requests, invalid token rejection, Superadmin promotion/revocation, role escalation protection, correspondence numbering, PDF generation and all scope checks.
2. Run the first-run and existing-database upgrade test plan in an isolated environment with a copy of the current SQL database.
3. Deploy to a staging instance on jsplserver and complete the access-control acceptance matrix, including direct URL tests and showroom/department scope.
4. Adopt a controlled EF Core migration strategy for future schema changes.
5. Configure HTTPS/reverse proxy and secure cookie settings; review firewall and network exposure.
6. Confirm SQL Server production edition/licensing; CI and current Compose use Developer edition for development/testing.
7. Validate PDF output and letterhead geometry against the approved company stationery.
8. Complete audit coverage and operational monitoring.
9. Back up SQL, PDF and branding volumes; test restoration.
10. Load-test expected concurrent users, document volumes, search, numbering and PDF generation.

## Data safety

Never use docker compose down -v, volume pruning, database recreation or reset commands against production. The SQL database, PDF archive and branding are separate persistent volumes and must be backed up and restored together.


## Runtime upgrade status — 2026-12-14

A .NET 10 migration has been committed to the application and test project, with EF Core SQL Server provider 10.0.16 and .NET 10 Docker build/runtime images. See [the canonical implementation roadmap](IMPLEMENTATION-ROADMAP.md) for commit references and verification gates.

**Status: FIXED—UNVERIFIED.** The GitHub Actions workflow still selects .NET 8 because the connected GitHub write action blocked the workflow-file update. This makes CI incompatible with the new `net10.0` target until an authorised workflow edit changes the SDK selector to `10.0.x`. The current execution environment has no .NET SDK or Docker CLI, and no successful CI run or staging validation has been observed for the upgraded commits. Do not deploy this upgrade to production until the workflow is aligned and the complete restore/build/test/container/staging sequence passes.
