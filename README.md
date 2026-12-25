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

The interactive installer asks for the Web GUI port (default: `3000`), creates private database settings and a one-time setup token, builds the application, starts the containers and waits for the web application to respond. For a manual Compose deployment, set `LETTERVAULT_SETUP_TOKEN` in `.env` to the output of `openssl rand -hex 24` and protect the file with `chmod 600 .env`. On a fresh install, the browser presents a first-run wizard to configure the company identity and create the initial Superadmin account. The one-time token printed by the installer is required to claim the initial Superadmin account; do not expose it or paste it into a URL.

**Initial trusted-LAN deployment:** the installer binds the web application to all host interfaces and enables the explicit `LETTERVAULT_ALLOW_INSECURE_HTTP=true` compatibility setting. Open `http://<SERVER-LAN-IP>:<PORT>` from a trusted device on the same isolated LAN and complete the first-run wizard. Replace the placeholders with the server LAN IP and the port selected during installation (default `3000`). HTTP does not encrypt credentials or session cookies: never expose this port to the internet, guest Wi-Fi or an untrusted network. Restrict the port with the host/network firewall to trusted LAN clients. PostgreSQL remains private on the Compose network and is not published to the host.

**Later HTTPS deployment:** terminate TLS at Nginx, configure the application to trust only the Nginx proxy address via `LETTERVAULT_TRUSTED_PROXY`, and ensure Nginx sends `X-Forwarded-Proto: https`. Forwarded headers are processed before authentication, so `CookieSecurePolicy.SameAsRequest` will issue Secure cookies for HTTPS requests. Restrict direct access to the application port once Nginx is in place. The secure-cookie default remains `Always` unless the explicit LAN HTTP opt-in is enabled. The Superadmin password is hashed before storage in PostgreSQL.

To change the port or rerun deployment later:

```bash
sudo bash install.sh
```

The installer preserves existing PostgreSQL secrets and persistent Docker volumes. It is not a reset command. Existing SQL Server installations must use the explicit clean-reinstall process; this process deletes the old database, PDFs and branding assets.

## PDF library licensing

