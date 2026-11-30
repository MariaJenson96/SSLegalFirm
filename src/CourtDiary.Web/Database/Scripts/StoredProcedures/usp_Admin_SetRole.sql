CREATE OR ALTER PROCEDURE dbo.usp_Admin_SetRole
    @UserId uniqueidentifier,
    @Role   tinyint
AS
BEGIN
    SET NOCOUNT ON;
    IF @Role NOT IN (1, 9) THROW 50015, 'Unknown role.', 1;
    UPDATE dbo.Users SET Role = @Role, SecurityStamp = NEWID() WHERE UserId = @UserId;
    IF @@ROWCOUNT = 0 THROW 50015, 'Account not found.', 1;
END;
GO
