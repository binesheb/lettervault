# Implementation status — LetterVault / JCMS

Last reviewed: 2026-12-24  
Authoritative scope: [PRD v1.2](PRD.md)  
Working branch: main  
Last verified deployment-inventory baseline: [2a53927b3a45a0e804e21d43c66d5d9487647fb2](https://github.com/binesheb/lettervault/commit/2a53927b3a45a0e804e21d43c66d5d9487647fb2). Subsequent changes require their own exact-commit CI result.

## Verification

The pre-preflight baseline's [Build #945](https://github.com/binesheb/lettervault/actions/runs/50738612896) completed successfully, including the application build, dependency audit, policy tests, installer checks and Compose/container smoke test. The deployment-inventory change passed [Build #50983782104](https://github.com/binesheb/lettervault/actions/runs/50983782104), including 18 deterministic shell assertions and the populated Compose smoke test. This does not qualify the installed production baseline.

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

The semantic-preview correction keeps initially empty placeholders available for live updates, formats the date, reapplies the PDF shrink rule, and synchronizes newly cloned continuation pages. The actual shared JavaScript is exercised by deterministic DOM fixtures (local pass); the exact-commit CI and physical print acceptance remain separate gates.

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

1. Establish the actual running image/commit, checkout state, database engine and volume mounts using the read-only deployment inventory in [Deployment](DEPLOYMENT.md); fetch the approved script without changing an older checkout.
2. If SQL Server or an ambiguous storage layout is identified, stop. Preserve the existing deployment and qualify a separate migration or recovery plan.
3. For a supported PostgreSQL 18 deployment, rehearse the exact upgrade from the installed release with populated data on an isolated Docker daemon. Verify a coordinated backup and copy it off-host. Confirm the correct QuestPDF licence, HTTPS/network and official print acceptance.
4. Only after release approval, run the verified update procedure for the installed baseline.

Do not run reinstall.sh for an ordinary update. Do not assume a green CI build proves production data preservation.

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

## Letterhead production sample follow-up (2026-12-24)

A generated single-page PDF had aligned 20 mm margins and attribution but no showroom address block. The active layout now repairs hidden showroom fields, requires the grouped contact block on every new page, and prevents accidental hiding in Studio. Historical issued snapshots remain unchanged. Unit, inline JavaScript and populated PDF smoke regression coverage is included; confirm the exact-commit CI run and print a newly approved letter before accepting. A top-right crop mark is part of the uploaded stationery artwork and requires a corrected master asset; code must not mutate the old pinned artwork.
