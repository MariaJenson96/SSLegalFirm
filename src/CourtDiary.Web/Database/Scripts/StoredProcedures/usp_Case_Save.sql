-- Creates (@CaseId NULL) or updates a case with its parties (table-valued parameter).
-- On create, a next hearing date adds the first scheduled hearing.
CREATE OR ALTER PROCEDURE dbo.usp_Case_Save
    @UserId          uniqueidentifier,
    @CaseId          uniqueidentifier = NULL,
    @CourtId         uniqueidentifier,
    @CaseNumber      nvarchar(50),
    @CaseYear        smallint = NULL,
    @CNR             char(16) = NULL,
    @CaseType        nvarchar(50) = NULL,
    @JudgeName       nvarchar(100) = NULL,
    @Stage           nvarchar(100) = NULL,
    @FilingDate      date = NULL,
    @NextHearingDate date = NULL,
    @Parties         dbo.PartyList READONLY,
    @RowVersion      binary(8) = NULL,
    @SavedCaseId     uniqueidentifier OUTPUT,
    @RowsAffected    int OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    SET @CaseNumber = LTRIM(RTRIM(@CaseNumber));
    SET @CNR = NULLIF(UPPER(LTRIM(RTRIM(@CNR))), '');

    IF LEN(ISNULL(@CaseNumber, N'')) = 0
        THROW 50002, 'Enter the case number.', 1;
    IF @CNR IS NOT NULL AND (LEN(@CNR) <> 16 OR @CNR LIKE '%[^A-Z0-9]%')
        THROW 50002, 'CNR must be 16 letters and digits.', 1;
    IF NOT EXISTS (SELECT 1 FROM dbo.Courts WHERE CourtId = @CourtId AND IsDeleted = 0
                   AND (UserId IS NULL OR UserId = @UserId))
        THROW 50003, 'Choose a court.', 1;
    IF EXISTS (SELECT 1 FROM dbo.Cases
               WHERE UserId = @UserId AND IsDeleted = 0 AND CourtId = @CourtId
                 AND CaseNumber = @CaseNumber AND ISNULL(CaseYear, 0) = ISNULL(@CaseYear, 0)
                 AND (@CaseId IS NULL OR CaseId <> @CaseId))
        THROW 50002, 'A case with this number and year already exists in this court.', 1;
    IF EXISTS (SELECT 1 FROM @Parties WHERE LEN(LTRIM(RTRIM(Name))) = 0)
        THROW 50002, 'Every party needs a name.', 1;

    BEGIN TRAN;
    IF @CaseId IS NULL
    BEGIN
        DECLARE @New TABLE (CaseId uniqueidentifier);
        INSERT dbo.Cases (UserId, CourtId, CaseNumber, CaseYear, CNR, CaseType, JudgeName, Stage, FilingDate, NextHearingDate)
        OUTPUT inserted.CaseId INTO @New
        VALUES (@UserId, @CourtId, @CaseNumber, @CaseYear, @CNR, NULLIF(@CaseType, N''), NULLIF(@JudgeName, N''),
                NULLIF(@Stage, N''), @FilingDate, @NextHearingDate);
        SELECT @SavedCaseId = CaseId FROM @New;
        SET @RowsAffected = 1;

        IF @NextHearingDate IS NOT NULL
            INSERT dbo.Hearings (CaseId, UserId, HearingDate, Purpose)
            VALUES (@SavedCaseId, @UserId, @NextHearingDate, NULLIF(@Stage, N''));
    END
    ELSE
    BEGIN
        UPDATE dbo.Cases
        SET CourtId = @CourtId, CaseNumber = @CaseNumber, CaseYear = @CaseYear, CNR = @CNR,
            CaseType = NULLIF(@CaseType, N''), JudgeName = NULLIF(@JudgeName, N''), Stage = NULLIF(@Stage, N''),
            FilingDate = @FilingDate, UpdatedAt = SYSUTCDATETIME()
        WHERE CaseId = @CaseId AND UserId = @UserId AND IsDeleted = 0 AND RowVersion = @RowVersion;
        SET @RowsAffected = @@ROWCOUNT;
        SET @SavedCaseId = @CaseId;
        IF @RowsAffected = 0
        BEGIN
            ROLLBACK;
            RETURN;
        END;
        DELETE dbo.CaseParties WHERE CaseId = @CaseId AND UserId = @UserId;
    END;

    INSERT dbo.CaseParties (PartyId, CaseId, UserId, Role, Name, Phone, Side, SortOrder)
    SELECT COALESCE(PartyId, NEWID()), @SavedCaseId, @UserId, Role, LTRIM(RTRIM(Name)), NULLIF(Phone, ''), Side, SortOrder
    FROM @Parties;
    COMMIT;
END;
GO
