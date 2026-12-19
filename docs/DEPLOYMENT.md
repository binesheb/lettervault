# LetterVault deployment — jsplserver

## Quick installation

On Ubuntu, install Docker Engine and the Docker Compose plugin first. Then:

```bash
sudo apt-get update
sudo apt-get install -y git curl openssl
git clone https://github.com/binesheb/lettervault.git
cd lettervault
sudo bash install.sh
```

The interactive installer:
1. Prompts for the Web GUI host port (default 3000).
2. Checks that the port is valid and not already listening.
3. Creates a private `.env` file with a generated SQL Server password and a one-time first-run setup token on first install.
4. Preserves existing secrets and data on subsequent runs, while allowing the port to be changed.
5. Validates Compose configuration, builds the web image and starts the application and SQL Server.
6. Waits for the application endpoint and prints the URL. When a setup token is newly generated, it displays that one-time token; it does not generate or print an Administrator password.

The installer enables the explicitly selected trusted-LAN HTTP mode: the web port binds to all host interfaces and the application uses request-aware authentication cookies. Open `http://<SERVER-LAN-IP>:<PORT>` from a trusted device on the same isolated LAN, enter the one-time setup token and create the company profile and initial Superadmin account. HTTP does not encrypt credentials or session cookies; use only on a trusted LAN, never on guest Wi-Fi or an untrusted network, and never expose this port to the internet. The installer does not modify host firewall rules, so restrict the port to trusted LAN source addresses yourself. The installer does not create or print the Superadmin password. Keep `.env` private; it contains the SQL Server password and setup token.

## Company logo and letterhead

After installation, sign in using the initial Superadmin account created in the first-run wizard. Go to **Administration → Company branding & letterhead** and upload a PNG, JPEG or WebP company logo (maximum 2 MB). The uploaded logo is shown in the web application's navigation and in the header of generated correspondence PDFs. The same screen provides HTML header/footer settings. The uploaded logo is stored in a separate persistent Docker volume named `lettervault_branding`; it survives normal container rebuilds and restarts. Final PDF stationery geometry, typography, spacing and rich-text fidelity must still be reviewed against the approved company letterhead.

## Correspondence archive

Administrators can archive and restore letters from the letter details page. The correspondence list provides Active, Archived and All filters, plus server-side pagination at 25 records per page. Archive actions are recorded in the audit log; archived records remain in the database and their PDF files remain in the PDF volume.

## Login protection and reverse proxy

Login submissions are limited to five attempts per client IP per minute. When placing LetterVault behind a reverse proxy, set `LETTERVAULT_TRUSTED_PROXY` in the `.env` file to the proxy's IP address (one IP supported). Forwarded headers are accepted only from explicitly trusted proxies; do not configure an untrusted address. The proxy should forward `X-Forwarded-For` and `X-Forwarded-Proto`.

## Container security

The application container enables Docker `no-new-privileges`, drops all Linux capabilities and uses an init process. CI inspects the running container configuration to verify these settings. The container still runs as its image's configured user (currently root); non-root execution and read-only root filesystem are not yet enabled because the persistent PDF/branding volume ownership and ASP.NET Data Protection key paths must first be migrated and tested safely.

## Operations

```bash
docker compose ps
docker compose logs -f
docker compose restart
docker compose up -d --build
```

`docker compose down` stops containers but keeps named volumes. `docker compose down -v` deletes the database, PDF archive and uploaded logo; do not use it for routine maintenance.

## Ports and network exposure

SQL Server port 1433 is not published to the host. The SQL Server container remains private on the Compose network. The application listens inside the container on port 8080; the installer publishes the selected host port (default 3000) on `0.0.0.0` so trusted LAN clients can reach `http://<SERVER-LAN-IP>:<PORT>`.

