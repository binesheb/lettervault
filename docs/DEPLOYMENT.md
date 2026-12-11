# LetterVault deployment — jsplserver

## Important
This initial Compose stack uses SQL Server 2022 Developer. Developer edition is for development/testing, not production. Confirm the appropriate SQL Server edition/licence before production. Never expose SQL Server port 1433 publicly.

## Configure
Clone the repo. Create a private .env file beside docker-compose.yml with SA_PASSWORD, LETTERVAULT_ADMIN_USERNAME, LETTERVAULT_ADMIN_PASSWORD, LETTERVAULT_COMPANY_NAME and LETTERVAULT_PORT=3000. Use long unique passwords and chmod 600 .env. Never commit .env. Start with docker compose up -d --build and inspect docker compose ps and docker compose logs -f lettervault. Port 3000 is for initial LAN testing only; put the app behind HTTPS before staff use.

## Persistence
- SQL data is stored in Docker volume lettervault_sql.
- Generated PDF files are stored outside the web root in Docker volume lettervault_files, mounted at /app/App_Data/letters.
- Back up both volumes together and test restoration.

## Before production
The app currently bootstraps with EF Core EnsureCreated; replace this with reviewed migrations. Number format is JS/YYYY/000001. PDF layout is currently a text-oriented placeholder; approved letterhead artwork, logo, contacts and print measurements must be supplied and validated. CKEditor 5 CDN usage requires GPL or commercial licence review; pin or self-host assets. Check QuestPDF Community licence eligibility. Implement HTTPS-only secure cookies, rate limiting, monitoring and backup/restore tests. The starter implementation includes local user management, role checks, letterhead settings and an audit viewer, but audit coverage is not yet exhaustive.