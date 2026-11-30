-- Court Diary menu: High Court (1) or District Court (2) view of the signed-in user's cases.
CREATE OR ALTER PROCEDURE dbo.usp_Case_ListByCourtLevel
    @UserId     uniqueidentifier,
    @CourtLevel tinyint,          -- 1 High Court, 2 District Court
    @View       tinyint = 1,      -- 1 Upcoming, 2 Decided, 3 Past
    @Search     nvarchar(50) = NULL,
    @Page       int = 1,
    @PageSize   int = 50
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Today date = CAST(SYSDATETIMEOFFSET() AT TIME ZONE 'India Standard Time' AS date);
    SET @Search = NULLIF(LTRIM(RTRIM(@Search)), N'');
    IF @Page < 1 SET @Page = 1;
    IF @PageSize NOT BETWEEN 1 AND 200 SET @PageSize = 50;

    SELECT c.CaseId, c.CaseNumber, c.CaseYear, c.CNR, c.CaseType, c.Stage, c.Status, c.NextHearingDate,
           ct.Name AS CourtName, ct.CourtLevel,
           (SELECT TOP (1) p.Name FROM dbo.CaseParties p
             WHERE p.CaseId = c.CaseId AND p.Role = 1 ORDER BY p.SortOrder) AS ClientName,
           (SELECT TOP (1) p.Name FROM dbo.CaseParties p
             WHERE p.CaseId = c.CaseId AND p.Role = 2 ORDER BY p.SortOrder) AS OppositeParty,
           COUNT(*) OVER () AS TotalRows
    FROM dbo.Cases c
    JOIN dbo.Courts ct ON ct.CourtId = c.CourtId
    WHERE c.UserId = @UserId
      AND c.IsDeleted = 0
      AND ct.CourtLevel = @CourtLevel
      AND (@View <> 1 OR (c.Status = 1 AND c.NextHearingDate >= @Today))
      AND (@View <> 2 OR c.Status = 2)
      AND (@View <> 3 OR (c.Status = 1 AND c.NextHearingDate < @Today))
      AND (@Search IS NULL OR c.CaseNumber LIKE @Search + N'%' OR c.CNR = @Search)
    ORDER BY CASE WHEN @View = 1 THEN c.NextHearingDate END ASC,
             c.NextHearingDate DESC
    OFFSET (@Page - 1) * @PageSize ROWS FETCH NEXT @PageSize ROWS ONLY
    OPTION (RECOMPILE);
END;
GO
