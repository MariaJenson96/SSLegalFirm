-- Case, parties and hearings as three result sets.
CREATE OR ALTER PROCEDURE dbo.usp_Case_Get
    @UserId uniqueidentifier,
    @CaseId uniqueidentifier
AS
BEGIN
    SET NOCOUNT ON;
    SELECT c.CaseId, c.CourtId, ct.Name AS CourtName, ct.CourtType, ct.CourtLevel,
           c.CaseNumber, c.CaseYear, c.CNR, c.CaseType, c.JudgeName, c.Stage, c.Status,
           c.FilingDate, c.DisposalDate, c.Outcome, c.NextHearingDate, c.Notes, c.UpdatedAt, c.RowVersion
    FROM dbo.Cases c
    JOIN dbo.Courts ct ON ct.CourtId = c.CourtId
    WHERE c.CaseId = @CaseId AND c.UserId = @UserId AND c.IsDeleted = 0;

    SELECT p.PartyId, p.Role, p.Name, p.Phone, p.Side, p.SortOrder
    FROM dbo.CaseParties p
    JOIN dbo.Cases c ON c.CaseId = p.CaseId
    WHERE p.CaseId = @CaseId AND c.UserId = @UserId AND c.IsDeleted = 0
    ORDER BY p.Role, p.SortOrder;

    SELECT h.HearingId, h.HearingDate, h.Purpose, h.Proceedings, h.Outcome, h.UpdatedAt, h.RowVersion
    FROM dbo.Hearings h
    WHERE h.CaseId = @CaseId AND h.UserId = @UserId AND h.IsDeleted = 0
    ORDER BY h.HearingDate DESC, h.CreatedAt DESC;
END;
GO
