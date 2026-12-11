# Deployment on jsplserver

Compose binds the app to 127.0.0.1:3000. Route the approved hostname through the existing reverse proxy and HTTPS certificate process. Do not modify Mailcow or MikroTik configuration for this deployment.

SQL Server has no host port mapping and is reachable only on the private Compose network.

## First deployment
1. Confirm Docker Engine and Compose are healthy.
2. Copy .env.example to .env and set strong, unique secrets.
3. Start SQL Server: docker compose up -d db
4. From a controlled .NET 10 SDK environment, create and apply EF migrations:
   dotnet ef migrations add InitialCreate --project src/LetterVault.Web
   dotnet ef database update --project src/LetterVault.Web
5. Build/start app: docker compose up -d --build app
6. Verify: curl -fsS http://127.0.0.1:3000/health
7. Sign in with bootstrap administrator credentials from environment variables.
8. Replace default letterhead details and configure departments/users.

Back up both SQL Server and the PDF archive. Use SQL Server-native backup tooling for the database; copying a live database volume alone is not a valid backup. Keep encrypted off-host copies and test restores.
