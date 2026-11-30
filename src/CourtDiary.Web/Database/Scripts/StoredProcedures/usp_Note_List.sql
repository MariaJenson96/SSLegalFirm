-- Notes popup list: newest first, first 200 characters for the preview.
CREATE OR ALTER PROCEDURE dbo.usp_Note_List
    @UserId uniqueidentifier
AS
BEGIN
    SET NOCOUNT ON;
    SELECT NoteId, LEFT(Body, 200) AS Preview, LEN(Body) AS BodyLength, CreatedAt, UpdatedAt
    FROM dbo.Notes
    WHERE UserId = @UserId AND IsDeleted = 0
    ORDER BY UpdatedAt DESC, CreatedAt DESC;
END;
GO
