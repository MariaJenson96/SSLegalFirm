-- Record proceedings and set next date and next stage in one step (one transaction).
CREATE OR ALTER PROCEDURE dbo.usp_Hearing_RecordProceedings
    @UserId          uniqueidentifier,
    @HearingId       uniqueidentifier,
    @Proceedings     nvarchar(2000),
    @Outcome         tinyint,              -- 1 Held, 2 Adjourned, 4 Disposed
    @NextHearingDate date = NULL,
    @NextPurpose     nvarchar(100) = NULL,
    @DisposalOutcome nvarchar(200) = NULL,
    @RowVersion      binary(8),
    @RowsAffected    int OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @CaseId uniqueidentifier, @HearingDate date, @CaseStatus tinyint;

    SELECT @CaseId = h.CaseId, @HearingDate = h.HearingDate, @CaseStatus = c.Status
    FROM dbo.Hearings h
    JOIN dbo.Cases c ON c.CaseId = h.CaseId AND c.IsDeleted = 0
    WHERE h.HearingId = @HearingId AND h.UserId = @UserId AND h.IsDeleted = 0;

    IF @CaseId IS NULL
        THROW 50004, 'Hearing not found.', 1;
    IF @CaseStatus <> 1
        THROW 50016, 'This case is disposed or archived.', 1;
    IF @Outcome NOT IN (1, 2, 4)
        THROW 50002, 'Choose an outcome.', 1;
    IF @Outcome <> 4 AND (@NextHearingDate IS NULL OR @NextHearingDate <= @HearingDate)
        THROW 50001, 'Next date must be after the hearing date.', 1;

    SET @NextPurpose = NULLIF(LTRIM(RTRIM(@NextPurpose)), N'');

    BEGIN TRAN;
        UPDATE dbo.Hearings
        SET Proceedings = NULLIF(@Proceedings, N''), Outcome = @Outcome, UpdatedAt = SYSUTCDATETIME()
        WHERE HearingId = @HearingId AND UserId = @UserId AND RowVersion = @RowVersion;
        SET @RowsAffected = @@ROWCOUNT;
        IF @RowsAffected = 0
        BEGIN
            ROLLBACK;
            RETURN;
        END;

        IF @Outcome = 4
        BEGIN
            UPDATE dbo.Cases
            SET Status = 2, DisposalDate = @HearingDate, NextHearingDate = NULL,
                Outcome = COALESCE(NULLIF(@DisposalOutcome, N''), Outcome), UpdatedAt = SYSUTCDATETIME()
            WHERE CaseId = @CaseId AND UserId = @UserId;
            -- Later scheduled dates no longer apply.
            UPDATE dbo.Hearings SET IsDeleted = 1, UpdatedAt = SYSUTCDATETIME()
            WHERE CaseId = @CaseId AND UserId = @UserId AND IsDeleted = 0 AND Outcome = 0 AND HearingDate > @HearingDate;
        END
        ELSE
        BEGIN
            IF NOT EXISTS (SELECT 1 FROM dbo.Hearings
                           WHERE CaseId = @CaseId AND UserId = @UserId AND IsDeleted = 0
                             AND Outcome = 0 AND HearingDate = @NextHearingDate)
                INSERT dbo.Hearings (CaseId, UserId, HearingDate, Purpose)
                VALUES (@CaseId, @UserId, @NextHearingDate, @NextPurpose);

            UPDATE dbo.Cases
            SET NextHearingDate = @NextHearingDate,
                Stage = COALESCE(@NextPurpose, Stage),
                UpdatedAt = SYSUTCDATETIME()
            WHERE CaseId = @CaseId AND UserId = @UserId;
        END;
    COMMIT;
END;
GO
