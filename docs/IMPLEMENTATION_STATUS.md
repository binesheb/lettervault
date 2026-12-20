# Implementation status — LetterVault / JCMS

Last reviewed: 2026-12-20  
Authoritative product scope: [PRD v1.2](PRD.md)  
Current branch: `main`  
Current commit: [`78d64f7a858e8fc8db0e7567b03ba2952f289bbb`](https://github.com/binesheb/lettervault/commit/78d64f7a858e8fc8db0e7567b03ba2952f289bbb)

## Current verification

<badge color="success">CI passed</badge> [GitHub Actions run #50625696047](https://github.com/binesheb/lettervault/actions/runs/50625696047) completed successfully against the current main commit.

Verified in that run:
- Release build: **0 warnings, 0 errors**.
- NuGet direct/transitive vulnerability audit: no vulnerable packages reported by the configured sources.
- Inline JavaScript syntax validation: 8 blocks across 5 Razor views, plus Letterhead Studio interaction regression checks.
- Automated .NET tests: **77 passed, 0 failed**.
- Installer/update/reinstall/PostgreSQL scripts: Bash syntax checks passed.
- PostgreSQL init-script permissions repair test passed.
- Docker Compose/PostgreSQL/application smoke test passed, including the startup compatibility/schema checks.

CI proves the scenarios exercised by the workflow. It does not prove production host configuration, browser behaviour at every screen size, print fidelity, legal licensing, backup restoration, load targets or production availability.

## Current repository state

The PostgreSQL 18 / Npgsql implementation is merged into `main`. The deployment model is a Docker Compose application with a private PostgreSQL service, a non-superuser application database role, EF Core migrations and three persistent volumes (database, generated PDFs, branding).

Earlier notes describing PostgreSQL as an unmerged feature branch or instructing operators to wait for PR #24 are historical and superseded by this status.

The repository currently includes:
- ASP.NET Core 10 MVC application and EF Core 10 / Npgsql.
- PostgreSQL 18 clean-install baseline migration and idempotent startup compatibility handling.
- Local authentication, permission-based roles, Superadmin governance and database-backed cookie revalidation.
- Password-reset session invalidation using a password-version fingerprint.
- Department AND showroom access scope, with the narrow Administrator exception for legacy letters that have no showroom metadata.
- Reporting Manager approval, rejection/resubmission and approval-time reference allocation.
- Semantic letterhead placeholders, A4 artwork, body/footer boundaries and immutable approval snapshots.
- Docker Compose, fresh installer, safe updater and explicit destructive clean-reinstall script.
- Automated policy/unit tests and a GitHub Actions PostgreSQL end-to-end smoke test.

## Data migration boundary

The PostgreSQL release is a clean-install conversion. It does not import existing SQL Server users, letters, issued references, counters, audit history, PDFs or branding. The destructive `reinstall.sh` removes LetterVault database and file volumes, old environment credentials and specifically named legacy SQL Server resources after the operator enters the exact confirmation phrase.

If any existing LetterVault data must be retained, do not run `reinstall.sh`. Arrange a separate tested export/import project first.

## Deployment scripts

| Script | Purpose | Data behaviour |
|---|---|---|
| `install.sh` | Fresh install or repeat deployment/configuration | Preserves existing PostgreSQL, PDF and branding volumes and existing `.env`; generates missing secrets only when safe |
| `update.sh` | Fast-forward `main`, rebuild and recreate only the app container | Preserves `.env` and all named volumes; no automatic rollback |
| `reinstall.sh` | Explicit clean PostgreSQL reset | Destructive; removes LetterVault project volumes and explicitly named legacy SQL Server resources after exact confirmation |
| `ops/postgres/10-create-app-role.sh` | Create/repair the non-superuser PostgreSQL application role | Runs only during fresh PostgreSQL volume initialization |
| `ops/postgres/prepare-init-script.sh` | Normalize init-script permissions for PostgreSQL entrypoint execution | Idempotent file-permission repair |
| `scripts/audit-nuget.sh` | Fail CI if direct/transitive NuGet vulnerabilities are reported | Read-only dependency audit |
| `scripts/validate-inline-js.mjs` | Parse inline JavaScript and enforce Studio regression invariants | Read-only source validation |

The obsolete SQL Server-only operational preflight script has been removed from `ops/`.

## PRD implementation disposition

| Requirement group | Current disposition | Remaining acceptance |
|---|---|---|
| FR-001, FR-002, FR-006, FR-008, FR-010, FR-012, FR-014, FR-015 | Implemented in code; automated policy and PostgreSQL workflow coverage passes | Business/staging acceptance and complete authenticated negative-route matrix |
| FR-003 | Partially implemented | Rich text, basic formatting and tables exist; image upload/embedding and safe image persistence are not yet proven end-to-end in PDF output |
| FR-004 | Implemented in code; shared semantic geometry and approval snapshots are used by browser/PDF renderers | 1 mm visual comparison at 100% A4 print scale, multi-page overlap/clipping and physical stationery validation |
| FR-005 | Approved-only PDF generation and private persistent storage are implemented and smoke-tested | Legal QuestPDF licence decision and print fidelity acceptance |
| FR-007, FR-009 | Search/filtering and correspondence metadata are implemented | Search/dashboard performance and large-volume behaviour |
| FR-011, FR-013 | Local authentication, setup token, role policy and validated reference format are implemented | Production security review and staging role/numbering acceptance |
| FR-016 | Audit events are recorded with module classification; initial setup and key user-security changes are included | Full audit coverage review and failure-injection/atomicity verification for all administrative/file operations |
| NFR response time, 99% availability, 100 concurrent users / 100,000 documents | Not demonstrated | Repeatable load, resilience and availability tests |
| Production HTTPS, backup/restore, monitoring and audit retention | Not production-verified | Staging deployment and coordinated recovery rehearsal |

## Release gates still open

1. Configure HTTPS through Nginx or an equivalent trusted reverse proxy; restrict direct application-port access and verify firewall rules. Fresh installation deliberately enables trusted-LAN HTTP on all host interfaces, so firewall restriction is mandatory until HTTPS is configured.
2. Complete a coordinated backup and restore test for PostgreSQL, PDFs and branding.
3. Confirm QuestPDF licence eligibility for the actual legal entity and intended use.
4. Compare the approved master artwork and generated PDFs at 100% A4 print scale across showrooms and long/multi-page letters.
5. Complete end-to-end image upload/embedding and verify images survive sanitization and render in generated PDFs.
6. Run performance and resilience tests against the PRD capacity and response-time targets.
7. Complete security review of authenticated routes, audit completeness/atomicity, container hardening, dependency/licence scanning, external CDN integrity/version pinning and CI action supply-chain controls.
8. Rehearse update failure, database migration recovery and clean restore on a staging host.

No production host, database, Docker volume, firewall or reverse proxy change is implied by repository CI or this status document.
