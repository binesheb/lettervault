# LetterVault deployment and operations

## Supported clean-install stack

- .NET 10 / ASP.NET Core 10
- PostgreSQL 18 using the Npgsql Entity Framework Core provider
- Docker Compose v2
- PostgreSQL is private to the Compose network; no host port is published.
- Application reporting uses `LETTERVAULT_TIME_ZONE` (default `Asia/Kolkata`) and converts local day/month/year boundaries to UTC before querying PostgreSQL `timestamptz` columns.
- The application connects as lettervault_app, a non-superuser role that owns the LetterVault database/schema and can apply EF migrations.
- PostgreSQL superuser and app-role passwords are separate generated secrets in .env (mode 0600).

## Fresh install

    git clone https://github.com/binesheb/lettervault.git
    cd lettervault
    sudo bash install.sh

The installer generates missing PostgreSQL credentials and a one-time setup token, preserves an existing .env and volumes, validates Compose, builds the application, starts PostgreSQL and waits for PostgreSQL health and the application login endpoint. The app applies checked-in EF Core migrations before seeding roles, departments and the default letterhead.

The installer defaults to trusted-LAN HTTP and binds the app port to all host interfaces. HTTP does not encrypt credentials or session cookies. Restrict the port to trusted LAN clients with the host/network firewall; never expose it to the internet, guest Wi-Fi or an untrusted network. Before wider use, configure Nginx HTTPS, set LETTERVAULT_TRUSTED_PROXY to the exact proxy IP and restrict direct app-port access.

## PostgreSQL configuration

Compose defines the following volume keys. With the documented project directory name `lettervault`, Docker creates the actual volume names shown in parentheses:

- `postgres`: PostgreSQL 18 private service, health-checked with pg_isready.
- `postgres_data` (`lettervault_postgres_data`): persistent PostgreSQL data at the PostgreSQL 18 volume root.
- `lettervault_files` (`lettervault_lettervault_files`): generated correspondence PDFs.
- `lettervault_branding` (`lettervault_lettervault_branding`): uploaded company logo and branding assets.

The PostgreSQL entrypoint initialisation script creates lettervault_app as a non-superuser role and transfers ownership of the application database and public schema to it. The application role needs schema DDL rights to apply EF migrations. PostgreSQL superuser credentials are used only by the database container initialisation process and CI administration checks.

Do not publish port 5432. Do not put database passwords in Git, shell history, tickets or URLs. Keep .env private and back up all three named volumes together.

## Normal operations

    docker compose ps
    docker compose logs -f lettervault
    docker compose logs -f postgres
    docker compose restart lettervault
    sudo bash update.sh

update.sh fast-forwards main, rebuilds and recreates only the application container, preserves .env and all named volumes, and does not restart PostgreSQL. The app runs pending EF migrations on startup. Take and verify a database/files/branding backup before production updates. The updater does not automatically roll back an application image or reverse a database migration.

docker compose down preserves named volumes. Never run docker compose down -v, docker volume prune, or a broad Docker prune unless the intended data loss has been explicitly approved.

## Destructive clean reinstall

Use only when intentionally discarding all LetterVault records and files:

    sudo bash reinstall.sh

The script refuses to proceed unless Compose contains postgres and postgres_data and no sqlserver service. It requires the exact confirmation phrase ERASE LETTERVAULT DATA. It removes the LetterVault Compose project and its named volumes, the exact legacy SQL Server container/volumes from the previous deployment, and the old .env, then invokes install.sh.

This permanently deletes all database records and user accounts, all archived PDFs/correspondence files, all company logo/branding assets, and the old database credentials/setup token. It does not delete the Git checkout or intentionally remove unrelated Docker resources. Export anything that must be retained before confirming. The fresh setup wizard creates a new Superadmin.

## SQL Server to PostgreSQL boundary

This release is a clean-install conversion, not an in-place database migration. The SQL Server database volume is removed by the explicit reinstall workflow. There is no import of existing SQL Server users, letters, references, audit records, PDFs or branding. If those records must be retained, stop and request a separate tested data-export/import project; do not run reinstall.sh.

## Migration lifecycle and release gates

The initial PostgreSQL migration creates the complete current application schema. Startup uses Database.MigrateAsync(), not EnsureCreatedAsync() or SQL Server-specific startup DDL. Every future schema change must be a reviewed EF Core migration committed with the application. Never deploy model changes without their migration.

Before staff rollout:
1. Confirm the release CI workflow is green, including PostgreSQL Compose smoke tests and concurrent approval/reference allocation.
2. Test database backup and restore, and restore PDF and branding volumes as a coordinated set.
3. Configure HTTPS and verify proxy trust and firewall rules from a separate client.
4. Review QuestPDF and editor licensing for the intended legal entity.
5. Validate official letterhead/PDF geometry and content with business owners.
6. Test recovery, monitoring, audit retention and expected concurrent load.

A green GitHub Actions run validates disposable CI containers, not the production host, firewall, reverse proxy, backup or restore process.
