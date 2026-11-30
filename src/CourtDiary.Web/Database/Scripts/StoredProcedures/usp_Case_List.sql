-- Cases page: search (case number, CNR, client or any party, court) + filters + paging.
-- @View: 0 All (not archived), 1 Upcoming, 2 Decided, 3 Past, 4 Date awaited, 5 Archived
CREATE OR ALTER PROCEDURE dbo.usp_Case_List
    @UserId   uniqueidentifier,
    @View     tinyint = 0,
    @Search   nvarchar(100) = NULL,
    @CourtId  uniqueidentifier = NULL,
    @CaseType nvarchar(50) = NULL,
    @Page     int = 1,
    @PageSize int = 25
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Today date = CAST(SYSDATETIMEOFFSET() AT TIME ZONE 'India Standard Time' AS date);
    SET @Search = NULLIF(LTRIM(RTRIM(@Search)), N'');
    SET @CaseType = NULLIF(LTRIM(RTRIM(@CaseType)), N'');
    IF @Page < 1 SET @Page = 1;
    IF @PageSize NOT BETWEEN 1 AND 200 SET @PageSize = 25;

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
      AND (@View <> 0 OR c.Status IN (1, 2))
      AND (@View <> 1 OR (c.Status = 1 AND c.NextHearingDate >= @Today))
      AND (@View <> 2 OR c.Status = 2)
      AND (@View <> 3 OR (c.Status = 1 AND c.NextHearingDate < @Today))
      AND (@View <> 4 OR (c.Status = 1 AND c.NextHearingDate IS NULL))
      AND (@View <> 5 OR c.Status = 3)
      AND (@CourtId IS NULL OR c.CourtId = @CourtId)
      AND (@CaseType IS NULL OR c.CaseType = @CaseType)
      AND (@Search IS NULL
           OR c.CaseNumber LIKE @Search + N'%'
           OR c.CNR = @Search
           OR ct.Name LIKE N'%' + @Search + N'%'
           OR EXISTS (SELECT 1 FROM dbo.CaseParties p
                      WHERE p.CaseId = c.CaseId AND p.Name LIKE N'%' + @Search + N'%'))
    ORDER BY CASE WHEN @View = 1 THEN c.NextHearingDate END ASC,
             CASE WHEN @View = 2 THEN c.DisposalDate END DESC,
             c.NextHearingDate DESC, c.UpdatedAt DESC
    OFFSET (@Page - 1) * @PageSize ROWS FETCH NEXT @PageSize ROWS ONLY
    OPTION (RECOMPILE);
END;
GO
