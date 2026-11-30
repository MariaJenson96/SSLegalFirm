-- Inserts when @NoteId is NULL, otherwise updates with the RowVersion concurrency check.
CREATE OR ALTER PROCEDURE dbo.usp_Note_Save
    @UserId       uniqueidentifier,
    @NoteId       uniqueidentifier = NULL,
    @Body         nvarchar(max),
    @RowVersion   binary(8) = NULL,
    @SavedNoteId  uniqueidentifier OUTPUT,
    @RowsAffected int OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    IF LEN(ISNULL(@Body, N'')) = 0 OR LEN(@Body) > 10000
        THROW 50008, 'A note must be 1 to 10,000 characters.', 1;

    IF @NoteId IS NULL
    BEGIN
        DECLARE @New TABLE (NoteId uniqueidentifier);
        INSERT dbo.Notes (UserId, Body) OUTPUT inserted.NoteId INTO @New VALUES (@UserId, @Body);
        SELECT @SavedNoteId = NoteId FROM @New;
        SET @RowsAffected = 1;
    END
    ELSE
    BEGIN
        UPDATE dbo.Notes SET Body = @Body, UpdatedAt = SYSUTCDATETIME()
        WHERE NoteId = @NoteId AND UserId = @UserId AND IsDeleted = 0 AND RowVersion = @RowVersion;
        SET @RowsAffected = @@ROWCOUNT;
        SET @SavedNoteId = @NoteId;
    END;
END;
GO
