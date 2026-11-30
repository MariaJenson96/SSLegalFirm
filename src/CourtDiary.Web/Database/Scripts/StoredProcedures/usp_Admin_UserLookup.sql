-- Support lookup by mobile number (any part) or name.
CREATE OR ALTER PROCEDURE dbo.usp_Admin_UserLookup
    @Term nvarchar(100)
AS
BEGIN
    SET NOCOUNT ON;
    SET @Term = NULLIF(LTRIM(RTRIM(@Term)), N'');
    IF @Term IS NULL RETURN;
    SELECT TOP (50) u.UserId, u.MobileNumber, u.FullName, u.Email, u.EnrolmentNo, u.Role, u.CreatedAt, u.LastSignInAt,
           (SELECT COUNT(*) FROM dbo.Cases c WHERE c.UserId = u.UserId AND c.IsDeleted = 0) AS CaseCount,
           (SELECT COUNT(*) FROM dbo.PushSubscriptions s WHERE s.UserId = u.UserId) AS PushCount
    FROM dbo.Users u
    WHERE u.MobileNumber LIKE N'%' + @Term + N'%' OR u.FullName LIKE N'%' + @Term + N'%' OR u.Email LIKE @Term + N'%'
    ORDER BY u.CreatedAt DESC;
END;
GO
