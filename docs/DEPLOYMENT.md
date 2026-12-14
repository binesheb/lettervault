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

Open the URL on a restricted internal network after HTTPS is configured. Enter the one-time setup token in the browser wizard, then create the company profile and initial Superadmin account there. The installer does not create or print the Superadmin password. Keep `.env` private; it contains the SQL Server password and setup token.

## Company logo and letterhead

After installation, sign in using the initial Administrator account. Go to **Administration → Company branding & letterhead** and upload a PNG, JPEG or WebP company logo (maximum 2 MB). The uploaded logo is shown in the web application's navigation and in the header of generated correspondence PDFs. The same screen provides HTML header/footer settings. The uploaded logo is stored in a separate persistent Docker volume named `lettervault_branding`; it survives normal container rebuilds and restarts. Final PDF stationery geometry, typography, spacing and rich-text fidelity must still be reviewed against the approved company letterhead.

## Correspondence archive

Administrators can archive and restore letters from the letter details page. The correspondence list provides Active, Archived and All filters, plus server-side pagination at 25 records per page. Archive actions are recorded in the audit log; archived records remain in the database and their PDF files remain in the PDF volume.

## Login protection and reverse proxy\n\nLogin submissions are limited to five attempts per client IP per minute. When placing LetterVault behind a reverse proxy, set `LETTERVAULT_TRUSTED_PROXY` in the `.env` file to the proxy's IP address (one IP supported). Forwarded headers are accepted only from explicitly trusted proxies; do not configure an untrusted address. The proxy should forward `X-Forwarded-For` and `X-Forwarded-Proto`.\n\n## Operations

```bash
docker compose ps
docker compose logs -f
docker compose restart
docker compose up -d --build
```

`docker compose down` stops containers but keeps named volumes. `docker compose down -v` deletes the database, PDF archive and uploaded logo; do not use it for routine maintenance.

## Ports and network exposure

Only the selected web GUI port is published. SQL Server port 1433 is not published to the host. Port 3000 is the default, but the installer allows another available TCP port. For production/staff access, put the web application behind a trusted HTTPS reverse proxy and restrict network access appropriately.

## Persistence and backups

- SQL data: named Docker volume `lettervault_sql`.
- Generated PDFs: named Docker volume `lettervault_files`, mounted outside the web root at `/app/App_Data/letters`.
- Company logo: named Docker volume `lettervault_branding`, mounted at `/app/App_Data/branding`.

Back up all three volumes consistently and perform restore tests.

## Licensing and production cautions

The current Compose stack uses SQL Server 2022 Developer, which is for development/testing and is not licensed for production use. Select and configure a SQL Server edition/licence appropriate for production before staff deployment. Never expose SQL Server directly to the internet.

The current application bootstraps with EF Core `EnsureCreated`; replace this with reviewed EF Core migrations and a controlled migration process. PDF generation now includes the uploaded logo and company header, but content is still rendered as sanitised text rather than a fully faithful rich-text layout. The approved stationery design, fonts, margins, tables, image placement and page breaks must be implemented and validated. CKEditor 5 and QuestPDF licensing must be reviewed for the intended deployment. Complete HTTPS/cookie hardening, rate limiting, monitoring, comprehensive audit coverage and backup/restore testing before production.

The installer does not modify host firewall rules, reverse-proxy configuration, existing Mailcow services or MikroTik configuration.