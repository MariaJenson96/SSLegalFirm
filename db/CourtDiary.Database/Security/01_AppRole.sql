-- The app's database user may only EXECUTE procedures in dbo; it has no direct table rights.
-- Create the login/user for your environment, then: ALTER ROLE app_executor ADD MEMBER [<app user>];
-- (On Azure SQL use the App Service managed identity: CREATE USER [<app-name>] FROM EXTERNAL PROVIDER;)
IF DATABASE_PRINCIPAL_ID(N'app_executor') IS NULL
    CREATE ROLE app_executor AUTHORIZATION dbo;
GO
GRANT EXECUTE ON SCHEMA::dbo TO app_executor;
GO
