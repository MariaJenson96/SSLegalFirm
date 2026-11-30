-- Two result sets: the day's hearings and the day's open tasks.
CREATE OR ALTER PROCEDURE dbo.usp_Digest_ItemsForUser
    @UserId  uniqueidentifier,
    @ForDate date
AS
BEGIN
    SET NOCOUNT ON;
    EXEC dbo.usp_Hearing_ListByDate @UserId = @UserId, @HearingDate = @ForDate;

    SELECT t.TaskId, t.CaseId, c.CaseNumber, t.Title, t.TaskType, t.DueAt, t.Status, t.RowVersion
    FROM dbo.Tasks t
    LEFT JOIN dbo.Cases c ON c.CaseId = t.CaseId AND c.IsDeleted = 0
    WHERE t.UserId = @UserId AND t.IsDeleted = 0 AND t.Status = 0
      AND CAST(t.DueAt AT TIME ZONE 'India Standard Time' AS date) = @ForDate
    ORDER BY t.DueAt;
END;
GO
