# LetterVault
**Create. Number. Archive.**

Centralised correspondence management for Jayalakshmi Silks Pvt Ltd.

## Technology
- ASP.NET Core 10 / C# (LTS)
- Entity Framework Core 10
- Microsoft SQL Server 2022
- Bootstrap 5
- QuestPDF
- Docker Compose

The PRD specified .NET 8. .NET 8 reached end of support in November 2026, so this new system targets .NET 10 LTS.

## Development
Prerequisites: .NET 10 SDK and Docker.
1. Copy .env.example to .env and set strong unique passwords.
2. Start SQL Server: docker compose up -d db
3. Install EF tooling: dotnet tool install --global dotnet-ef --version 10.0.0
4. Create/apply schema:
   dotnet ef migrations add InitialCreate --project src/LetterVault.Web
   dotnet ef database update --project src/LetterVault.Web
5. Run: dotnet run --project src/LetterVault.Web

## Docker
Copy .env.example to .env, replace every placeholder, then run docker compose up -d --build. The app binds to 127.0.0.1:3000; put it behind the existing HTTPS reverse proxy. SQL Server is private to the Docker network.

## Initial scope
Identity authentication and roles; departments and letterheads; sequential yearly references; letter create/update/search; PDF generation; archive; dashboard; audit events.

## Production checklist
- Apply EF migrations before first use; do not use EnsureCreated.
- Confirm approved letterhead artwork, logo, dimensions and footer.
- Confirm QuestPDF licence eligibility.
- Add strict HTML sanitisation before untrusted rich text or uploads.
- Configure tested SQL and PDF archive backups with off-host copies.
- Configure forwarded headers and HTTPS at the reverse proxy.
- Never commit .env, credentials, certificates, PDFs or backups.

Product: LetterVault | Formal system: Jayalakshmi Correspondence Management System (JCMS)
