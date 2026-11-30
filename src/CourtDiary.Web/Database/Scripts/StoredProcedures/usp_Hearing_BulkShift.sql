-- Court holiday or strike: move every scheduled hearing of one date to another.
CREATE OR ALTER PROCEDURE dbo.usp_Hearing_BulkShift
    @UserId   uniqueidentifier,
    @FromDate date,
    @ToDate   date,
    @Reason   nvarchar(200) = NULL,
    @Shifted  int OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF @FromDate IS NULL OR @ToDate IS NULL OR @FromDate = @ToDate
        THROW 50009, 'Choose a different date.', 1;

    DECLARE @Moved TABLE (HearingId uniqueidentifier, CaseId uniqueidentifier, Purpose nvarchar(100));
    DECLARE @Note nvarchar(400) = N'Moved to ' + FORMAT(@ToDate, 'dd MMM yyyy', 'en-IN')
                                  + COALESCE(N': ' + NULLIF(LTRIM(RTRIM(@Reason)), N''), N'');
    BEGIN TRAN;
        UPDATE h
        SET Outcome = 3, Proceedings = LEFT(@Note, 2000), UpdatedAt = SYSUTCDATETIME()
        OUTPUT inserted.HearingId, inserted.CaseId, inserted.Purpose INTO @Moved
        FROM dbo.Hearings h
        JOIN dbo.Cases c ON c.CaseId = h.CaseId AND c.IsDeleted = 0 AND c.Status = 1
        WHERE h.UserId = @UserId AND h.HearingDate = @FromDate AND h.IsDeleted = 0 AND h.Outcome = 0;
        SET @Shifted = @@ROWCOUNT;

        INSERT dbo.Hearings (CaseId, UserId, HearingDate, Purpose)
        SELECT m.CaseId, @UserId, @ToDate, m.Purpose FROM @Moved m;

        UPDATE c
        SET NextHearingDate = (SELECT MIN(h.HearingDate) FROM dbo.Hearings h
                               WHERE h.CaseId = c.CaseId AND h.UserId = @UserId AND h.IsDeleted = 0 AND h.Outcome = 0),
            UpdatedAt = SYSUTCDATETIME()
        FROM dbo.Cases c
        WHERE c.UserId = @UserId AND c.CaseId IN (SELECT CaseId FROM @Moved);

        INSERT dbo.AuditLog (UserId, Action, Detail)
        VALUES (@UserId, 'BulkShift', CONCAT(@Shifted, N' hearings from ', @FromDate, N' to ', @ToDate));
    COMMIT;
END;
GO
