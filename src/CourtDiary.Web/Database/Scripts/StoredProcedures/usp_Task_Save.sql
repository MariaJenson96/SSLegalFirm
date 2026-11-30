CREATE OR ALTER PROCEDURE dbo.usp_Task_Save
    @UserId       uniqueidentifier,
    @TaskId       uniqueidentifier = NULL,
    @CaseId       uniqueidentifier = NULL,
    @Title        nvarchar(200),
    @TaskType     tinyint,
    @DueAt        datetimeoffset(0),
    @RowVersion   binary(8) = NULL,
    @SavedTaskId  uniqueidentifier OUTPUT,
    @RowsAffected int OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET @Title = LTRIM(RTRIM(@Title));
    IF LEN(ISNULL(@Title, N'')) = 0
        THROW 50006, 'Enter a title.', 1;
    IF @TaskType NOT IN (1, 2, 3, 9)
        THROW 50006, 'Choose a task type.', 1;
    IF @CaseId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.Cases WHERE CaseId = @CaseId AND UserId = @UserId AND IsDeleted = 0)
        THROW 50005, 'Case not found.', 1;

    IF @TaskId IS NULL
    BEGIN
        DECLARE @New TABLE (TaskId uniqueidentifier);
        INSERT dbo.Tasks (UserId, CaseId, Title, TaskType, DueAt)
        OUTPUT inserted.TaskId INTO @New
        VALUES (@UserId, @CaseId, @Title, @TaskType, @DueAt);
        SELECT @SavedTaskId = TaskId FROM @New;
        SET @RowsAffected = 1;
    END
    ELSE
    BEGIN
        UPDATE dbo.Tasks
        SET CaseId = @CaseId, Title = @Title, TaskType = @TaskType,
            RemindedAt = CASE WHEN DueAt <> @DueAt THEN NULL ELSE RemindedAt END,
            DueAt = @DueAt, UpdatedAt = SYSUTCDATETIME()
        WHERE TaskId = @TaskId AND UserId = @UserId AND IsDeleted = 0 AND RowVersion = @RowVersion;
        SET @RowsAffected = @@ROWCOUNT;
        SET @SavedTaskId = @TaskId;
    END;
END;
GO
