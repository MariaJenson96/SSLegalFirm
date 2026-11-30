-- /health endpoint: proves the app can reach the database and execute procedures.
CREATE OR ALTER PROCEDURE dbo.usp_Health_Check
AS
BEGIN
    SET NOCOUNT ON;
    SELECT 1;
END;
GO
