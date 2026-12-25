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

The installer generates missing PostgreSQL credentials and a one-time setup token, preserves an existing .env and volumes, validates Compose, builds the application, starts PostgreSQL and waits for PostgreSQL health and the application login endpoint. The app applies checked-in EF Core migrations before seeding roles, departments and the default letterhead. Startup requires an explicit QuestPDF licence selection in `.env`.

The installer defaults to trusted-LAN HTTP and binds the app port to all host interfaces. HTTP does not encrypt credentials or session cookies. Restrict the port to trusted LAN clients with the host/network firewall; never expose it to the internet, guest Wi-Fi or an untrusted network. Before wider use, configure Nginx HTTPS, set LETTERVAULT_TRUSTED_PROXY to the exact proxy IP and restrict direct app-port access.

## QuestPDF licence selection

The application refuses to start until `LETTERVAULT_QUESTPDF_LICENSE` is explicitly set to `Community`, `Professional` or `Enterprise`. The installer prompts for this selection. The updater fails closed if it is absent or invalid.

Do not select Community by default. QuestPDF's current Community terms are limited to eligible individuals and businesses below USD 1,000,000 annual gross revenue, qualifying charities, academic institutions and open-source projects; public-sector entities and publicly traded companies are excluded. A business above the threshold needs a paid Professional or Enterprise licence. The deploying legal entity must confirm eligibility before selecting Community. The Community licence is source-available and is not OSI-approved; public-sector entities and publicly traded companies are excluded regardless of revenue. Check the licence text distributed with the exact QuestPDF NuGet version pinned in `LetterVault.csproj`, because the terms accompanying a release govern that release; do not rely only on a later web page. This is a legal/commercial decision, not something CI can certify. See the [QuestPDF licence configuration](https://questpdf.com/license/configuration.html) and [Community License terms](https://questpdf.com/license/community.html).

For CI only, the disposable workflow explicitly sets Community so it can exercise PDF generation. That CI setting is not a production licence determination.

## CKEditor licence review

The current browser editor loads CKEditor 5 Classic build 41.4.2 from CKSource's CDN. CKEditor 5's open-source distribution is GPL-2.0-or-later; use in a proprietary/distributed product requires GPL compliance or a commercial CKEditor licence. CKSource's current licensing guidance also distinguishes CDN-hosted commercial plans from self-hosted GPL use. The repository currently does not declare a project-wide GPL licence or record a commercial CKEditor entitlement. Do not treat the public GitHub repository alone as proof of GPL compliance. Current CKSource guidance says the GPL distribution is for self-hosted use; its CDN/cloud distribution requires a commercial licence key. Verify the terms that apply to the exact pinned 41.4.2 CDN build; if using GPL, move to a self-hosted GPL-compatible distribution, or obtain the appropriate commercial CDN entitlement.

Before production or external distribution, the product owner must either (a) approve and apply a GPL-compatible project/distribution model with the required source and notice obligations, or (b) obtain an appropriate CKEditor commercial licence and confirm that the chosen CDN/self-hosted deployment model is covered. Alternatively, replace CKEditor with an editor whose licence is compatible with the product's intended distribution. See [CKEditor licensing options](https://ckeditor.com/legal/ckeditor-licensing-options/) and [license and legal terms](https://ckeditor.com/docs/ckeditor5/latest/getting-started/licensing/license-and-legal.html).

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
    # Run only after approving the candidate and completing the preflight below:
    sudo bash update.sh --expect-commit <verified-40-character-SHA>

update.sh fast-forwards main, rebuilds and recreates only the application container, preserves .env and all named volumes, and does not restart PostgreSQL. The app runs pending EF migrations on startup. `update.sh` creates a coordinated pre-update backup; verify and copy it to encrypted off-host storage before production updates. The updater does not automatically roll back an application image or reverse a database migration.

docker compose down preserves named volumes. Never run docker compose down -v, docker volume prune, or a broad Docker prune unless the intended data loss has been explicitly approved.

## Container privilege model

The application container runs as the non-root .NET image user (UID 1654), drops all Linux capabilities and enables `no-new-privileges`. The installer and updater stop the application before preparing the two persistent application volumes for that UID. Do not manually change the volume ownership back to root. PostgreSQL runs in its own service and the application connects using the non-superuser database role.

## HTTPS reverse proxy

A reference Nginx server block is provided at `ops/nginx/lettervault.conf.example`. Replace the example hostname and certificate paths. For same-host Nginx, set `LETTERVAULT_BIND_ADDRESS=127.0.0.1` and `LETTERVAULT_TRUSTED_PROXY=127.0.0.1` in `.env`; keep Nginx forwarding `X-Forwarded-Proto: https`. If Nginx runs on another host/container, set the exact private proxy address instead. Never trust an entire subnet or arbitrary forwarded headers. Restrict the app port with the firewall and verify HTTPS from a separate client before staff access.

