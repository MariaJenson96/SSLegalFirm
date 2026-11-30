CREATE OR ALTER PROCEDURE dbo.usp_Case_SoftDelete
    @UserId uniqueidentifier,
    @CaseId uniqueidentifier
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRAN;
        UPDATE dbo.Cases SET IsDeleted = 1, UpdatedAt = SYSUTCDATETIME()
        WHERE CaseId = @CaseId AND UserId = @UserId AND IsDeleted = 0;
        IF @@ROWCOUNT = 0
            THROW 50005, 'Case not found.', 1;
        UPDATE dbo.Hearings SET IsDeleted = 1, UpdatedAt = SYSUTCDATETIME()
        WHERE CaseId = @CaseId AND UserId = @UserId AND IsDeleted = 0;
        UPDATE dbo.Tasks SET IsDeleted = 1, UpdatedAt = SYSUTCDATETIME()
        WHERE CaseId = @CaseId AND UserId = @UserId AND IsDeleted = 0;
    COMMIT;
END;
GO
