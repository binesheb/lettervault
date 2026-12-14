# EF Core migration adoption plan

**Status:** Planning only. No EF Core migrations have been generated or applied. Do not deploy a schema change based on this document alone.

## Why this is required

The current application bootstraps with Database.EnsureCreatedAsync() and a sequence of hand-written SQL statements in Program.cs. EnsureCreated does not maintain the EF migrations history and is not a safe long-term schema-versioning strategy. The application currently has no checked-in Migrations/ directory or established baseline/adoption process.

The goal is to support both:
1. A genuinely empty database created from the current EF model.
2. Existing LetterVault databases with historical additive SQL changes and production correspondence data.

## Non-negotiable safety rules

- Never run migration experiments against the only production database.
- Take a verified SQL backup and a coordinated backup of PDF and branding volumes before any schema change.
- Restore the backup to an isolated staging SQL Server and test there first.
- Do not run a generated initial CreateTable migration against an existing database.
- Do not insert a row into __EFMigrationsHistory until schema parity with the baseline migration has been reviewed and recorded.
- Prefer forward-fix migrations for production. A code rollback does not automatically reverse a database migration.
- Do not drop, recreate, or reset any database or Docker volume as a migration shortcut.

## Phase 0 — inventory and freeze

1. Record the exact deployed application commit, image digest, .NET runtime and SQL Server edition/version.
2. Run the read-only SQL preflight and retain its output.
3. Obtain a full SQL backup and verify that SQL Server can restore it to an isolated database.
4. Back up the lettervault_files and lettervault_branding volumes and verify that the archives can be read.
5. Record row counts, key constraints, indexes, foreign keys, identity properties, defaults, nullability, column lengths and collations for every application table.
6. Compare the live schema with Data/AppDbContext.cs, entity classes and every bootstrap SQL block in Program.cs.
7. Record any schema drift and data anomalies before writing migrations.

## Phase 1 — migration infrastructure

On a dedicated branch:
1. Add the EF Core Design package matching the application EF Core version.
2. Add the dotnet-ef local tool manifest pinned to the same EF Core major/minor/patch line.
3. Add a deterministic design-time AppDbContext factory that reads the same connection configuration as the app without embedding secrets.
4. Generate the initial migration and model snapshot from the current model.
5. Review the migration manually. Confirm every entity, key, index, foreign key, default, SQL type, length, nullability and delete behavior.
6. Consolidate all required schema changes currently embedded in Program.cs into versioned migrations. Do not blindly copy legacy repair SQL: understand and test each transformation separately.
7. Remove startup EnsureCreated and ad-hoc schema mutation only after the migration path and adoption strategy have been tested on both fresh and restored legacy databases.

## Phase 2 — fresh-database validation

1. Start with a genuinely empty disposable SQL Server database.
2. Run dotnet ef database update using the migration chain.
3. Compare the resulting schema against the EF model and expected SQL metadata.
4. Run the full automated test suite and the end-to-end Compose smoke test.
5. Verify first-run setup, user/role creation, showroom/department setup, letter creation, reference allocation, PDF generation, archive/restore and audit records.
6. Repeat the migration from a second clean database to prove reproducibility.

## Phase 3 — existing-database baseline/adoption

The generated initial migration normally contains table-creation operations. It must not be executed against an existing database that already contains those tables.

1. Restore a recent production backup into an isolated staging SQL Server.
2. Compare the restored database schema with the generated initial migration and model snapshot. Include every historical additive bootstrap change and legacy repair.
3. Resolve all differences with reviewed migration operations or a separately approved one-time data/schema repair.
4. Only after schema parity is demonstrated, create the EF migrations history table and insert the exact initial migration ID and EF product version as a baseline marker. The baseline marker must correspond to the reviewed migration and must not be used to hide schema drift.
5. Verify that dotnet ef migrations list reports the baseline as applied and that a subsequent empty/no-op migration check does not propose unexpected changes.
6. Apply the next real migration to the restored database and verify data, indexes, constraints, identity behavior and application workflows.
7. Repeat from a second independently restored backup.

The exact SQL for the history-table baseline must be generated from the checked-in migration ID and EF product version; it must not be hard-coded in this planning document.

## Phase 4 — deployment and recovery

- Schedule a maintenance window and prevent concurrent application writes during schema-changing steps.
- Capture pre-migration backups of SQL, PDF and branding data.
- Record current image tag/digest and deployment configuration.
- Run the approved migration with an operator present; capture complete logs.
- Run post-migration integrity checks, critical application workflows and audit verification.
- Keep the previous application image available. If the new code is incompatible with the migrated schema, prefer a tested forward fix; restore the coordinated pre-migration backup only under the approved recovery procedure.
- Record migration ID, operator, timestamp, backup identifiers, test results and any residual risk.

## Release gate

The migration work remains BLOCKED until all are true:
- Initial migration and model snapshot are reviewed and committed.
- Fresh database migration passes.
- Existing database baseline/adoption passes against a restored representative backup.
- A subsequent real migration passes on that restored database.
- SQL + PDF + branding backup and restore are demonstrated.
- Rollback/forward-recovery decision is documented and rehearsed.
- Staging acceptance is signed off.

## Current evidence and limitations

- The repository currently uses EnsureCreated and hand-written SQL bootstrap statements.
- ops/sqlserver-preflight.sql is a read-only inventory aid; it has not been run against the production database.
- No production database, server, Docker host or backup has been accessed or changed as part of this planning work.
