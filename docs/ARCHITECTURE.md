# LetterVault architecture

## System overview

LetterVault is an ASP.NET Core 10 MVC application for controlled company correspondence: drafting, approval, reference allocation, PDF generation, archive and audit.

    Browser
      |
      | HTTP on trusted LAN or HTTPS through a trusted reverse proxy
      v
    LetterVault ASP.NET Core container
      |-- Npgsql / EF Core 10
      |-- PDF generation and sanitisation
      |-- Persistent PDF volume
      |-- Persistent branding volume
      |
      | private Docker Compose network
      v
    PostgreSQL 18 container
      |-- PostgreSQL superuser for initial container bootstrap only
      |-- lettervault_app non-superuser owns app database/schema and applies EF migrations

## Runtime components

| Concern | Implementation |
|---|---|
| Web application | ASP.NET Core 10 MVC |
| Data access | Entity Framework Core 10 with Npgsql provider |
| Relational database | PostgreSQL 18 |
| Authentication | Cookie authentication, BCrypt password hashing, database-backed active-user/permission revalidation |
| Authorization | Controller policies and combined department AND showroom scope |
| Reference allocation | Atomic PostgreSQL INSERT ... ON CONFLICT counter update inside approval transaction |
| Concurrency | PostgreSQL SELECT ... FOR UPDATE for correspondence and transaction-scoped advisory locks for first-run setup and Superadmin governance |
| PDF | QuestPDF; generated files stored outside public/static paths |
| Content sanitisation | HtmlSanitizer |
| Deployment | Docker Compose v2 |

## Data model

The initial PostgreSQL migration creates the current application schema:

- Users, Roles, Departments and Showrooms.
- UserDepartments and UserShowrooms assignment joins.
- Letters, LetterHeads and AuditLogs.
- Counters (legacy compatibility entity) and LetterReferenceCounters.
- SetupStates.

The model enforces unique usernames, role/department/showroom names, optional unique shortcodes, unique non-null issued references, self-reporting prevention and the rule that only Approved/Archived letters have a reference number. LetterDate is stored as timestamp without time zone because it is a business calendar date; UTC event timestamps use timestamp with time zone.

## PostgreSQL roles and network

The PostgreSQL service is not published on the host. The application reaches it through the Compose service DNS name. The database health check uses pg_isready.

On first initialisation, the official PostgreSQL image runs ops/postgres/10-create-app-role.sh. It creates lettervault_app as a non-superuser role and transfers ownership of the LetterVault database and public schema to that role. The app role requires DDL privileges because startup applies EF migrations. POSTGRES_ADMIN_PASSWORD is reserved for the postgres container bootstrap; LETTERVAULT_DB_PASSWORD is the app role credential. Both are generated independently by install.sh and stored in .env with mode 0600.

The init script runs only when PostgreSQL initialises an empty data directory. Changing the app password in .env after the database volume has already been initialised does not rotate the password stored inside PostgreSQL; use an explicit database credential-rotation procedure.

## Persistent storage

| Volume | Contents |
|---|---|
| `postgres_data` → `lettervault_postgres_data` | PostgreSQL database cluster |
| `lettervault_files` → `lettervault_lettervault_files` | Generated correspondence PDFs |
| `lettervault_branding` → `lettervault_lettervault_branding` | Uploaded company logo and branding assets |

All three volumes must be backed up and restored as a coordinated application set. PostgreSQL is not exposed on host port 5432. The app's published HTTP port is operator-configurable; the installer currently selects trusted-LAN HTTP. Firewall rules are external to Compose and must be restricted to trusted clients. HTTPS through Nginx is required before broader access.

## Schema lifecycle

Startup calls Database.MigrateAsync() and then DbSeeder.SeedAsync(). The initial migration is the clean-install baseline for PostgreSQL on main. The release does not import an existing SQL Server database and must not be applied as an in-place SQL Server-to-PostgreSQL conversion.

Every future model/schema change must be represented by a reviewed, committed EF Core migration. Never ship a model change without its migration. Back up the database and file volumes before applying migrations. A code rollback does not automatically reverse a database migration; prefer a tested forward fix or restore the coordinated pre-upgrade backup under an approved recovery plan.

## Clean reinstall boundary

reinstall.sh is intentionally destructive. It verifies the PostgreSQL Compose service and postgres_data volume, requires the exact confirmation phrase ERASE LETTERVAULT DATA, removes the LetterVault Compose project volumes and explicitly named legacy SQL Server resources, deletes the previous .env, and invokes install.sh. It permanently removes database records, PDFs and branding assets. It does not delete the Git checkout or intentionally remove unrelated Docker projects.

Do not use this script if existing SQL Server records or uploaded files must be retained. A separate, tested export/import project would be required.

## Security and operational boundaries

- Keep .env private with mode 0600; do not commit secrets.
- Never publish PostgreSQL port 5432.
- Trusted-LAN HTTP is not encrypted. Do not use it over guest/untrusted Wi-Fi or the internet.
- Before broader use, terminate TLS at Nginx, trust only the exact proxy IP, and restrict direct app-port access.
- The app container drops Linux capabilities and enables no-new-privileges. It is not yet claimed to have a read-only root filesystem or non-root runtime.
- CI tests disposable containers. It does not prove production host, firewall, reverse proxy, backup/restore, licensing or load readiness.

## Architecture decisions

| ID | Decision | Current state |
|---|---|---|
| ADR-001 | ASP.NET Core MVC application | Implemented |
| ADR-002 | PostgreSQL as relational store | Merged to main; current-commit CI evidence is recorded in implementation status |
| ADR-003 | Docker Compose deployment | Implemented; host acceptance pending |
| ADR-004 | Combined department AND showroom scope | Implemented and covered by app tests |
| ADR-005 | Approval-time reference allocation | Implemented; PostgreSQL concurrency exercised by CI smoke test |
| ADR-006 | Versioned EF Core migrations | Implemented; PostgreSQL migration lifecycle exercised by CI smoke test |
| ADR-007 | PostgreSQL private network and non-superuser app role | Implemented; Compose/init script and CI smoke test verify the design |
