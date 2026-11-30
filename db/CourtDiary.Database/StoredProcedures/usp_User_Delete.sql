-- DPDP erasure: removes all of a user's data at once.
CREATE OR ALTER PROCEDURE dbo.usp_User_Delete
    @UserId uniqueidentifier
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @Mobile varchar(15) = (SELECT MobileNumber FROM dbo.Users WHERE UserId = @UserId);
    IF @Mobile IS NULL
        THROW 50015, 'Account not found.', 1;

    BEGIN TRAN;
        DELETE dbo.Notes             WHERE UserId = @UserId;
        DELETE dbo.Tasks             WHERE UserId = @UserId;
        DELETE dbo.Hearings          WHERE UserId = @UserId;
        DELETE dbo.CaseParties       WHERE UserId = @UserId;
        DELETE dbo.Cases             WHERE UserId = @UserId;
        DELETE dbo.Courts            WHERE UserId = @UserId;
        DELETE dbo.PushSubscriptions WHERE UserId = @UserId;
        DELETE dbo.NotificationLog   WHERE UserId = @UserId;
        DELETE dbo.OtpCodes          WHERE MobileNumber = @Mobile;
        DELETE dbo.Users             WHERE UserId = @UserId;
        INSERT dbo.AuditLog (UserId, Action, Detail) VALUES (@UserId, 'AccountDelete', N'All user data erased');
    COMMIT;
END;
GO
