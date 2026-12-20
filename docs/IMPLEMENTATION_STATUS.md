# Implementation status — LetterVault / JCMS

Last reviewed: 2026-12-20  
Authoritative scope: [PRD v1.2](PRD.md)  
Working branch: main  
Latest code commit under verification: [11ebc6b65bb2b60cb70465879722587bc1ec4b57](https://github.com/binesheb/lettervault/commit/11ebc6b65bb2b60cb70465879722587bc1ec4b57)

## Verification

Latest full workflow for this code baseline: [GitHub Actions #50631353730](https://github.com/binesheb/lettervault/actions/runs/50631353730). Confirm its conclusion before treating this document as final release evidence.

The preceding full workflow [#50631077254](https://github.com/binesheb/lettervault/actions/runs/50631077254) passed:
- Release build, 0 warnings and 0 errors.
- NuGet vulnerability audit.
- Inline JavaScript checks and 81 .NET tests.
- Installer, updater, backup, restore and PostgreSQL script syntax.
- PostgreSQL init-script permission repair.
- Docker Compose/PostgreSQL/application end-to-end smoke test.
- A4 PDF geometry, page count, searchable text and embedded-image checks.
- Authenticated PNG upload/retrieval and PDF image embedding.
- Non-root application identity, persistent-volume write access and ownership repair.
- Coordinated PostgreSQL, correspondence/image, branding and protected environment backup/restore; PDF, image and approved artwork survival checks.

The current workflow additionally validates the k6 script syntax and uses immutable Node 24-compatible GitHub Actions references.

CI does not certify production configuration, physical print alignment, licence eligibility, 100-user/100,000-record performance, uptime or live disaster recovery.

## Implemented

- ASP.NET Core 10 MVC, EF Core 10, Npgsql and PostgreSQL 18.
- PostgreSQL clean-install baseline migration and startup compatibility patch.
- Local authentication, permission-based roles, Superadmin governance, reporting-manager approvals and database-backed cookie revalidation.
- Password-reset session invalidation and module-classified audit events.
- Department AND showroom scope, including the narrow legacy-letter exception.
- Approval-time reference allocation scoped by showroom, department and financial year.
- Semantic A4 letterhead placeholders, editable body boundaries, immutable approval snapshots and shared browser/PDF geometry.
- Rich-text editing with private PNG/JPEG uploads (5 MB limit), safe image allowlisting and PDF embedding.
- Non-root application container (UID 1654), all Linux capabilities dropped and no-new-privileges enabled.
- Coordinated backup/restore for PostgreSQL, correspondence PDFs/images, branding and protected .env.
- Pre-update backup in updater; installer/updater prepare persistent-volume ownership before app startup.
- HTTPS Nginx example, 100-user k6 load-test harness and 100,000-record staging seed/cleanup scripts.
- NuGet vulnerability audit, pinned GitHub Actions, Bootstrap SRI and JavaScript/test validation.

## Operational scripts

| Script | Purpose | Data behaviour |
|---|---|---|
| install.sh | Fresh install/repeat deployment | Preserves existing data; prompts for QuestPDF licence selection |
| update.sh | Fast-forward main, pre-update backup, rebuild and recreate app | Preserves database and file volumes |
| backup.sh | Coordinated DB, PDFs/images, branding and .env backup | Briefly stops app; mode-restricted local backup |
| restore.sh | Guarded coordinated restore | Checksums, pre-restore backup, exact confirmation and health check |
| reinstall.sh | Explicit clean reset | Destructive; not an update mechanism |
| scripts/run-load-test.sh | k6 ramp to 100 virtual users | Disposable staging only |
| scripts/seed-load-test-data.sql | 100,000 synthetic approved records | Disposable performance database only |
| scripts/cleanup-load-test-data.sql | Remove synthetic records | Review row count first |

## First update from an older checkout

1. Pull current main code without deploying it.
2. Set LETTERVAULT_QUESTPDF_LICENSE in .env to the legally correct value.
3. Run the new update.sh. It creates a coordinated pre-update backup before rebuilding/recreating the application.

Do not run reinstall.sh for an ordinary update. The database and persistent volumes are preserved.

## Remaining release gates

1. QuestPDF licence: production startup requires explicit Community, Professional or Enterprise selection. Verify the terms shipped with the pinned NuGet version. Do not assume Community eligibility.
2. CKEditor licence: current CKEditor 5 build is GPL-2.0-or-later. Resolve GPL compatibility or obtain an appropriate commercial licence before proprietary production distribution.
3. Physical print acceptance: compare real output against approved A4 stationery at 100% scale across showrooms, including long and multi-page letters. CI checks PDF A4 geometry but cannot validate a physical printer.
4. Performance acceptance: run the 100-user/100,000-record harness against representative staging hardware and record p95 results.
5. Production HTTPS/network: install the Nginx example with actual hostname/certificates, bind app to loopback, set exact trusted proxy and verify firewall externally. No live host was configured.
6. Availability/monitoring: 99% availability requires production monitoring and an observation period.
7. Audit completeness: core workflow/user/security events are recorded; complete administrative audit coverage and failure-injection review remain open.
8. Operational recovery: CI proves backup/restore on disposable Compose volumes. Copy backups to encrypted off-host storage and rehearse recovery on the actual staging/production host.

## Data migration boundary

This is a PostgreSQL clean-install conversion. It does not import SQL Server users, letters, issued references, counters, audit history, PDFs or branding. Do not use reinstall.sh if existing data must be retained; arrange a separately tested migration.

No production server, database, Docker volume, firewall or reverse proxy has been changed by this repository work.
