# Security Policy

## Supported versions

Security fixes are applied to the current maintained default branch. The application currently targets .NET 10 LTS. Deployments should use a supported, fully patched .NET 10 SDK/runtime image and supported SQL Server edition.

Older deployment images, unsupported runtimes and unmaintained forks may not receive security fixes.

## Reporting a vulnerability

Please do not publish exploitable vulnerability details in a public issue, discussion, pull request or commit.

Use GitHub's **Private vulnerability reporting** feature for this repository if it is enabled. If private reporting is unavailable, contact the repository maintainer privately through the GitHub account associated with this repository and request a secure reporting channel. Do not include customer correspondence, employee information, credentials, tokens, database dumps or other confidential company data in the report.

A useful report includes:
- A concise description and affected component/version/commit.
- Preconditions and impact.
- Minimal reproduction steps or a proof of concept that does not access or alter real company data.
- Relevant logs with secrets and personal data removed.
- Any suggested mitigation.

Please allow maintainers reasonable time to investigate and coordinate a fix before public disclosure. Do not perform destructive testing, denial-of-service testing, social engineering, credential attacks against real accounts, or access data belonging to other users.

## Deployment security baseline

Production operators must:
- Use HTTPS at the approved reverse-proxy edge; authentication cookies are configured as Secure, HttpOnly and SameSite=Lax.
- Configure only the actual reverse proxy as trusted for forwarded headers.
- Restrict the application host port to the approved reverse-proxy or administrative network path.
- Keep SQL Server private and use a production-licensed SQL Server edition.
- Protect `.env`, setup tokens, database credentials, backups and PDF/branding volumes.
- Apply supported OS, .NET and SQL Server security updates.
- Back up SQL, PDF and branding data together and test restoration.
- Never use destructive reset or volume deletion commands against production without an approved change, verified backup and rollback plan.

See [the architecture](docs/ARCHITECTURE.md), [implementation roadmap](docs/IMPLEMENTATION-ROADMAP.md) and [deployment guide](docs/DEPLOYMENT.md). The existence of this policy is not a certification or claim that production has passed security review.
