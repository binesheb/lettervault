# Implementation status — active development

Last updated: 2026-12-13

LetterVault is an active development build. The first-run setup, Superadmin governance and role permission model are now implemented in source. The GitHub workflow is being expanded to exercise first-run setup, Superadmin login and admin authorization against a disposable SQL Server container. **The production instance on jsplserver has not been updated or acceptance-tested.**

## Feature status

| Area | Status | Notes |
|---|---|---|
| First-run setup | Implemented in source; CI smoke test added | Fresh database routes to Setup. Company identity and initial Superadmin are committed atomically under a SQL application lock. A 192-bit one-time installer token is required, setup POST is rate-limited, invalid tokens are rejected, and setup closes after completion. CI exercises the full wizard. |
| Superadmin | Implemented in source | Global module and record access; server-side bypass; legacy upgrade promotes the first active Administrator; last active Superadmin cannot be disabled or demoted; additional Superadmins can be explicitly granted/revoked by an existing Superadmin. |
| Custom roles and permissions | Implemented in source; unit tests added | Explicit module/action permission list stored with each role; controller policies enforce permissions; role changes invalidate stale sessions. |
| User organization scope | Implemented; CI smoke-tested | Non-Superadmin accounts remain limited to own letters or matching department AND showroom assignments. CI verifies list/details/PDF scope, server-side Create/Edit validation and Archive/Restore scope. |
| Authentication | Implemented, basic | Cookie auth and BCrypt password hashing; role and permission claims are checked against current database state on each request. |
| Login protection | Implemented, basic | Five POST attempts per client IP per minute; no persistent account lockout or alerting. |
| Reverse proxy support | Implemented, configurable | Only explicitly trusted proxy IP is accepted through LETTERVAULT_TRUSTED_PROXY. |
| User administration | Implemented, basic | Create, disable/enable, reset password and update role/organization assignments. |
| Department/showroom master | Implemented | Unique shortcodes, display name, address, state, GSTIN and individual phone fields. |
| Letter creation/edit | Implemented, basic | Date → Showroom → Department; options filtered by active user assignments; sanitized HTML. |
| Reference numbering | Implemented; CI smoke-tested | JSPL/SHOWROOM-CODE/DEPARTMENT-CODE/YYYY-YY/000001; per showroom/department/FY counter; SQL locking; CI verifies independent showroom/department sequences. |
| Search and archive | Implemented, basic | Server-side scope, filters, pagination, archive/restore. |
| Company branding | Implemented | Logo stored in persistent volume; file-signature checks and 2 MB limit. |
| Letterhead | Partially implemented | Showroom-specific details render in preview/PDF; final approved stationery geometry and print fidelity still require business approval. |
| PDF generation | Partially implemented; generation smoke-tested | Private PDF storage, valid PDF output and sanitised content; rich-text rendering and print acceptance still need work. |
| Audit | Partially implemented | Correspondence creation/update/download, archive and selected admin events; full login/view/search and permission-change coverage remains. |
| Database schema lifecycle | Not production-ready | Existing schema is upgraded with additive SQL and EnsureCreated; a formal EF Core migration/adoption process is still required. |
| Docker deployment | Implemented, not production-certified | Compose stack and installer preserve persistent volumes; CI uses disposable containers only. |
| CI | Active validation | .NET 8 restore/build, permission unit tests, installer syntax and disposable SQL Server tests for first-run setup, invalid token rejection, Superadmin, custom roles, correspondence numbering, PDF generation, scope and Archive/Restore. Latest workflow result must be checked before release. |

## Required before production rollout

1. Confirm the latest CI run passes, including first-run wizard submission, Superadmin login, admin access and setup closure.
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
