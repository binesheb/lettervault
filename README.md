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

## Company branding

Sign in as an Administrator and open **Administration → Company branding & letterhead**. Upload a PNG, JPEG or WebP company logo (maximum 2 MB). The logo appears in the web application's navigation and in generated correspondence PDF headers. It is stored persistently in the `lettervault_branding` Docker volume. The same page contains HTML header/footer settings. Final stationery geometry, print fidelity and rich-text PDF rendering still require approval and validation against the company's official letterhead.

## Correspondence workflow

- Create letters with date, department, showroom, subject and rich-text content.
- Assign yearly references using the administrator-configurable format (default: `JS/YYYY/000001`). In **Administration → Company branding & letterhead**, configure the prefix, token order/separators and sequence padding. Supported tokens: `{PREFIX}`, `{YEAR}` and `{SEQ}`; each must appear exactly once. Existing references are never rewritten, and the annual sequence remains independent for each year.
- Search by reference, subject, department, showroom, creator and date range, with server-side pagination (25 records per page).
- Download generated PDF copies.
- Administrators can archive and restore correspondence; the archive list can be filtered by Active, Archived or All.
- Audit events record creation, updates, PDF downloads and administrative archive actions.
- Login POST attempts are rate-limited to five requests per client IP per minute.

## Letter visibility and access scopes

Letter access is enforced server-side. Administrators can access all letters. Other users can access (a) letters they created, or (b) letters whose **department AND showroom** both match their active assignments. Department and showroom are an intersection for shared-scope access, not independent alternatives. A user with no valid scope assignments can access only their own letters.

The correspondence list, dashboard counts, search, details and PDF download use the same authorization scope. Unauthorized or unknown letter IDs return HTTP 404. User and ReadOnly accounts must have at least one active department and one active showroom assignment. Existing letters are not automatically assigned a showroom during upgrade: they remain accessible only to their creator and Administrators until reviewed. The showroom field is required for new letters. Active account and role changes are revalidated against the database on each request so a disabled or demoted user cannot retain old cookie permissions. PDF files must remain outside public/static paths.

See [the access-control test plan](docs/ACCESS_CONTROL_TEST_PLAN.md) before staff rollout.

## Product requirements and engineering status

- [Product Requirements Document](docs/PRD.md) — authoritative product scope, requirements, policies and release acceptance gates.
- [Requirements traceability](docs/REQUIREMENTS_TRACEABILITY.md) — requirement-to-code/test evidence and gaps.
- [Implementation status](docs/IMPLEMENTATION_STATUS.md) — current engineering and production-readiness snapshot.
- [PRD change log](docs/PRD_CHANGELOG.md) — approved product requirement changes.

Keep these documents aligned when changing product behaviour. A requirement is not complete merely because code exists; see the PRD acceptance gates.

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
