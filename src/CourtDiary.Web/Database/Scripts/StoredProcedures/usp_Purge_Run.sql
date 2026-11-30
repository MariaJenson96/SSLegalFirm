-- Nightly: hard-deletes rows soft-deleted more than @Days ago, expired OTPs and old logs.
CREATE OR ALTER PROCEDURE dbo.usp_Purge_Run
    @Days int = 30
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @Cutoff datetime2(0) = DATEADD(DAY, -@Days, SYSUTCDATETIME());
    DECLARE @Deleted int = 0;
    DECLARE @Cases TABLE (CaseId uniqueidentifier PRIMARY KEY);

    INSERT @Cases SELECT CaseId FROM dbo.Cases WHERE IsDeleted = 1 AND UpdatedAt < @Cutoff;

    BEGIN TRAN;
        DELETE dbo.Tasks WHERE (IsDeleted = 1 AND UpdatedAt < @Cutoff) OR CaseId IN (SELECT CaseId FROM @Cases);
        SET @Deleted += @@ROWCOUNT;
        DELETE dbo.Hearings WHERE (IsDeleted = 1 AND UpdatedAt < @Cutoff) OR CaseId IN (SELECT CaseId FROM @Cases);
        SET @Deleted += @@ROWCOUNT;
        DELETE dbo.CaseParties WHERE CaseId IN (SELECT CaseId FROM @Cases);
        SET @Deleted += @@ROWCOUNT;
        DELETE dbo.Cases WHERE CaseId IN (SELECT CaseId FROM @Cases);
        SET @Deleted += @@ROWCOUNT;
        DELETE dbo.Notes WHERE IsDeleted = 1 AND UpdatedAt < @Cutoff;
        SET @Deleted += @@ROWCOUNT;
        DELETE ct FROM dbo.Courts ct
        WHERE ct.IsDeleted = 1 AND NOT EXISTS (SELECT 1 FROM dbo.Cases c WHERE c.CourtId = ct.CourtId);
        SET @Deleted += @@ROWCOUNT;
    COMMIT;

    DELETE dbo.OtpCodes WHERE CreatedAt < DATEADD(DAY, -1, SYSUTCDATETIME());
    SET @Deleted += @@ROWCOUNT;
    DELETE dbo.NotificationLog WHERE CreatedAt < DATEADD(DAY, -90, SYSUTCDATETIME());
    SET @Deleted += @@ROWCOUNT;

    SELECT @Deleted AS RowsDeleted;
END;
GO
