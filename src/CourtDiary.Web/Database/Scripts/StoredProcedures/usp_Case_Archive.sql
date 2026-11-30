-- Archive (@Archive = 1) or restore a case.
CREATE OR ALTER PROCEDURE dbo.usp_Case_Archive
    @UserId       uniqueidentifier,
    @CaseId       uniqueidentifier,
    @Archive      bit,
    @RowVersion   binary(8),
    @RowsAffected int OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.Cases
    SET Status = CASE WHEN @Archive = 1 THEN 3 WHEN DisposalDate IS NOT NULL THEN 2 ELSE 1 END,
        UpdatedAt = SYSUTCDATETIME()
    WHERE CaseId = @CaseId AND UserId = @UserId AND IsDeleted = 0 AND RowVersion = @RowVersion;
    SET @RowsAffected = @@ROWCOUNT;
END;
GO