The installer sets `LETTERVAULT_ALLOW_INSECURE_HTTP=true` as an explicit deployment opt-in. This changes the authentication cookie policy from the secure default `CookieSecurePolicy.Always` to `SameAsRequest`: cookies can work over the selected LAN HTTP connection, and they are marked Secure when the request scheme is HTTPS. This mode is a deliberate temporary compromise. Plain HTTP exposes login credentials and session cookies to anyone able to observe the network traffic. Restrict the app port using UFW/nftables and network firewall rules to trusted LAN source ranges; do not expose it through router/NAT, a public security group, guest Wi-Fi or the internet.

The installer and updater do not modify UFW, nftables, cloud security groups or router/NAT rules. Verify the effective firewall policy from another LAN device before entering real credentials. The SQL Server port remains unpublished.

### Later Nginx HTTPS deployment

When Nginx is introduced:
1. Terminate TLS at Nginx and expose only the HTTPS hostname/port to users.
2. Configure Nginx to proxy to the LetterVault app port and send `X-Forwarded-For` and `X-Forwarded-Proto: https`.
3. Set `LETTERVAULT_TRUSTED_PROXY` in the protected `.env` file to the exact proxy IP as observed by the app container. Do not trust arbitrary forwarded headers.
4. Keep forwarded-header middleware ahead of authentication. With `LETTERVAULT_ALLOW_INSECURE_HTTP=true`, `CookieSecurePolicy.SameAsRequest` will still mark cookies Secure when Nginx forwards the HTTPS scheme.
5. Restrict the app host port to the Nginx proxy source or move both services onto a dedicated private Docker network. Do not leave the direct LAN HTTP port broadly accessible after the HTTPS edge is active.

If Nginx runs in Docker, prefer a dedicated private Docker network and route to the app container on port 8080 without publishing the app port to all host interfaces. If the existing proxy architecture requires a host-published port, bind only to a private host interface and enforce firewall rules that allow only the proxy source address.

## SQL Server transport encryption

The application connection string now requires TLS encryption with `Encrypt=True`. It still sets `TrustServerCertificate=True` as a temporary compatibility measure for the SQL Server container's self-signed/default certificate. This encrypts the app-to-database traffic but skips server-certificate identity validation; it is only a partial mitigation and must not be described as fully authenticated TLS.

Before production release, provision a SQL Server certificate whose subject alternative name includes the Docker service DNS name `sqlserver`, mount the certificate and private key securely into the SQL Server container, configure SQL Server to use it, and install the issuing CA certificate in the LetterVault application container. Then set `TrustServerCertificate=False` (or omit it with the driver default) and verify both that the trusted certificate connects and that untrusted, expired and name-mismatched certificates are rejected. Do not place private keys or passwords in Git; provision them through protected deployment secrets and read-only mounts.

## Persistence and backups

- SQL data: named Docker volume `lettervault_sql`.
- Generated PDFs: named Docker volume `lettervault_files`, mounted outside the web root at `/app/App_Data/letters`.
- Company logo: named Docker volume `lettervault_branding`, mounted at `/app/App_Data/branding`.

Back up all three volumes consistently and perform restore tests.

## Licensing and production cautions

Compose now exposes `MSSQL_PID` as an environment setting and defaults to `Developer` to preserve the existing development/test behavior. Developer edition is not licensed for production. Before staff rollout, select the production edition and set `MSSQL_PID` in `.env`:

- **Express** is free and may be used for a small production workload. SQL Server 2022 Express is limited to a 10 GB relational database, the lesser of one socket or four cores, and a 1,410 MB database-engine buffer pool. It is a candidate only if the LetterVault database and measured workload fit these limits.
- **Standard** is the commercial production option when database size, memory/compute needs or required features exceed Express. Confirm the applicable licence with the organisation's Microsoft licensing provider.
- **Developer** is strictly for development, testing and demonstration; do not use it for staff production.