Installation requires an explicit `LETTERVAULT_QUESTPDF_LICENSE` selection. Do not assume Community eligibility. QuestPDF Community is limited by its current licence terms to eligible individuals and businesses below USD 1,000,000 annual gross revenue, qualifying charities, academic institutions and open-source projects; other organisations must select a paid tier. The deploying legal entity must make this determination. See [QuestPDF licence terms](https://questpdf.com/license/community.html).

## Editor licensing

The current CKEditor 5 build is GPL-2.0-or-later. Production use in a proprietary/distributed product requires a GPL-compatible distribution model or an appropriate CKEditor commercial licence. The project does not assume that the public repository itself establishes GPL compliance. Current CKSource guidance says GPL distribution is self-hosted while CDN/cloud distribution requires a commercial licence key; verify the terms for the pinned 41.4.2 CDN build. Resolve this before production or external distribution; see [deployment release gates](docs/DEPLOYMENT.md).

## Runtime and developer tooling

The application and test projects target **.NET 10**. The Docker build and GitHub Actions workflow use the .NET 10 SDK and ASP.NET runtime images, so Docker-based installation does not require a host .NET SDK. Contributors running builds/tests directly need the .NET 10 SDK.

## Company branding

Sign in as an Administrator and open **Administration → Company branding & letterhead**. Upload the company logo as PNG, JPEG or WebP (maximum 2 MB). The uploaded company logo appears in the application navigation and is stored persistently in the `lettervault_branding` Docker volume. The official logo used in correspondence PDFs must be part of the approved A4 master artwork. Final stationery geometry, print fidelity and rich-text PDF rendering still require approval and validation against the company's official letterhead.

## Backups, restore and performance testing

- Coordinated backup: `sudo bash backup.sh` (PostgreSQL, correspondence PDFs and branding; briefly stops the app).
- Restore: `sudo bash restore.sh /var/backups/lettervault/<timestamp>` (checksum verification, pre-restore backup and explicit confirmation required).
- HTTPS reverse proxy example: `ops/nginx/lettervault.conf.example`.
- 100-user / 100,000-record test harness: see [deployment and operations](docs/DEPLOYMENT.md). Run only against disposable staging data.

## Showroom master data and letterheads

Users with organization-management permission maintain each showroom's official name, shortcode, location, postal address, state, GSTIN, phone and email under **Administration → Organization setup**. Department/showroom names already referenced by correspondence cannot be renamed or deactivated; create a new master record for future use so historical letter scope remains stable. The showroom selector displays the official showroom name and is limited to active showrooms assigned to the signed-in user; Superadmin can select all active showrooms, while other users are limited to their active assignments. The creation form orders the fields as **Date → Showroom → Department**. The selected showroom's official name, address, state/location, phone and email are available to the letterhead preview and generated PDF. GSTIN remains showroom master data and is not currently a semantic letterhead placeholder.

## Correspondence workflow

- Create and save letters as **Draft** records. Drafts have no reference number and do not consume a sequence.
- Submit a draft for approval. If the creator has an active Reporting Manager, only that manager can approve or reject it. If no Reporting Manager is assigned, the creator can approve their own draft.
- Rejection requires a reason; the creator can correct and resubmit. Rejected and pending letters remain unnumbered.
- A reference number is allocated transactionally only after successful approval. Approved correspondence is immutable through the normal edit workflow; archived approved records retain their reference.
- Generate references using the configurable default template `JSPL/{SHOWROOM}/{DEPARTMENT}/{YEAR}/{SEQ}`. Superadmin can configure the prefix, token template and sequence padding; supported tokens are `{PREFIX}`, `{SHOWROOM}`, `{DEPARTMENT}`, `{YEAR}` and `{SEQ}`, each used exactly once. Administrators can set a 2–12 character alphanumeric shortcode for every showroom and department in **Administration → Organization setup**. Blank codes are suggested automatically (e.g. `Palarivattom` → `PAL`, `Human Resources` → `HR`, `Accounts` → `ACC`); codes must be unique within the showroom or department list. Each showroom-code + department-code pair has its own sequence for each financial year (1 April–31 March), based on the letter date. The sequence resets at the start of each financial year for every pair. Changing a shortcode or format affects new references only; existing references are never rewritten.
- Search by reference, subject, department, creator and date range, with server-side pagination (25 records per page).
- Generate and download official PDF copies only after approval.
- Archive and restore approved correspondence; the correspondence list can be filtered by Active, Draft, Pending Approval, Rejected, Approved, Archived or All.
- Audit events record draft creation/updates, submission, approval/rejection decisions, rejection reasons, reference allocation, Reporting Manager assignment changes, PDF downloads and archive actions.
- Login POST attempts are limited to five per client IP per minute; first-run setup POST attempts are limited to three per client IP per minute.

## Roles, permissions and Superadmin

The first-run browser wizard creates the initial Superadmin account and company identity. Superadmin has global access and is the only role that can create or change role permission sets. Existing PostgreSQL installations retain their data when install.sh is rerun. The destructive SQL Server-to-PostgreSQL reset creates a new empty database and a new Superadmin through the first-run wizard. Only a Superadmin can promote or demote other Superadmins; the last active Superadmin cannot be disabled or demoted.

Superadmin can create custom roles with explicit module/action permissions: dashboard view; correspondence view, create, edit, PDF download, approve/reject and archive/restore; user administration; organization administration; company settings; and audit viewing. Permissions are stored against the role, issued as claims at sign-in, enforced by controller policies, and refreshed by invalidating stale sessions when a role's permissions change. Correspondence actions require the base correspondence-view permission. A role that can create letters must also have approval permission so its users can self-approve only when no Reporting Manager is assigned. Delegated user managers can assign the standard User/ReadOnly profiles or a custom role whose permissions are a subset of their own; they cannot grant themselves or others additional privileges.

## Letter visibility and access scopes

Letter access is enforced server-side. Superadmin can access all letters. Other users can access (a) letters they created, or (b) letters whose **department AND showroom** both match their active assignments. Department and showroom are an intersection for shared-scope access, not independent alternatives. A user with no valid scope assignments can access only their own letters.

The correspondence list, dashboard counts, search, details and PDF download use the same authorization scope. A letter's explicitly assigned approver receives access to that pending item and to the final record/PDF for the decision they personally made; this does not grant broader department/showroom access. Superadmin is the only global-scope bypass; all other accounts, including Administrator-profile users, remain subject to their assigned scope except for that narrow approval assignment. Out-of-scope detail and PDF requests return HTTP 404; in-scope actions the user is not permitted to perform are denied server-side. User and ReadOnly accounts, plus custom-role accounts with correspondence permissions, must have at least one active department and one active showroom assignment. Administrator-profile accounts may have no assignments; they can access their own correspondence and legacy letters with no showroom metadata until those records are reviewed. Existing letters are not automatically assigned a showroom during upgrade: they remain accessible only to their creator and Administrators until reviewed. The showroom field is required for new letters. Active account, role, Superadmin and password-version changes are revalidated against the database on each request, so disabled/demoted users and users whose passwords were reset cannot keep using stale authentication cookies. PDF files must remain outside public/static paths.

See [the access-control test plan](docs/ACCESS_CONTROL_TEST_PLAN.md) before staff rollout.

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

- ASP.NET Core 10 MVC web application
- Entity Framework Core 10 / PostgreSQL 18 (Npgsql provider)
- BCrypt password hashing and role-based access
- Bootstrap 5 and CKEditor 5
- QuestPDF and HtmlSanitizer
- Docker Compose

## Persistent data

- PostgreSQL data: Docker volume `lettervault_postgres_data` (Compose project `lettervault` + key `postgres_data`)
- Generated PDF archive: Docker volume `lettervault_lettervault_files` (Compose project `lettervault` + key `lettervault_files`)
- Uploaded company logo: Docker volume `lettervault_lettervault_branding` (Compose project `lettervault` + key `lettervault_branding`)

Back up all three volumes and test restoration together. The PostgreSQL container is not published to the host; the app connects using a dedicated non-superuser database role.

## Production readiness

The installer provides convenient deployment, not automatic production certification. Trusted-LAN HTTP is a temporary mode only; before access beyond a secured LAN, configure HTTPS through Nginx, set `LETTERVAULT_TRUSTED_PROXY` to the proxy IP in `.env`, ensure forwarded HTTPS is configured, and firewall the direct application port. The clean-install PostgreSQL baseline is versioned with EF Core migrations. Existing SQL Server data is not migrated by this reset. Validate the approved letterhead/PDF layout, complete security and audit hardening, and test PostgreSQL backups/restores. See the [PRD](docs/PRD.md), [requirements traceability matrix](docs/REQUIREMENTS_TRACEABILITY.md), [canonical implementation roadmap](docs/IMPLEMENTATION-ROADMAP.md), [deployment notes](docs/DEPLOYMENT.md) and [implementation status](docs/IMPLEMENTATION_STATUS.md).

## Clean PostgreSQL reinstall (destructive)

Run sudo bash reinstall.sh only when you intend to permanently delete all LetterVault database records, user accounts, archived PDFs and branding/logo assets. The script verifies the PostgreSQL Compose service and data volume, requires the exact confirmation phrase ERASE LETTERVAULT DATA, requires the canonical lettervault directory without Compose overrides, verifies dedicated volume ownership, removes only the known LetterVault project and legacy SQL Server resources, deletes the old .env, and starts install.sh. No backup is created; the operator must not confirm if any prior data must be retained. It does not delete source files or intentionally touch unrelated Docker projects.

This is a clean-install conversion, not an import of existing SQL Server data. Existing users, letters, references, audit records, PDFs and branding are not migrated. If any of that data must be retained, do not run reinstall.sh; arrange a separate tested export/import project.

## Licence

Proprietary — Jayalakshmi Silks Pvt Ltd. All rights reserved.

### Staff display names and PDF sign-off

Each user account has a required **Display name**, separate from the login username. It is used in generated PDFs: **Prepared by** identifies the letter creator, and **Printed by** identifies the signed-in user who downloads the PDF. Existing accounts are backfilled with their current username so upgrades remain non-disruptive. Showrooms use their official showroom name; there is no separate showroom display-name field. Approval decisions and approver identity are recorded in the workflow and audit history. The generated PDF currently does not print an **Approved by** line; **Prepared by** and **Printed by** remain distinct.
