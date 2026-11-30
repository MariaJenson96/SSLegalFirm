CREATE OR ALTER PROCEDURE dbo.usp_Admin_Stats
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Today date = CAST(SYSDATETIMEOFFSET() AT TIME ZONE 'India Standard Time' AS date);
    SELECT
        (SELECT COUNT(*) FROM dbo.Users) AS TotalUsers,
        (SELECT COUNT(*) FROM dbo.Users WHERE CreatedAt >= DATEADD(DAY, -7, SYSUTCDATETIME())) AS NewUsers7d,
        (SELECT COUNT(*) FROM dbo.Users WHERE LastSignInAt >= DATEADD(DAY, -30, SYSUTCDATETIME())) AS ActiveUsers30d,
        (SELECT COUNT(*) FROM dbo.Cases WHERE IsDeleted = 0) AS TotalCases,
        (SELECT COUNT(*) FROM dbo.Hearings WHERE IsDeleted = 0 AND HearingDate = @Today AND Outcome <> 3) AS HearingsToday,
        (SELECT COUNT(DISTINCT UserId) FROM dbo.PushSubscriptions) AS UsersWithPush,
        (SELECT COUNT(*) FROM dbo.Notes WHERE IsDeleted = 0) AS TotalNotes;
END;
GO
