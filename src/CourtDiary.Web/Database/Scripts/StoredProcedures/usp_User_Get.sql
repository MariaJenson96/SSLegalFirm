CREATE OR ALTER PROCEDURE dbo.usp_User_Get
    @UserId uniqueidentifier
AS
BEGIN
    SET NOCOUNT ON;
    SELECT UserId, MobileNumber, FullName, Email, EnrolmentNo, PrimaryCourts, ChamberAddress,
           DigestTime, EmailDigest, PushDigest, EveningDigest, EveningTime, AlertSound,
           Role, SecurityStamp, ConsentVersion, ConsentAt, CreatedAt, RowVersion
    FROM dbo.Users
    WHERE UserId = @UserId;
END;
GO
