-- Today page, print page and daily digest: hearings on one date, grouped by court in the UI.
CREATE OR ALTER PROCEDURE dbo.usp_Hearing_ListByDate
    @UserId      uniqueidentifier,
    @HearingDate date
AS
BEGIN
    SET NOCOUNT ON;
    SELECT h.HearingId, h.CaseId, h.HearingDate, c.CaseNumber, c.CaseYear, ct.CourtId, ct.Name AS CourtName,
           (SELECT TOP (1) p.Name FROM dbo.CaseParties p WHERE p.CaseId = c.CaseId AND p.Role = 1 ORDER BY p.SortOrder) AS ClientName,
           (SELECT TOP (1) p.Name FROM dbo.CaseParties p WHERE p.CaseId = c.CaseId AND p.Role = 2 ORDER BY p.SortOrder) AS OppositeParty,
           c.Stage, h.Purpose, c.JudgeName, h.Outcome, h.Proceedings, h.RowVersion
    FROM dbo.Hearings h
    JOIN dbo.Cases c   ON c.CaseId = h.CaseId AND c.IsDeleted = 0 AND c.Status <> 3
    JOIN dbo.Courts ct ON ct.CourtId = c.CourtId
    WHERE h.UserId = @UserId AND h.HearingDate = @HearingDate AND h.IsDeleted = 0 AND h.Outcome <> 3
    ORDER BY ct.Name, c.CaseNumber;
END;
GO
