# Implementation status — PostgreSQL clean-install conversion

Last updated: 2026-12-19  
Active branch: feat/postgresql-clean-reinstall  
Pull request: #24 — Convert LetterVault clean installs to PostgreSQL 18

## Current state

The PostgreSQL conversion is implemented on the feature branch, not yet merged into main. It replaces SQL Server with PostgreSQL 18/Npgsql, adds a fresh-install EF Core migration and model snapshot, uses PostgreSQL-native locking/reference allocation, and updates Compose, install/update/reset scripts, CI and documentation.

**Do not run reinstall.sh until the latest PR #24 CI run is green and the final release commit is merged to main.** No production host, database, Docker volume, firewall or reverse proxy has been changed by this work.

## Implementation checklist

| Area | Current state | Evidence / remaining work |
|---|---|---|
| EF provider | Implemented | Npgsql.EntityFrameworkCore.PostgreSQL 10.0.0 replaces SQL Server provider |
| PostgreSQL Compose | Implemented | PostgreSQL 18, health check, private DB network, no published port |
| DB role | Implemented | First-init script creates lettervault_app as non-superuser and transfers database/schema ownership |
| Schema lifecycle | Implemented; CI pending | Initial migration and model snapshot added; startup uses Database.MigrateAsync() |
| Date/time mapping | Implemented | LetterDate uses timestamp without time zone; UTC event timestamps use timestamp with time zone |
| Setup concurrency | Implemented | Transaction-scoped PostgreSQL advisory lock |
| Superadmin governance | Implemented | Transaction-scoped PostgreSQL advisory lock |
| Letter workflow locking | Implemented | PostgreSQL SELECT ... FOR UPDATE with read-committed transactions |
| Reference numbering | Implemented | Atomic INSERT ... ON CONFLICT counter allocation in the approval transaction |
| Installer | Implemented | Generates separate PostgreSQL admin/app secrets, preserves .env, waits for DB/app readiness |
| Updater | Implemented | Updates only the app service; preserves PostgreSQL/PDF/branding volumes |
| Reinstall | Implemented; destructive guard needs CI confirmation | Requires PostgreSQL service/volume, exact confirmation, handles old SQL Server resources and legacy .env |
| Documentation | Updated | README, PRD, deployment, architecture, security, migration policy and traceability |
| CI | In progress | Restore, vulnerability audit, Release build, policy tests and shell syntax passed on earlier PR checkpoints; PostgreSQL Compose end-to-end run is still being verified |

## Data migration boundary

This branch is a clean-install conversion only. It does not migrate/import existing SQL Server users, letters, issued references, counters, audit history, PDFs or branding. Running reinstall.sh permanently removes the old SQL Server database volume, PDF volume, branding volume, old .env and old SQL Server container after explicit confirmation.

If any existing LetterVault data must be retained, do not run reinstall.sh. A separate, tested export/import project is required.

## Release gates before reinstall

1. Latest PR #24 GitHub Actions run passes restore, vulnerability audit, Release build, policy tests, shell syntax and PostgreSQL Compose smoke tests.
2. CI verifies migration history, all 12 application tables and non-superuser app role.
3. CI completes first-run setup, login, scoped correspondence, approval/rejection/resubmission, PDF generation and concurrent reference allocation against PostgreSQL.
4. The destructive reset guard is reviewed against the exact legacy Docker container and volume names on jsplserver.
5. PR #24 is reviewed and merged to main.
6. The server pulls main and the operator confirms that all old database/PDF/branding data may be permanently discarded before running reinstall.sh.

## Production acceptance still separate

A green CI run does not certify jsplserver. Before staff rollout, verify HTTPS/Nginx, trusted proxy, firewall, database/PDF/branding backup and restore, QuestPDF/editor licensing, approved stationery fidelity, audit retention, monitoring, recovery and expected concurrent load.
