-- Pending matters: past dates with no proceedings entered.
CREATE OR ALTER PROCEDURE dbo.usp_Hearing_ListPending
    @UserId uniqueidentifier
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Today date = CAST(SYSDATETIMEOFFSET() AT TIME ZONE 'India Standard Time' AS date);
    SELECT h.HearingId, h.CaseId, h.HearingDate, c.CaseNumber, c.CaseYear, ct.CourtId, ct.Name AS CourtName,
           (SELECT TOP (1) p.Name FROM dbo.CaseParties p WHERE p.CaseId = c.CaseId AND p.Role = 1 ORDER BY p.SortOrder) AS ClientName,
           (SELECT TOP (1) p.Name FROM dbo.CaseParties p WHERE p.CaseId = c.CaseId AND p.Role = 2 ORDER BY p.SortOrder) AS OppositeParty,
           c.Stage, h.Purpose, c.JudgeName, h.Outcome, h.Proceedings, h.RowVersion
    FROM dbo.Hearings h
    JOIN dbo.Cases c   ON c.CaseId = h.CaseId AND c.IsDeleted = 0 AND c.Status = 1
    JOIN dbo.Courts ct ON ct.CourtId = c.CourtId
    WHERE h.UserId = @UserId AND h.HearingDate < @Today AND h.IsDeleted = 0 AND h.Outcome = 0
    ORDER BY h.HearingDate, ct.Name, c.CaseNumber;
END;
GO
