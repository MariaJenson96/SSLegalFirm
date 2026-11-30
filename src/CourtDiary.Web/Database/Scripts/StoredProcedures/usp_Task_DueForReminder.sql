-- Claims open tasks that are due and not yet reminded (stamps RemindedAt) and returns them.
-- Tasks more than @MaxLateHours overdue are stamped without being returned, so nobody gets a stale alarm.
CREATE OR ALTER PROCEDURE dbo.usp_Task_DueForReminder
    @Now          datetimeoffset(0),
    @Batch        int = 500,
    @MaxLateHours int = 12
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Claimed TABLE (TaskId uniqueidentifier, UserId uniqueidentifier, CaseId uniqueidentifier NULL,
                            Title nvarchar(200), TaskType tinyint, DueAt datetimeoffset(0));
    UPDATE TOP (@Batch) t
    SET RemindedAt = @Now
    OUTPUT inserted.TaskId, inserted.UserId, inserted.CaseId, inserted.Title, inserted.TaskType, inserted.DueAt INTO @Claimed
    FROM dbo.Tasks t WITH (READPAST, UPDLOCK, ROWLOCK)
    WHERE t.Status = 0 AND t.RemindedAt IS NULL AND t.IsDeleted = 0 AND t.DueAt <= @Now;

    SELECT k.TaskId, k.UserId, k.CaseId, c.CaseNumber, k.Title, k.TaskType, k.DueAt,
           u.FullName, u.AlertSound
    FROM @Claimed k
    JOIN dbo.Users u ON u.UserId = k.UserId
    LEFT JOIN dbo.Cases c ON c.CaseId = k.CaseId
    WHERE k.DueAt > DATEADD(HOUR, -@MaxLateHours, @Now);
END;
GO
