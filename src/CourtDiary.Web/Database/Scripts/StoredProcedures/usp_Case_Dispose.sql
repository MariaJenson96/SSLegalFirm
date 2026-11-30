-- Marks a case disposed with date and outcome; closes or removes its scheduled hearings.
CREATE OR ALTER PROCEDURE dbo.usp_Case_Dispose
    @UserId       uniqueidentifier,
    @CaseId       uniqueidentifier,
    @DisposalDate date,
    @Outcome      nvarchar(200),
    @RowVersion   binary(8),
    @RowsAffected int OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF @DisposalDate IS NULL
        THROW 50002, 'Enter the disposal date.', 1;

    BEGIN TRAN;
        UPDATE dbo.Cases
        SET Status = 2, DisposalDate = @DisposalDate, Outcome = NULLIF(LTRIM(RTRIM(@Outcome)), N''),
            NextHearingDate = NULL, UpdatedAt = SYSUTCDATETIME()
        WHERE CaseId = @CaseId AND UserId = @UserId AND IsDeleted = 0 AND RowVersion = @RowVersion;
        SET @RowsAffected = @@ROWCOUNT;
        IF @RowsAffected = 0
        BEGIN
            ROLLBACK;
            RETURN;
        END;

        UPDATE dbo.Hearings
        SET Outcome = 4, Proceedings = COALESCE(Proceedings, N'Disposed: ' + NULLIF(@Outcome, N'')), UpdatedAt = SYSUTCDATETIME()
        WHERE CaseId = @CaseId AND UserId = @UserId AND IsDeleted = 0 AND Outcome = 0 AND HearingDate = @DisposalDate;

        UPDATE dbo.Hearings
        SET IsDeleted = 1, UpdatedAt = SYSUTCDATETIME()
        WHERE CaseId = @CaseId AND UserId = @UserId AND IsDeleted = 0 AND Outcome = 0 AND HearingDate > @DisposalDate;
    COMMIT;
END;
GO
