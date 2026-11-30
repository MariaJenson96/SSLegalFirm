-- System courts plus the user's own custom courts.
CREATE OR ALTER PROCEDURE dbo.usp_Court_List
    @UserId uniqueidentifier = NULL,
    @SystemOnly bit = 0
AS
BEGIN
    SET NOCOUNT ON;
    SELECT CourtId, UserId, Name, CourtType, CourtLevel, District, State
    FROM dbo.Courts
    WHERE IsDeleted = 0
      AND (UserId IS NULL OR (@SystemOnly = 0 AND UserId = @UserId))
    ORDER BY CourtLevel, Name;
END;
GO
