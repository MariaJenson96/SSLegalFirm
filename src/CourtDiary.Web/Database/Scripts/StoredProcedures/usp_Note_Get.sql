CREATE OR ALTER PROCEDURE dbo.usp_Note_Get
    @UserId uniqueidentifier,
    @NoteId uniqueidentifier
AS
BEGIN
    SET NOCOUNT ON;
    SELECT NoteId, Body, CreatedAt, UpdatedAt, RowVersion
    FROM dbo.Notes
    WHERE NoteId = @NoteId AND UserId = @UserId AND IsDeleted = 0;
END;
GO