Before selecting an edition, run the read-only [SQL Server preflight script](../ops/sqlserver-preflight.sql) through an authorised SQL Server session. It reports the current edition/version, LetterVault data/log file sizes, recovery model, compatibility level and approximate table row counts; it does not modify data. The PDF archive and branding assets are stored in separate Docker volumes, not inside the SQL database. Measure the current database size and expected growth before choosing Express. Never expose SQL Server directly to the internet. See [Microsoft's SQL Server 2022 edition limits](https://learn.microsoft.com/sql/sql-server/editions-and-components-of-sql-server-2022) and [edition comparison](https://www.microsoft.com/en-in/sql-server/sql-server-2022-comparison).

The current application bootstraps with EF Core `EnsureCreated`; replace this with reviewed EF Core migrations and a controlled migration process. See the [EF Core migration adoption runbook](EF-CORE-MIGRATION-ADOPTION.md) for the fresh-database and existing-database baseline strategy. This is a plan, not an implemented migration. PDF generation now includes the uploaded logo and company header, but content is still rendered as sanitised text rather than a fully faithful rich-text layout. The approved stationery design, fonts, margins, tables, image placement and page breaks must be implemented and validated. CKEditor 5 and QuestPDF licensing must be reviewed for the intended deployment. Complete HTTPS edge and network verification, monitoring, comprehensive audit coverage and backup/restore testing before production. Authentication cookie attributes are CI-tested, but that does not enforce TLS on the public network path.

The installer and updater do not modify host firewall rules, reverse-proxy configuration, existing Mailcow services or MikroTik configuration. `update.sh` serializes concurrent runs with a lock under `.git`, fast-forwards the checked-out `main` branch, rebuilds and recreates only the `lettervault` application container (`docker compose up -d --no-deps lettervault`), and verifies its HTTP endpoint. It preserves `.env` and named volumes, does not restart SQL Server, and never runs `docker compose down -v`. The updater does not perform an automatic application-code rollback; take a tested backup and follow the recovery procedure before production use.

### QuestPDF licence eligibility — production gate

The application currently sets `QuestPDF.Settings.License = LicenseType.Community`. This is not automatically valid for every commercial deployment. Under QuestPDF Community License v3.0 (effective 6 July 2026), ordinary businesses qualify only when annual gross revenue is below USD 1,000,000, measured on a consolidated basis across entities under common control. Publicly traded companies and public-sector entities are excluded regardless of revenue. Eligible users may use the Community licence commercially; organisations outside the eligibility categories must obtain the applicable paid licence before production use.

Before enabling staff production use, the organisation's authorised finance/legal owner must record:
- The relevant legal licensee and consolidated annual gross revenue for the most recently completed fiscal year, converted using a reasonable annual average exchange rate if reported in INR.
- Whether the legal entity is publicly traded or falls into an excluded public-sector category.
- The chosen Community, Professional or Enterprise licence and evidence of eligibility/purchase.

Do not infer eligibility from the repository being public or from the software being used internally. LetterVault's source directly calls QuestPDF APIs, so the transitive-dependency exception does not apply. If the organisation is not eligible for Community, configure and validate the purchased licence before production. This repository currently hard-codes Community; the licence configuration must be changed and tested if a paid tier is required.

Authoritative references: [QuestPDF licence selection guide](https://www.questpdf.com/license/guide.html), [Community licence](https://www.questpdf.com/license/community.html), and [licence configuration](https://www.questpdf.com/license/configuration.html).

**Release status:** QuestPDF eligibility is NOT VERIFIED. This is a release blocker, not a statement that the company is or is not eligible.

### SQL Server edition — production gate

The Compose default remains `MSSQL_PID=Developer` for development/CI compatibility. The installer currently warns operators to select a production edition but does not enforce that selection. Do not treat a successful install or passing CI as evidence of production licensing. Before staff rollout, the operator must set `MSSQL_PID` explicitly in the protected `.env` file to an edition licensed for production and verify the running SQL Server edition with the read-only preflight. Express may be used in production under its limits; Standard/Enterprise require the applicable commercial licence. Never run Developer in production.

The installer/Compose default is a known deployment safety gap and remains open for remediation; no production edition has been selected by this repository change.
