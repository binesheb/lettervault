# EF Core and PostgreSQL migration policy

**Current scope:** clean PostgreSQL installation only. The initial PostgreSQL migration creates the complete current LetterVault schema. It is not a SQL Server-to-PostgreSQL data migration and must not be run against an existing SQL Server database.

## Fresh database path

1. Use the PostgreSQL Compose service and a genuinely empty postgres_data volume.
2. PostgreSQL initialisation creates the lettervault_app non-superuser role and assigns it ownership of the LetterVault database and public schema.
3. The application waits for PostgreSQL health, then calls Database.MigrateAsync().
4. The initial migration creates the application tables, indexes, foreign keys and workflow constraints.
5. DbSeeder adds built-in roles, departments, suggested shortcodes and the default letterhead.
6. The browser setup wizard creates the first Superadmin account.

CI must exercise this path on a disposable PostgreSQL container and verify the migration history, all expected tables, the app role's non-superuser status and the full end-to-end correspondence workflow.

## Future schema changes

- Add a reviewed, versioned EF Core migration for every model/schema change.
- Commit migration source and model snapshot together.
- Inspect generated SQL for identifiers, types, nullability, indexes, foreign keys, delete behaviour and data preservation.
- Run migrations against a clean disposable database and a representative staging backup before release.
- Keep application data and file volumes backed up together.
- Do not use EnsureCreatedAsync for an application database managed by migrations.
- Do not remove or rewrite migration history to bypass schema drift.
- Prefer additive/expand-and-contract migrations for non-destructive upgrades.
- A code rollback does not reverse an applied migration. Prepare a forward fix or a tested coordinated restore.

## Existing SQL Server deployment

No automatic data migration is included. The clean reinstall script permanently removes the old SQL Server volume, PDF volume, branding volume and old .env configuration after explicit confirmation. It does not export or import users, letters, issued references, counters, audit records, PDFs or branding.

If any existing records must be retained, do not run reinstall.sh. A separate project must inventory the source database, map SQL Server data types and identity values to PostgreSQL, export and import records in dependency order, preserve references and audit history, copy PDF/branding volumes, validate row counts and checksums, and rehearse rollback before production cutover.
