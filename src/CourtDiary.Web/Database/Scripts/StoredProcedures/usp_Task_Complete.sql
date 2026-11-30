CREATE OR ALTER PROCEDURE dbo.usp_Task_Complete
    @UserId uniqueidentifier,
    @TaskId uniqueidentifier,
    @Done   bit = 1
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.Tasks SET Status = CASE WHEN @Done = 1 THEN 1 ELSE 0 END, UpdatedAt = SYSUTCDATETIME()
    WHERE TaskId = @TaskId AND UserId = @UserId AND IsDeleted = 0;
    IF @@ROWCOUNT = 0
        THROW 50006, 'Task not found.', 1;
END;
GO
