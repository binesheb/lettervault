# Implementation status — LetterVault / JCMS

Last reviewed: 2026-12-20  
Authoritative product scope: [PRD v1.2](PRD.md)  
Release evidence: [GitHub Actions](https://github.com/binesheb/lettervault/actions)

## Current repository state

The PostgreSQL 18 / Npgsql implementation is merged into `main`. The current deployment model is a Docker Compose application with a private PostgreSQL service, a non-superuser application database role, EF Core migrations, and three persistent volumes (database, generated PDFs, branding).

This document supersedes earlier notes that described PostgreSQL as an unmerged feature branch or instructed operators to wait for PR #24. Those notes are historical and are not the current deployment instructions.

The repository contains:
- ASP.NET Core 10 MVC application and EF Core 10 / Npgsql.
- PostgreSQL 18 clean-install baseline migration and startup migration handling.
- Local authentication, permission-based roles, Superadmin governance and database-backed cookie revalidation.
- Department AND showroom access scope, Reporting Manager approval, rejection/resubmission and approval-time reference allocation.
- Semantic letterhead placeholders, shared A4 artwork, content boundaries and immutable approval snapshots.
- Docker Compose, fresh installer, safe updater and explicit destructive clean-reinstall script.
- Unit/policy tests and a GitHub Actions workflow that builds, audits dependencies, validates scripts and runs disposable PostgreSQL end-to-end smoke tests.

## Current verification boundary

The most recent fully successful CI run before the current source-audit corrections was run **50621812902**, on commit `eeb58958cff872749e984e7caf0156e98c68ca08`. It passed the workflow on that commit. Subsequent audit fixes are being revalidated on their own commits; do not treat the earlier run as proof for later changes.

CI verifies only the scenarios exercised by the workflow. It does not prove production host configuration, browser behaviour at all screen sizes, approved-stationery print fidelity, QuestPDF licensing, backup restoration, load targets or production security.

## Data migration boundary

The PostgreSQL release is a clean-install conversion. It does not import existing SQL Server users, letters, issued references, counters, audit history, PDFs or branding. The destructive `reinstall.sh` removes LetterVault database and file volumes, old environment credentials and specifically named legacy SQL Server resources after the operator enters the exact confirmation phrase.

If any existing LetterVault data must be retained, do not run `reinstall.sh`. Arrange a separate tested export/import project first.

## Deployment scripts

| Script | Purpose | Data behaviour |
|---|---|---|
| `install.sh` | Fresh install or repeat deployment/configuration | Preserves existing PostgreSQL, PDF and branding volumes and existing `.env`; generates missing secrets only when safe |
| `update.sh` | Fast-forward `main`, rebuild and recreate only the app container | Preserves `.env` and all named volumes; no automatic rollback |
| `reinstall.sh` | Explicit clean PostgreSQL reset | Destructive; removes LetterVault project volumes and explicitly named legacy SQL Server resources after exact confirmation |

## PRD implementation disposition

| Requirement group | Current disposition | Remaining acceptance |
|---|---|---|
| FR-001, FR-002, FR-006, FR-008, FR-014–FR-016 | Implemented; automated workflow exercises draft, approval, rejection/resubmission, archive and numbering flows | Production/staging acceptance and operational recovery |
| FR-003 | Partially implemented | Full Word-paste/editor feature acceptance, browser compatibility and rich-content visual QA |
| FR-004, FR-005 | Implemented in code; CI generates/retrieves PDFs | Approved master artwork comparison, print-scale fidelity and licensing decision |
| FR-007, FR-009, FR-010 | Implemented in code | Search performance and dashboard/timestamp reconciliation against business data |
| FR-011, FR-012, FR-013 | Implemented; policy tests and CI smoke coverage exist | Full authenticated MVC negative-route matrix and business acceptance |
| NFR response time, 99% availability, 100 concurrent users / 100,000 documents | Not yet demonstrated | Repeatable load, resilience and availability tests |
| Production HTTPS, backup/restore, monitoring, audit retention | Not production-verified | Staging deployment and coordinated recovery rehearsal |

## Release gates still open

1. Configure HTTPS through Nginx or an equivalent trusted reverse proxy; restrict direct application-port access and verify firewall rules.
2. Complete a coordinated backup and restore test for PostgreSQL, PDFs and branding.
3. Confirm QuestPDF licence eligibility for the actual legal entity and intended use.
4. Compare the approved CDR-derived A4 artwork and generated PDFs at 100% print scale across showrooms and long/multi-page letters.
5. Run performance and resilience tests against the PRD capacity and response-time targets.
6. Complete security review of authenticated routes, audit completeness, container hardening, dependency/licence scanning, CI permissions and release provenance.
7. Rehearse update failure, database migration recovery and clean restore on a staging host.

No production host, database, Docker volume, firewall or reverse proxy change is implied by repository CI or this status document.
