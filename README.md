# LetterVault

**Create. Number. Archive.**

Jayalakshmi Correspondence Management System (JCMS) — a centralised web application for creating, numbering, generating and archiving official company correspondence.

## Docker-first deployment

Requirements: Ubuntu/Linux host, Docker Engine with Docker Compose plugin, curl and OpenSSL.

```bash
git clone https://github.com/binesheb/lettervault.git
cd lettervault
sudo bash install.sh
```

The interactive installer asks for the Web GUI port (default: `3000`), creates private environment settings and secure initial credentials, builds the application, starts the containers and waits for the login page to respond.

Open `http://SERVER-IP:PORT` from your internal network. The installer prints the initial administrator password once; save it securely.

To change the port or rerun deployment later:

```bash
sudo bash install.sh
```

The installer preserves existing database/admin secrets and persistent Docker volumes.

## GitHub-to-server deployment

An optional gated GitHub Actions deployment workflow is available for jsplserver. Pull requests run validation only. After a change is merged/pushed to `main`, GitHub first runs the build and SQL Server/web-container smoke test; only then can it deploy the exact tested commit over SSH. Automatic deployment is disabled until the repository Actions variable `LETTERVAULT_AUTO_DEPLOY` is explicitly set to `true` and the SSH secrets are configured. The deployment replaces only the web container, preserves named data volumes, checks the login endpoint and attempts an application-code rollback if the new version fails. See [Automated deployment setup](docs/AUTO_DEPLOYMENT.md).

## Company branding

Sign in as an Administrator and open **Administration → Company branding & letterhead**. Upload the company logo as PNG, JPEG or WebP (maximum 2 MB). The logo appears in the application navigation and in generated correspondence PDF headers. It is stored persistently in the `lettervault_branding` Docker volume. The same page contains HTML header/footer settings. Final stationery geometry, print fidelity and rich-text PDF rendering still require approval and validation against the company's official letterhead.

## Correspondence workflow

- Create letters with date, department, subject and rich-text content.
- Assign yearly references using the administrator-configurable format (default: `JS/YYYY/000001`). In **Administration → Company branding & letterhead**, configure the prefix, token order/separators and sequence padding. Supported tokens: `{PREFIX}`, `{YEAR}` and `{SEQ}`; each must appear exactly once. Existing references are never rewritten, and the annual sequence remains independent for each year.
- Search by reference, subject, department, creator and date range, with server-side pagination (25 records per page).
- Download generated PDF copies.
- Administrators can archive and restore correspondence; the archive list can be filtered by Active, Archived or All.
- Audit events record creation, updates, PDF downloads and administrative archive actions.\n- Login POST attempts are rate-limited to five requests per client IP per minute.

## Operations

```bash
docker compose ps
docker compose logs -f
docker compose restart
docker compose pull
docker compose up -d --build
```

`docker compose down` preserves data. **Do not use `docker compose down -v` unless you intend to delete the SQL database, archived PDFs and uploaded company logo.**

## Stack

- ASP.NET Core 8 MVC web application
- Entity Framework Core / Microsoft SQL Server
- BCrypt password hashing and role-based access
- Bootstrap 5 and CKEditor 5
- QuestPDF and HtmlSanitizer
- Docker Compose

## Persistent data

- SQL Server data: Docker volume `lettervault_sql`
- Generated PDF archive: Docker volume `lettervault_files`
- Uploaded company logo: Docker volume `lettervault_branding`

Back up all three volumes and test restoration together. The SQL Server container is not published to the host.

## Production readiness

The installer provides convenient deployment, not automatic production certification. Before staff use, configure HTTPS/reverse proxy (set `LETTERVAULT_TRUSTED_PROXY` to the proxy IP in `.env` when applicable), review SQL Server edition/licensing, implement EF Core migrations, validate the approved letterhead/PDF layout, complete security and audit hardening, and test backups/restores. See [deployment notes](docs/DEPLOYMENT.md) and [implementation status](docs/IMPLEMENTATION_STATUS.md).

## Licence

Proprietary — Jayalakshmi Silks Pvt Ltd. All rights reserved.