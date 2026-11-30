CREATE OR ALTER PROCEDURE dbo.usp_Case_UpdateNotes
    @UserId       uniqueidentifier,
    @CaseId       uniqueidentifier,
    @Notes        nvarchar(max),
    @RowVersion   binary(8),
    @RowsAffected int OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    IF LEN(ISNULL(@Notes, N'')) > 20000
        THROW 50002, 'Case notes can be up to 20,000 characters.', 1;
    UPDATE dbo.Cases
    SET Notes = NULLIF(@Notes, N''), UpdatedAt = SYSUTCDATETIME()
    WHERE CaseId = @CaseId AND UserId = @UserId AND IsDeleted = 0 AND RowVersion = @RowVersion;
    SET @RowsAffected = @@ROWCOUNT;
END;
GO
