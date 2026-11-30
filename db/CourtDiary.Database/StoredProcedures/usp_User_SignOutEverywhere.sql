-- A new security stamp ends every open session at its next revalidation.
CREATE OR ALTER PROCEDURE dbo.usp_User_SignOutEverywhere
    @UserId uniqueidentifier
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRAN;
        UPDATE dbo.Users SET SecurityStamp = NEWID() WHERE UserId = @UserId;
        INSERT dbo.AuditLog (UserId, Action) VALUES (@UserId, 'SignOutEverywhere');
    COMMIT;
END;
GO
