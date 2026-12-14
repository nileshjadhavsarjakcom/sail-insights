/*
    SAIL Insights - least-privilege database principals.

    sail_query  : used by the query engine to read the warehouse. SELECT on dw only.
                  Even if a bug slipped past the semantic compiler, this login cannot
                  write data or read the bi metadata/security tables.
    sail_app    : used by the API for metadata (reports, dashboards, audit). No access to dw.

    Passwords come from sqlcmd variables (-v QUERY_PASSWORD=... APP_PASSWORD=...);
    never commit real secrets. In Azure use managed identities instead of SQL logins.
*/
SET NOCOUNT ON;
GO

IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = N'sail_query')
    CREATE LOGIN sail_query WITH PASSWORD = N'$(QUERY_PASSWORD)', CHECK_POLICY = ON;
IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = N'sail_app')
    CREATE LOGIN sail_app WITH PASSWORD = N'$(APP_PASSWORD)', CHECK_POLICY = ON;
GO

IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'sail_query')
    CREATE USER sail_query FOR LOGIN sail_query;
IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'sail_app')
    CREATE USER sail_app FOR LOGIN sail_app;
GO

GRANT SELECT ON SCHEMA::dw TO sail_query;
DENY  INSERT, UPDATE, DELETE, ALTER, EXECUTE ON SCHEMA::dw TO sail_query;
DENY  SELECT ON SCHEMA::bi TO sail_query;

GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::bi TO sail_app;
DENY  SELECT ON SCHEMA::dw TO sail_app;
GO
