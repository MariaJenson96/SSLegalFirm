CREATE OR ALTER PROCEDURE dbo.usp_Task_SoftDelete
    @UserId uniqueidentifier,
    @TaskId uniqueidentifier
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.Tasks SET IsDeleted = 1, UpdatedAt = SYSUTCDATETIME()
    WHERE TaskId = @TaskId AND UserId = @UserId AND IsDeleted = 0;
    IF @@ROWCOUNT = 0
        THROW 50006, 'Task not found.', 1;
END;
GO
