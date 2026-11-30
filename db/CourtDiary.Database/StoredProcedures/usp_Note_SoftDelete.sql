CREATE OR ALTER PROCEDURE dbo.usp_Note_SoftDelete
    @UserId uniqueidentifier,
    @NoteId uniqueidentifier
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.Notes SET IsDeleted = 1, UpdatedAt = SYSUTCDATETIME()
    WHERE NoteId = @NoteId AND UserId = @UserId AND IsDeleted = 0;
    IF @@ROWCOUNT = 0
        THROW 50007, 'Note not found.', 1;
END;
GO
