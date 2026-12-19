# Security policy

LetterVault handles internal company correspondence and user credentials. Report suspected vulnerabilities privately to the repository maintainers; do not publish exploitable details in public issues.

## Supported baseline

- .NET 10 LTS application/runtime.
- PostgreSQL 18, updated with supported security releases.
- Npgsql EF Core provider and versioned EF Core migrations.
- PostgreSQL is not published to the host. The app uses a dedicated non-superuser role; the PostgreSQL bootstrap superuser is separate.
- Passwords are BCrypt-hashed. Authentication cookies are HttpOnly, SameSite=Lax and Secure by default. Trusted-LAN HTTP is an explicit installer opt-in and is not suitable for untrusted networks.
- Application containers drop Linux capabilities and enable no-new-privileges.

## Operator requirements

- Keep .env mode 0600 and out of source control. Rotate credentials if exposed.
- Never expose the trusted-LAN HTTP port to the internet, guest Wi-Fi or untrusted networks.
- Configure Nginx HTTPS and exact trusted-proxy IP before broader access. Restrict direct app-port access.
- Never publish PostgreSQL port 5432.
- Back up PostgreSQL, PDF archive and branding volumes together; test restoration.
- Apply supported OS, Docker, .NET and PostgreSQL security updates.
- Use reviewed EF Core migrations for schema changes. Back up before applying updates; a code rollback does not reverse a database migration.
- The clean reinstall script is destructive and must be run only after confirming that all LetterVault database, PDF and branding data may be permanently deleted.

## Scope and limitations

Passing CI does not certify the production host, firewall, reverse proxy, TLS configuration, backup/restore, licensing or operational monitoring. Trusted-LAN HTTP is not encrypted transport.