## Coordinated backup and restore

Run a coordinated backup before updates and on a scheduled basis:

    sudo bash backup.sh

The script briefly stops the application container to obtain a consistent PostgreSQL dump, matching correspondence/branding volume archives, and a protected copy of `.env`, then restarts it. Backups are written under `/var/backups/lettervault` by default (override with `LETTERVAULT_BACKUP_DIR`). The directory is mode 0700 and its files mode 0600. The `.env` copy contains deployment secrets. Copy backups to encrypted off-host storage and verify that the off-host copy is readable. Restore requires the current `.env` to match the protected backup; on a rebuilt host, securely restore that `.env` first.

Restore only on an explicitly approved target:

    sudo bash restore.sh /var/backups/lettervault/<timestamp>

The restore verifies SHA-256 checksums, creates a fresh pre-restore backup, requires the exact phrase `RESTORE LETTERVAULT BACKUP`, restores PostgreSQL plus both persistent file volumes, and checks application health. If a restore step fails, the application is left stopped rather than serving a partially restored state. Keep the pre-restore backup until business validation is complete.

### Existing deployment preflight (before pulling or updating)

Run from the deployed LetterVault checkout. If this script is already present, use:

    sudo bash scripts/check-deployment.sh

For an older checkout: fetch the independently CI-verified candidate without changing the checkout, inspect its preflight script, and run that exact version (replace the placeholder with the approved full SHA):

    git fetch origin refs/heads/main
    git show <verified-40-character-SHA>:scripts/check-deployment.sh
    git show <verified-40-character-SHA>:scripts/check-deployment.sh | sudo bash

The check reads only checkout state, the Compose project name, container/image identity, mounted volume ownership and PostgreSQL version. It does not read or display database rows, passwords, full environment or connection strings. Exit 0 identifies the supported PostgreSQL 18 storage layout; it is **not** deployment approval. The image revision label may be unknown on older images: reconcile it against the deployment/build record. A legacy SQL Server container, absent database, unexpected project/mount, dirty checkout or unavailable Docker inspection blocks the update. An app that is stopped must first be investigated; the check does not start it.

Do not pull current main into a legacy or ambiguous installation to obtain a new updater; do not run `reinstall.sh` if any existing data must be retained. For a verified PostgreSQL 18 deployment, first rehearse the exact installed-to-candidate update using populated data on a separate Docker host/daemon (the fixed container names prevent safe side-by-side use of the same daemon), validate restored PDFs and branding, and securely copy/check a coordinated backup off-host. Choose the correct QuestPDF licence and confirm HTTPS/edge configuration.

If the installed script predates pre-update backup/fast-forward protections, preserve its original checkout and data; qualify a recovery and update procedure for that specific baseline rather than blindly executing the old script or replacing it in place. The current updater runs the inventory check, fetches and checks the approved commit, takes the backup against the **old** Compose checkout, then fast-forwards to that specific commit before building/recreating the app. It requires a running application/database in the supported layout and will not proceed from a dirty checkout.

## Capacity/performance test

Use a disposable staging database, never production. The seed script inserts 100,000 synthetic approved records owned by the active Superadmin:

    docker compose exec -T postgres psql -U postgres -d lettervault < scripts/seed-load-test-data.sql

Install k6 and set `BASE_URL`, `LETTERVAULT_USERNAME`, `LETTERVAULT_PASSWORD`, `LETTERVAULT_SHOWROOM`, `LETTERVAULT_DEPARTMENT`, and `LETTERVAULT_LOAD_TEST_CONFIRM=DISPOSABLE_STAGING`, then run:

    bash scripts/run-load-test.sh

The ramp test drives up to 100 virtual users and measures dashboard, search, draft creation and approved PDF response times against the PRD thresholds. It produces real measurements; the presence of a script does not mean the target has passed. Remove only the synthetic rows after reviewing the count:

    docker compose exec -T postgres psql -U postgres -d lettervault < scripts/cleanup-load-test-data.sql

## Destructive clean reinstall

Use only when intentionally discarding all LetterVault records and files:

    sudo bash reinstall.sh

The script refuses to proceed unless Compose contains postgres and postgres_data and no sqlserver service. It requires the exact confirmation phrase ERASE LETTERVAULT DATA. Use the canonical `lettervault` checkout directory, without Compose overrides. It verifies dedicated volume names and ownership, removes only the known LetterVault project and legacy SQL Server resources, and deletes the old .env only after successful removal verification, then invokes install.sh. No backup is created; update and restore backup behavior is unchanged.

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
