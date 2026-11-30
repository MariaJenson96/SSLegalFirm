CREATE OR ALTER PROCEDURE dbo.usp_User_UpdateSettings
    @UserId        uniqueidentifier,
    @DigestTime    time(0),
    @EmailDigest   bit,
    @PushDigest    bit,
    @EveningDigest bit,
    @EveningTime   time(0),
    @AlertSound    varchar(20),
    @RowVersion    binary(8),
    @RowsAffected  int OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.Users
    SET DigestTime = @DigestTime, EmailDigest = @EmailDigest, PushDigest = @PushDigest,
        EveningDigest = @EveningDigest, EveningTime = @EveningTime, AlertSound = @AlertSound
    WHERE UserId = @UserId AND RowVersion = @RowVersion;
    SET @RowsAffected = @@ROWCOUNT;
END;
GO
