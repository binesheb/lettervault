# Production Deployment Inventory — 2026-12-13

## Status at time of inspection

This document records the production state observed during the LetterVault decommissioning preparation on 2026-12-13. It is an inventory snapshot, **not confirmation that the application has been removed**.

- Host: `jsplserver`
- Application directory: `/mnt/storage/appdata/lettervault`
- Repository checkout is present in that directory (`.git` exists).
- Compose file: `/mnt/storage/appdata/lettervault/docker-compose.yml`
- Environment file: `.env` exists and is mode `0600`. **Never copy its contents into GitHub, logs, chat, or documentation.**
- Application container: `lettervault`
- Application image: `lettervault-lettervault`
- Application port mapping observed: host TCP `3003` to container TCP `8080`
- SQL Server container: `lettervault-sql`
- SQL Server image: `mcr.microsoft.com/mssql/server:2022-latest`
- SQL Server container was running at the time of inspection; port 1433 was not published to the host.
- The repository's Compose definition declares three named persistent volumes: `lettervault_sql`, `lettervault_files`, and `lettervault_branding`. The actual Docker volume names/mounts must be confirmed with `docker inspect` before deletion.
- The application directory contained source code, tests, documentation, installer, Compose file, and environment files. The directory itself was approximately 108 KB excluding the sizes of nested directories as separately reported by `du`.

## Other production containers observed — protect

The same `docker ps -a` output showed unrelated services running on the host, including:

- AdGuard Home (`adguardhome`)
- Open WebUI (`open-webui`)
- Ollama (`ollama`)
- Paperless AI (`paperless-ai`)
- Nextcloud (`nextcloud`) and its MariaDB container (`nextcloud-db`)
- Mailcow services (container names prefixed `mailcowdockerized-`)

These services are outside the LetterVault removal scope. Do not run global Docker prune commands or remove shared networks/volumes without proving they are LetterVault-exclusive.

## Decommissioning scope approved by operator

The operator selected **complete removal** of LetterVault, including:

- LetterVault application and deployment files
- LetterVault application and SQL Server containers
- LetterVault-specific image(s)
- LetterVault database and persistent data
- Generated PDFs/documents and branding uploads
- LetterVault-only volumes, networks, proxy entries, services, and scheduled jobs

Explicitly preserve Mailcow, unrelated applications and databases, SnapRAID, mergerfs, storage configuration, MikroTik configuration, and all unrelated host configuration.

## Safe removal procedure — do not skip discovery

Before destructive commands:

1. Run `docker compose config` from the application directory to resolve the effective Compose project and service definitions. Do not print or commit secret environment values.
2. Inspect both containers:
   - `docker inspect lettervault`
   - `docker inspect lettervault-sql`
3. Record exact image IDs, Compose project/service labels, mounts, volume names, and network attachments.
4. Check whether any other container uses the candidate volumes or networks.
5. Check host references to LetterVault in reverse-proxy configuration, systemd units, cron, and other deployment automation.
6. Stop and remove only the verified LetterVault Compose project/resources. Remove volumes only after matching each exact volume to LetterVault and confirming it is not shared.
7. Remove the application checkout at `/mnt/storage/appdata/lettervault` only after the project/resources have been identified and the operator's complete-removal scope is in force.
8. Verify that the LetterVault containers, project, dedicated volumes, host port mapping, proxy/service references, and application directory are gone. Re-check that protected services remain running.

**Do not use** `docker system prune`, `docker volume prune`, broad wildcard deletion, or a guessed `docker compose down -v` from an unverified directory. Never delete the entire `/mnt/storage/appdata` parent.

## Completion record

Removal has **not yet been verified** in this inventory snapshot. Update this section only after the removal commands have been executed and post-removal checks have succeeded. Record the exact resources removed and verification results; do not record secrets.
