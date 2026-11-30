-- @View: 0 All open, 1 Due today and overdue, 2 Upcoming, 3 Done (latest 100)
CREATE OR ALTER PROCEDURE dbo.usp_Task_List
    @UserId uniqueidentifier,
    @View   tinyint = 0,
    @CaseId uniqueidentifier = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Today date = CAST(SYSDATETIMEOFFSET() AT TIME ZONE 'India Standard Time' AS date);
    SELECT TOP (CASE WHEN @View = 3 THEN 100 ELSE 1000 END)
           t.TaskId, t.CaseId, c.CaseNumber, t.Title, t.TaskType, t.DueAt, t.Status, t.RowVersion
    FROM dbo.Tasks t
    LEFT JOIN dbo.Cases c ON c.CaseId = t.CaseId AND c.IsDeleted = 0
    WHERE t.UserId = @UserId AND t.IsDeleted = 0
      AND (@CaseId IS NULL OR t.CaseId = @CaseId)
      AND (@View <> 0 OR t.Status = 0)
      AND (@View <> 1 OR (t.Status = 0 AND CAST(t.DueAt AT TIME ZONE 'India Standard Time' AS date) <= @Today))
      AND (@View <> 2 OR (t.Status = 0 AND CAST(t.DueAt AT TIME ZONE 'India Standard Time' AS date) > @Today))
      AND (@View <> 3 OR t.Status = 1)
    ORDER BY CASE WHEN @View = 3 THEN t.UpdatedAt END DESC, t.DueAt;
END;
GO
