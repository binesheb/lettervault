/*
LetterVault production preflight — READ ONLY
Run against the LetterVault SQL Server instance before selecting Express/Standard
or planning EF Core migration adoption. Does not change schema or data.
*/

SET NOCOUNT ON;

SELECT
    CAST(SERVERPROPERTY('ServerName') AS nvarchar(128)) AS ServerName,
    CAST(SERVERPROPERTY('Edition') AS nvarchar(128)) AS Edition,
    CAST(SERVERPROPERTY('ProductVersion') AS nvarchar(64)) AS ProductVersion,
    CAST(SERVERPROPERTY('ProductLevel') AS nvarchar(64)) AS ProductLevel,
    DB_NAME() AS ConnectedDatabase;

SELECT
    d.name AS DatabaseName,
    d.state_desc AS State,
    d.recovery_model_desc AS RecoveryModel,
    d.compatibility_level AS CompatibilityLevel,
    CAST(SUM(CASE WHEN mf.type_desc = 'ROWS' THEN mf.size ELSE 0 END) * 8.0 / 1024 AS decimal(18,2)) AS DataFileSizeMB,
    CAST(SUM(CASE WHEN mf.type_desc = 'LOG' THEN mf.size ELSE 0 END) * 8.0 / 1024 AS decimal(18,2)) AS LogFileSizeMB
FROM sys.databases AS d
LEFT JOIN sys.master_files AS mf ON mf.database_id = d.database_id
WHERE d.name = N'LetterVault'
GROUP BY d.name, d.state_desc, d.recovery_model_desc, d.compatibility_level;

USE [LetterVault];

SELECT
    s.name AS SchemaName,
    t.name AS TableName,
    SUM(ps.row_count) AS ApproximateRows
FROM sys.tables AS t
JOIN sys.schemas AS s ON s.schema_id = t.schema_id
JOIN sys.dm_db_partition_stats AS ps ON ps.object_id = t.object_id
WHERE ps.index_id IN (0, 1)
GROUP BY s.name, t.name
ORDER BY s.name, t.name;

SELECT
    COUNT(*) AS UserTableCount
FROM sys.tables
WHERE is_ms_shipped = 0;
