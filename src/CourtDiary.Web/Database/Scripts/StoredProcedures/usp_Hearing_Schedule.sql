-- Adds a scheduled hearing to a case (for example a "Date awaited" case that now has a date).
CREATE OR ALTER PROCEDURE dbo.usp_Hearing_Schedule
    @UserId      uniqueidentifier,
    @CaseId      uniqueidentifier,
    @HearingDate date,
    @Purpose     nvarchar(100) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.Cases WHERE CaseId = @CaseId AND UserId = @UserId AND IsDeleted = 0 AND Status = 1)
        THROW 50005, 'Case not found or not active.', 1;
    IF @HearingDate IS NULL
        THROW 50009, 'Choose a date.', 1;
    IF EXISTS (SELECT 1 FROM dbo.Hearings WHERE CaseId = @CaseId AND UserId = @UserId
               AND IsDeleted = 0 AND Outcome = 0 AND HearingDate = @HearingDate)
        THROW 50009, 'This case already has a hearing on that date.', 1;

    BEGIN TRAN;
        INSERT dbo.Hearings (CaseId, UserId, HearingDate, Purpose)
        VALUES (@CaseId, @UserId, @HearingDate, NULLIF(LTRIM(RTRIM(@Purpose)), N''));
        UPDATE dbo.Cases
        SET NextHearingDate = (SELECT MIN(HearingDate) FROM dbo.Hearings
                               WHERE CaseId = @CaseId AND UserId = @UserId AND IsDeleted = 0 AND Outcome = 0),
            UpdatedAt = SYSUTCDATETIME()
        WHERE CaseId = @CaseId AND UserId = @UserId;
    COMMIT;
END;
GO
