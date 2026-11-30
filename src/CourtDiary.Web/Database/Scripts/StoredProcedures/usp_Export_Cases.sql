-- One row per hearing (case columns repeated); cases with no hearings appear once. Streamed to CSV.
CREATE OR ALTER PROCEDURE dbo.usp_Export_Cases
    @UserId uniqueidentifier
AS
BEGIN
    SET NOCOUNT ON;
    INSERT dbo.AuditLog (UserId, Action) VALUES (@UserId, 'Export');

    SELECT c.CaseNumber, c.CaseYear, c.CNR, c.CaseType, ct.Name AS CourtName, c.JudgeName, c.Stage,
           CASE c.Status WHEN 1 THEN 'Active' WHEN 2 THEN 'Disposed' ELSE 'Archived' END AS CaseStatus,
           c.FilingDate, c.DisposalDate, c.Outcome AS CaseOutcome, c.NextHearingDate,
           (SELECT STRING_AGG(p.Name + COALESCE(' (' + p.Phone + ')', ''), '; ') WITHIN GROUP (ORDER BY p.SortOrder)
              FROM dbo.CaseParties p WHERE p.CaseId = c.CaseId AND p.Role = 1) AS Clients,
           (SELECT STRING_AGG(p.Name, '; ') WITHIN GROUP (ORDER BY p.SortOrder)
              FROM dbo.CaseParties p WHERE p.CaseId = c.CaseId AND p.Role = 2) AS OppositeParties,
           (SELECT STRING_AGG(p.Name, '; ') WITHIN GROUP (ORDER BY p.SortOrder)
              FROM dbo.CaseParties p WHERE p.CaseId = c.CaseId AND p.Role = 3) AS OpposingCounsel,
           h.HearingDate, h.Purpose,
           CASE h.Outcome WHEN 0 THEN 'Scheduled' WHEN 1 THEN 'Held' WHEN 2 THEN 'Adjourned'
                          WHEN 3 THEN 'Rescheduled' WHEN 4 THEN 'Disposed' END AS HearingOutcome,
           h.Proceedings
    FROM dbo.Cases c
    JOIN dbo.Courts ct ON ct.CourtId = c.CourtId
    LEFT JOIN dbo.Hearings h ON h.CaseId = c.CaseId AND h.IsDeleted = 0
    WHERE c.UserId = @UserId AND c.IsDeleted = 0
    ORDER BY c.CaseNumber, c.CaseId, h.HearingDate;
END;
GO
