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
3. Creates a private `.env` file with generated database/admin credentials on first install.
4. Preserves existing secrets and data on subsequent runs, while allowing the port to be changed.
5. Validates Compose configuration, builds the web image and starts the application and SQL Server.
6. Waits for the login endpoint and prints the URL and initial admin credentials.

Open `http://SERVER-IP:PORT` on the internal network. Save the initial admin password displayed at first install. Keep `.env` private; it contains secrets.

## Company logo and letterhead

After installation, sign in using the initial Administrator account. Go to **Administration → Company branding & letterhead** and upload a PNG, JPEG or WebP company logo (maximum 2 MB). The uploaded logo is shown in the web application's navigation. The same screen provides HTML header/footer settings. The uploaded logo is stored in a separate persistent Docker volume named `lettervault_branding`; it survives normal container rebuilds and restarts. Final placement of the logo in generated correspondence PDFs remains part of the PDF layout validation work.

## Operations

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

The current application bootstraps with EF Core `EnsureCreated`; replace this with reviewed EF Core migrations and a controlled migration process. PDF rendering is currently a text-oriented placeholder; approved company logo/artwork, exact header/footer geometry, fonts, margins and page numbering must be implemented and validated. CKEditor 5 and QuestPDF licensing must be reviewed for the intended deployment. Complete HTTPS/cookie hardening, rate limiting, monitoring, comprehensive audit coverage and backup/restore testing before production.

The installer does not modify host firewall rules, reverse-proxy configuration, existing Mailcow services or MikroTik configuration.