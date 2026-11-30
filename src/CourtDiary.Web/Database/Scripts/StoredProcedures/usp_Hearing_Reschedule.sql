-- Postpone or advance a scheduled hearing. The old row stays in history as "Rescheduled".
CREATE OR ALTER PROCEDURE dbo.usp_Hearing_Reschedule
    @UserId       uniqueidentifier,
    @HearingId    uniqueidentifier,
    @NewDate      date,
    @Reason       nvarchar(200) = NULL,
    @RowVersion   binary(8),
    @RowsAffected int OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @CaseId uniqueidentifier, @OldDate date, @Purpose nvarchar(100), @Outcome tinyint;

    SELECT @CaseId = h.CaseId, @OldDate = h.HearingDate, @Purpose = h.Purpose, @Outcome = h.Outcome
    FROM dbo.Hearings h
    JOIN dbo.Cases c ON c.CaseId = h.CaseId AND c.IsDeleted = 0 AND c.Status = 1
    WHERE h.HearingId = @HearingId AND h.UserId = @UserId AND h.IsDeleted = 0;

    IF @CaseId IS NULL
        THROW 50004, 'Hearing not found.', 1;
    IF @Outcome <> 0
        THROW 50009, 'Only a scheduled hearing can be moved.', 1;
    IF @NewDate IS NULL OR @NewDate = @OldDate
        THROW 50009, 'Choose a different date.', 1;

    BEGIN TRAN;
        UPDATE dbo.Hearings
        SET Outcome = 3,
            Proceedings = N'Moved to ' + FORMAT(@NewDate, 'dd MMM yyyy', 'en-IN')
                          + COALESCE(N': ' + NULLIF(LTRIM(RTRIM(@Reason)), N''), N''),
            UpdatedAt = SYSUTCDATETIME()
        WHERE HearingId = @HearingId AND UserId = @UserId AND RowVersion = @RowVersion;
        SET @RowsAffected = @@ROWCOUNT;
        IF @RowsAffected = 0
        BEGIN
            ROLLBACK;
            RETURN;
        END;

        INSERT dbo.Hearings (CaseId, UserId, HearingDate, Purpose)
        VALUES (@CaseId, @UserId, @NewDate, @Purpose);

        UPDATE dbo.Cases
        SET NextHearingDate = (SELECT MIN(HearingDate) FROM dbo.Hearings
                               WHERE CaseId = @CaseId AND UserId = @UserId AND IsDeleted = 0 AND Outcome = 0),
            UpdatedAt = SYSUTCDATETIME()
        WHERE CaseId = @CaseId AND UserId = @UserId;
    COMMIT;
END;
GO
