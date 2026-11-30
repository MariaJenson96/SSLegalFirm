-- Users whose digest time falls in [@FromTime, @ToTime] today and who have not had this digest yet.
-- @Kind: 1 Morning daily list, 2 Evening "tomorrow's list"
CREATE OR ALTER PROCEDURE dbo.usp_Digest_UsersDue
    @Kind     tinyint,
    @ForDate  date,
    @FromTime time(0),
    @ToTime   time(0)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT u.UserId, u.FullName, u.Email, u.EmailDigest, u.PushDigest
    FROM dbo.Users u
    WHERE (u.EmailDigest = 1 OR u.PushDigest = 1)
      AND ((@Kind = 1 AND u.DigestTime BETWEEN @FromTime AND @ToTime)
        OR (@Kind = 2 AND u.EveningDigest = 1 AND u.EveningTime BETWEEN @FromTime AND @ToTime))
      AND NOT EXISTS (SELECT 1 FROM dbo.NotificationLog l
                      WHERE l.UserId = u.UserId AND l.Kind = @Kind AND l.ForDate = @ForDate);
END;
GO
