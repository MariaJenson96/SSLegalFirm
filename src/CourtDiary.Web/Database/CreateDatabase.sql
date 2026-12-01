-- Court Diary: creates the CourtDiary database with all tables, stored procedures and starter data.
-- How to run: open this file in SQL Server Management Studio (SSMS), connect to your server
--             (for LocalDB the server name is (localdb)\MSSQLLocalDB), and press Execute (F5).
-- Safe to run more than once.
-- This is all of Database/Scripts in one file. The app's own migrations do the same thing automatically.

-- Required for the filtered indexes (SSMS turns these on by default, sqlcmd does not).
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
GO

IF DB_ID(N'CourtDiary') IS NULL
    CREATE DATABASE CourtDiary;
GO
USE CourtDiary;
GO

IF OBJECT_ID(N'dbo.SchemaVersions', N'U') IS NULL
CREATE TABLE dbo.SchemaVersions (
    ScriptName nvarchar(255) NOT NULL CONSTRAINT PK_SchemaVersions PRIMARY KEY,
    AppliedAt  datetime2(0)  NOT NULL CONSTRAINT DF_SchemaVersions_AppliedAt DEFAULT SYSUTCDATETIME()
);
GO


-- ===== Migration 0001_CreateTables.sql =====
-- First version of the schema: all tables and indexes.
-- The IF OBJECT_ID checks keep this safe on databases created before migrations were added.

IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
CREATE TABLE dbo.Users (
    UserId          uniqueidentifier NOT NULL CONSTRAINT DF_Users_Id DEFAULT NEWSEQUENTIALID() CONSTRAINT PK_Users PRIMARY KEY,
    MobileNumber    varchar(15)      NOT NULL CONSTRAINT UQ_Users_Mobile UNIQUE,
    FullName        nvarchar(100)    NULL,
    Email           nvarchar(256)    NULL,
    EnrolmentNo     nvarchar(50)     NULL,
    PrimaryCourts   nvarchar(300)    NULL,
    ChamberAddress  nvarchar(400)    NULL,
    DigestTime      time(0)          NOT NULL CONSTRAINT DF_Users_DigestTime DEFAULT '08:00',
    EmailDigest     bit              NOT NULL CONSTRAINT DF_Users_EmailDigest DEFAULT 1,
    PushDigest      bit              NOT NULL CONSTRAINT DF_Users_PushDigest DEFAULT 1,
    EveningDigest   bit              NOT NULL CONSTRAINT DF_Users_EveningDigest DEFAULT 0,
    EveningTime     time(0)          NOT NULL CONSTRAINT DF_Users_EveningTime DEFAULT '19:00',
    AlertSound      varchar(20)      NOT NULL CONSTRAINT DF_Users_AlertSound DEFAULT 'chime',
    Role            tinyint          NOT NULL CONSTRAINT DF_Users_Role DEFAULT 1,   -- 1 Advocate, 9 Admin
    SecurityStamp   uniqueidentifier NOT NULL CONSTRAINT DF_Users_Stamp DEFAULT NEWID(),
    ConsentVersion  varchar(10)      NOT NULL,
    ConsentAt       datetime2(0)     NOT NULL,
    LastSignInAt    datetime2(0)     NULL,
    CreatedAt       datetime2(0)     NOT NULL CONSTRAINT DF_Users_CreatedAt DEFAULT SYSUTCDATETIME(),
    RowVersion      rowversion
);

GO

-- Keyed by mobile number: a first-time user has no UserId until the OTP is verified.
IF OBJECT_ID(N'dbo.OtpCodes', N'U') IS NULL
BEGIN
CREATE TABLE dbo.OtpCodes (
    OtpId        uniqueidentifier NOT NULL CONSTRAINT DF_Otp_Id DEFAULT NEWSEQUENTIALID() CONSTRAINT PK_OtpCodes PRIMARY KEY,
    MobileNumber varchar(15)      NOT NULL,
    Salt         varbinary(16)    NOT NULL,
    CodeHash     varbinary(32)    NOT NULL,          -- SHA-256(salt + code)
    ExpiresAt    datetime2(0)     NOT NULL,
    Attempts     tinyint          NOT NULL CONSTRAINT DF_Otp_Attempts DEFAULT 0,
    ConsumedAt   datetime2(0)     NULL,
    CreatedAt    datetime2(0)     NOT NULL CONSTRAINT DF_Otp_CreatedAt DEFAULT SYSUTCDATETIME()
);
CREATE INDEX IX_OtpCodes_Mobile ON dbo.OtpCodes (MobileNumber, CreatedAt DESC);
END

GO

IF OBJECT_ID(N'dbo.Courts', N'U') IS NULL
BEGIN
CREATE TABLE dbo.Courts (
    CourtId    uniqueidentifier NOT NULL CONSTRAINT DF_Courts_Id DEFAULT NEWSEQUENTIALID() CONSTRAINT PK_Courts PRIMARY KEY,
    UserId     uniqueidentifier NULL CONSTRAINT FK_Courts_Users REFERENCES dbo.Users(UserId),  -- NULL = system court list
    Name       nvarchar(150)    NOT NULL,
    CourtType  tinyint          NOT NULL,  -- 1 High Court, 2 District, 3 Sessions, 4 Civil, 5 Magistrate,
                                           -- 6 Family, 7 Consumer Commission, 8 Tribunal
    CourtLevel AS (CAST(CASE WHEN CourtType = 1 THEN 1                 -- High Court
                             WHEN CourtType BETWEEN 2 AND 6 THEN 2     -- District Court
                             ELSE 3 END AS tinyint)) PERSISTED,         -- Other
    District   nvarchar(100)    NULL,
    State      nvarchar(100)    NULL,
    IsDeleted  bit              NOT NULL CONSTRAINT DF_Courts_IsDeleted DEFAULT 0,
    CONSTRAINT CK_Courts_Type CHECK (CourtType BETWEEN 1 AND 8)
);
CREATE INDEX IX_Courts_Level ON dbo.Courts (CourtLevel) INCLUDE (Name);
CREATE INDEX IX_Courts_User ON dbo.Courts (UserId) INCLUDE (Name, CourtType) WHERE IsDeleted = 0;
END

GO

IF OBJECT_ID(N'dbo.Cases', N'U') IS NULL
BEGIN
CREATE TABLE dbo.Cases (
    CaseId          uniqueidentifier NOT NULL CONSTRAINT DF_Cases_Id DEFAULT NEWSEQUENTIALID() CONSTRAINT PK_Cases PRIMARY KEY,
    UserId          uniqueidentifier NOT NULL CONSTRAINT FK_Cases_Users REFERENCES dbo.Users(UserId),
    CourtId         uniqueidentifier NOT NULL CONSTRAINT FK_Cases_Courts REFERENCES dbo.Courts(CourtId),
    CaseNumber      nvarchar(50)     NOT NULL,
    CaseYear        smallint         NULL,
    CNR             char(16)         NULL,
    CaseType        nvarchar(50)     NULL,
    JudgeName       nvarchar(100)    NULL,
    Stage           nvarchar(100)    NULL,
    Status          tinyint          NOT NULL CONSTRAINT DF_Cases_Status DEFAULT 1,  -- 1 Active, 2 Disposed, 3 Archived
    FilingDate      date             NULL,
    DisposalDate    date             NULL,
    Outcome         nvarchar(200)    NULL,
    NextHearingDate date             NULL,
    Notes           nvarchar(max)    NULL,
    IsDeleted       bit              NOT NULL CONSTRAINT DF_Cases_IsDeleted DEFAULT 0,
    CreatedAt       datetime2(0)     NOT NULL CONSTRAINT DF_Cases_CreatedAt DEFAULT SYSUTCDATETIME(),
    UpdatedAt       datetime2(0)     NOT NULL CONSTRAINT DF_Cases_UpdatedAt DEFAULT SYSUTCDATETIME(),
    RowVersion      rowversion
);
CREATE INDEX IX_Cases_User_Next ON dbo.Cases (UserId, NextHearingDate) WHERE IsDeleted = 0;
CREATE INDEX IX_Cases_User_No   ON dbo.Cases (UserId, CaseNumber) INCLUDE (CNR, CourtId) WHERE IsDeleted = 0;
END

GO

IF OBJECT_ID(N'dbo.CaseParties', N'U') IS NULL
BEGIN
CREATE TABLE dbo.CaseParties (
    PartyId   uniqueidentifier NOT NULL CONSTRAINT DF_Parties_Id DEFAULT NEWSEQUENTIALID() CONSTRAINT PK_CaseParties PRIMARY KEY,
    CaseId    uniqueidentifier NOT NULL CONSTRAINT FK_Parties_Cases REFERENCES dbo.Cases(CaseId),
    UserId    uniqueidentifier NOT NULL,   -- copied from Cases
    Role      tinyint          NOT NULL,   -- 1 Client, 2 Opposite party, 3 Opposing counsel
    Name      nvarchar(150)    NOT NULL,
    Phone     varchar(15)      NULL,
    Side      tinyint          NULL,       -- 1 Petitioner, 2 Respondent
    SortOrder int              NOT NULL CONSTRAINT DF_Parties_Sort DEFAULT 0
);
CREATE INDEX IX_CaseParties_Case ON dbo.CaseParties (CaseId) INCLUDE (Role, Name);
CREATE INDEX IX_CaseParties_User_Name ON dbo.CaseParties (UserId, Name) INCLUDE (CaseId);
END

GO

IF OBJECT_ID(N'dbo.Hearings', N'U') IS NULL
BEGIN
CREATE TABLE dbo.Hearings (
    HearingId   uniqueidentifier NOT NULL CONSTRAINT DF_Hearings_Id DEFAULT NEWSEQUENTIALID() CONSTRAINT PK_Hearings PRIMARY KEY,
    CaseId      uniqueidentifier NOT NULL CONSTRAINT FK_Hearings_Cases REFERENCES dbo.Cases(CaseId),
    UserId      uniqueidentifier NOT NULL,   -- copied from Cases
    HearingDate date             NOT NULL,
    Purpose     nvarchar(100)    NULL,
    Proceedings nvarchar(2000)   NULL,
    Outcome     tinyint          NOT NULL CONSTRAINT DF_Hearings_Outcome DEFAULT 0, -- 0 Scheduled, 1 Held, 2 Adjourned, 3 Rescheduled, 4 Disposed
    IsDeleted   bit              NOT NULL CONSTRAINT DF_Hearings_IsDeleted DEFAULT 0,
    CreatedAt   datetime2(0)     NOT NULL CONSTRAINT DF_Hearings_CreatedAt DEFAULT SYSUTCDATETIME(),
    UpdatedAt   datetime2(0)     NOT NULL CONSTRAINT DF_Hearings_UpdatedAt DEFAULT SYSUTCDATETIME(),
    RowVersion  rowversion
);
CREATE INDEX IX_Hearings_User_Date ON dbo.Hearings (UserId, HearingDate) INCLUDE (CaseId, Outcome) WHERE IsDeleted = 0;
CREATE INDEX IX_Hearings_Case ON dbo.Hearings (CaseId, HearingDate DESC) WHERE IsDeleted = 0;
END

GO

IF OBJECT_ID(N'dbo.Tasks', N'U') IS NULL
BEGIN
CREATE TABLE dbo.Tasks (
    TaskId     uniqueidentifier  NOT NULL CONSTRAINT DF_Tasks_Id DEFAULT NEWSEQUENTIALID() CONSTRAINT PK_Tasks PRIMARY KEY,
    UserId     uniqueidentifier  NOT NULL CONSTRAINT FK_Tasks_Users REFERENCES dbo.Users(UserId),
    CaseId     uniqueidentifier  NULL CONSTRAINT FK_Tasks_Cases REFERENCES dbo.Cases(CaseId),
    Title      nvarchar(200)     NOT NULL,
    TaskType   tinyint           NOT NULL,  -- 1 Filing, 2 Bail application, 3 Client meeting, 9 Other
    DueAt      datetimeoffset(0) NOT NULL,
    Status     tinyint           NOT NULL CONSTRAINT DF_Tasks_Status DEFAULT 0, -- 0 Open, 1 Done
    RemindedAt datetimeoffset(0) NULL,
    IsDeleted  bit               NOT NULL CONSTRAINT DF_Tasks_IsDeleted DEFAULT 0,
    CreatedAt  datetime2(0)      NOT NULL CONSTRAINT DF_Tasks_CreatedAt DEFAULT SYSUTCDATETIME(),
    UpdatedAt  datetime2(0)      NOT NULL CONSTRAINT DF_Tasks_UpdatedAt DEFAULT SYSUTCDATETIME(),
    RowVersion rowversion
);
CREATE INDEX IX_Tasks_Due ON dbo.Tasks (DueAt) INCLUDE (UserId) WHERE Status = 0 AND RemindedAt IS NULL AND IsDeleted = 0;
CREATE INDEX IX_Tasks_User ON dbo.Tasks (UserId, DueAt) INCLUDE (Status, CaseId) WHERE IsDeleted = 0;
END

GO

IF OBJECT_ID(N'dbo.Notes', N'U') IS NULL
BEGIN
CREATE TABLE dbo.Notes (
    NoteId     uniqueidentifier NOT NULL CONSTRAINT DF_Notes_Id DEFAULT NEWSEQUENTIALID() CONSTRAINT PK_Notes PRIMARY KEY,
    UserId     uniqueidentifier NOT NULL CONSTRAINT FK_Notes_Users REFERENCES dbo.Users(UserId),
    Body       nvarchar(max)    NOT NULL CONSTRAINT CK_Notes_Length CHECK (LEN(Body) BETWEEN 1 AND 10000),
    IsDeleted  bit              NOT NULL CONSTRAINT DF_Notes_IsDeleted DEFAULT 0,
    CreatedAt  datetime2(0)     NOT NULL CONSTRAINT DF_Notes_CreatedAt DEFAULT SYSUTCDATETIME(),
    UpdatedAt  datetime2(0)     NOT NULL CONSTRAINT DF_Notes_UpdatedAt DEFAULT SYSUTCDATETIME(),
    RowVersion rowversion
);
CREATE INDEX IX_Notes_User ON dbo.Notes (UserId, UpdatedAt DESC) WHERE IsDeleted = 0;
END

GO

IF OBJECT_ID(N'dbo.PushSubscriptions', N'U') IS NULL
BEGIN
CREATE TABLE dbo.PushSubscriptions (
    SubscriptionId uniqueidentifier NOT NULL CONSTRAINT DF_Push_Id DEFAULT NEWSEQUENTIALID() CONSTRAINT PK_PushSubscriptions PRIMARY KEY,
    UserId         uniqueidentifier NOT NULL CONSTRAINT FK_Push_Users REFERENCES dbo.Users(UserId),
    Endpoint       nvarchar(800)    NOT NULL,
    P256dh         varchar(200)     NOT NULL,
    Auth           varchar(100)     NOT NULL,
    UserAgent      nvarchar(300)    NULL,
    CreatedAt      datetime2(0)     NOT NULL CONSTRAINT DF_Push_CreatedAt DEFAULT SYSUTCDATETIME()
);
CREATE UNIQUE INDEX UX_Push_Endpoint ON dbo.PushSubscriptions (Endpoint);
CREATE INDEX IX_Push_User ON dbo.PushSubscriptions (UserId);
END

GO

IF OBJECT_ID(N'dbo.NotificationLog', N'U') IS NULL
BEGIN
CREATE TABLE dbo.NotificationLog (
    LogId     bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_NotificationLog PRIMARY KEY,
    UserId    uniqueidentifier     NOT NULL,
    Kind      tinyint              NOT NULL,  -- 1 Morning digest, 2 Evening digest, 3 Task reminder
    ForDate   date                 NOT NULL,
    Channel   tinyint              NOT NULL,  -- 0 None, 1 Email, 2 Push, 3 Email + push
    Status    tinyint              NOT NULL,  -- 1 Sent, 2 Failed, 3 Nothing to send
    Detail    nvarchar(400)        NULL,
    CreatedAt datetime2(0)         NOT NULL CONSTRAINT DF_NotifLog_CreatedAt DEFAULT SYSUTCDATETIME()
);
CREATE INDEX IX_NotificationLog_User_Kind ON dbo.NotificationLog (UserId, Kind, ForDate);
END

GO

IF OBJECT_ID(N'dbo.AuditLog', N'U') IS NULL
BEGIN
CREATE TABLE dbo.AuditLog (
    AuditId   bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_AuditLog PRIMARY KEY,
    UserId    uniqueidentifier     NULL,
    Action    varchar(50)          NOT NULL,   -- SignIn, Export, BulkShift, AccountDelete, SignOutEverywhere
    Detail    nvarchar(400)        NULL,
    CreatedAt datetime2(0)         NOT NULL CONSTRAINT DF_Audit_CreatedAt DEFAULT SYSUTCDATETIME()
);
CREATE INDEX IX_AuditLog_User ON dbo.AuditLog (UserId, CreatedAt DESC);
END

GO

IF NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE ScriptName = N'0001_CreateTables.sql')
    INSERT dbo.SchemaVersions (ScriptName) VALUES (N'0001_CreateTables.sql');
GO


-- ===== Migration 0002_CreatePartyListType.sql =====
-- Table-valued parameter used by usp_Case_Save
IF TYPE_ID(N'dbo.PartyList') IS NULL
CREATE TYPE dbo.PartyList AS TABLE (
    PartyId uniqueidentifier NULL,
    Role    tinyint          NOT NULL,  -- 1 Client, 2 Opposite party, 3 Opposing counsel
    Name    nvarchar(150)    NOT NULL,
    Phone   varchar(15)      NULL,
    Side    tinyint          NULL,      -- 1 Petitioner, 2 Respondent
    SortOrder int            NOT NULL DEFAULT 0
);

GO

IF NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE ScriptName = N'0002_CreatePartyListType.sql')
    INSERT dbo.SchemaVersions (ScriptName) VALUES (N'0002_CreatePartyListType.sql');
GO


-- ===== Migration 0003_SeedSystemCourts.sql =====
-- System court list (UserId NULL). Users add their own custom courts on top.
MERGE dbo.Courts AS t
USING (VALUES
    (N'Madras High Court',                         1, N'Chennai',     N'Tamil Nadu'),
    (N'Madras High Court, Madurai Bench',          1, N'Madurai',     N'Tamil Nadu'),
    (N'Bombay High Court',                         1, N'Mumbai',      N'Maharashtra'),
    (N'Delhi High Court',                          1, N'New Delhi',   N'Delhi'),
    (N'Karnataka High Court',                      1, N'Bengaluru',   N'Karnataka'),
    (N'Kerala High Court',                         1, N'Ernakulam',   N'Kerala'),
    (N'Principal District Court, Chennai',         2, N'Chennai',     N'Tamil Nadu'),
    (N'Principal District Court, Madurai',         2, N'Madurai',     N'Tamil Nadu'),
    (N'Principal District Court, Coimbatore',      2, N'Coimbatore',  N'Tamil Nadu'),
    (N'Principal Sessions Court, Chennai',         3, N'Chennai',     N'Tamil Nadu'),
    (N'City Civil Court, Chennai',                 4, N'Chennai',     N'Tamil Nadu'),
    (N'Chief Metropolitan Magistrate Court, Egmore', 5, N'Chennai',   N'Tamil Nadu'),
    (N'Family Court, Chennai',                     6, N'Chennai',     N'Tamil Nadu'),
    (N'District Consumer Commission, Chennai (North)', 7, N'Chennai', N'Tamil Nadu'),
    (N'National Company Law Tribunal, Chennai',    8, N'Chennai',     N'Tamil Nadu'),
    (N'Debts Recovery Tribunal, Chennai',          8, N'Chennai',     N'Tamil Nadu')
) AS s (Name, CourtType, District, State)
ON t.UserId IS NULL AND t.Name = s.Name
WHEN NOT MATCHED THEN
    INSERT (UserId, Name, CourtType, District, State) VALUES (NULL, s.Name, s.CourtType, s.District, s.State);
GO

IF NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE ScriptName = N'0003_SeedSystemCourts.sql')
    INSERT dbo.SchemaVersions (ScriptName) VALUES (N'0003_SeedSystemCourts.sql');
GO


-- ===== Migration 0004_RemovePushNotifications.sql =====
-- Web push notifications were removed from the app. Drop what they used.
-- Each step checks first, so this is safe on any database.

DROP PROCEDURE IF EXISTS dbo.usp_PushSubscription_Upsert;
DROP PROCEDURE IF EXISTS dbo.usp_PushSubscription_Delete;
DROP PROCEDURE IF EXISTS dbo.usp_PushSubscription_ListByUser;
GO

DROP TABLE IF EXISTS dbo.PushSubscriptions;
GO

-- Users.PushDigest ("push the daily list") is no longer used.
IF OBJECT_ID(N'dbo.DF_Users_PushDigest', N'D') IS NOT NULL
    ALTER TABLE dbo.Users DROP CONSTRAINT DF_Users_PushDigest;
GO

IF COL_LENGTH(N'dbo.Users', N'PushDigest') IS NOT NULL
    ALTER TABLE dbo.Users DROP COLUMN PushDigest;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE ScriptName = N'0004_RemovePushNotifications.sql')
    INSERT dbo.SchemaVersions (ScriptName) VALUES (N'0004_RemovePushNotifications.sql');
GO


-- ===== Stored procedures =====


-- usp_Admin_SetRole.sql
CREATE OR ALTER PROCEDURE dbo.usp_Admin_SetRole
    @UserId uniqueidentifier,
    @Role   tinyint
AS
BEGIN
    SET NOCOUNT ON;
    IF @Role NOT IN (1, 9) THROW 50015, 'Unknown role.', 1;
    UPDATE dbo.Users SET Role = @Role, SecurityStamp = NEWID() WHERE UserId = @UserId;
    IF @@ROWCOUNT = 0 THROW 50015, 'Account not found.', 1;
END;
GO


-- usp_Admin_Stats.sql
CREATE OR ALTER PROCEDURE dbo.usp_Admin_Stats
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Today date = CAST(SYSDATETIMEOFFSET() AT TIME ZONE 'India Standard Time' AS date);
    SELECT
        (SELECT COUNT(*) FROM dbo.Users) AS TotalUsers,
        (SELECT COUNT(*) FROM dbo.Users WHERE CreatedAt >= DATEADD(DAY, -7, SYSUTCDATETIME())) AS NewUsers7d,
        (SELECT COUNT(*) FROM dbo.Users WHERE LastSignInAt >= DATEADD(DAY, -30, SYSUTCDATETIME())) AS ActiveUsers30d,
        (SELECT COUNT(*) FROM dbo.Cases WHERE IsDeleted = 0) AS TotalCases,
        (SELECT COUNT(*) FROM dbo.Hearings WHERE IsDeleted = 0 AND HearingDate = @Today AND Outcome <> 3) AS HearingsToday,
        (SELECT COUNT(*) FROM dbo.Notes WHERE IsDeleted = 0) AS TotalNotes;
END;
GO


-- usp_Admin_UserLookup.sql
-- Support lookup by mobile number (any part) or name.
CREATE OR ALTER PROCEDURE dbo.usp_Admin_UserLookup
    @Term nvarchar(100)
AS
BEGIN
    SET NOCOUNT ON;
    SET @Term = NULLIF(LTRIM(RTRIM(@Term)), N'');
    IF @Term IS NULL RETURN;
    SELECT TOP (50) u.UserId, u.MobileNumber, u.FullName, u.Email, u.EnrolmentNo, u.Role, u.CreatedAt, u.LastSignInAt,
           (SELECT COUNT(*) FROM dbo.Cases c WHERE c.UserId = u.UserId AND c.IsDeleted = 0) AS CaseCount
    FROM dbo.Users u
    WHERE u.MobileNumber LIKE N'%' + @Term + N'%' OR u.FullName LIKE N'%' + @Term + N'%' OR u.Email LIKE @Term + N'%'
    ORDER BY u.CreatedAt DESC;
END;
GO


-- usp_Calendar_MonthCounts.sql
CREATE OR ALTER PROCEDURE dbo.usp_Calendar_MonthCounts
    @UserId     uniqueidentifier,
    @MonthStart date
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @From date = DATEFROMPARTS(YEAR(@MonthStart), MONTH(@MonthStart), 1);
    DECLARE @To date = DATEADD(MONTH, 1, @From);
    SELECT h.HearingDate, COUNT(*) AS HearingCount,
           SUM(CASE WHEN h.Outcome = 0 THEN 1 ELSE 0 END) AS OpenCount
    FROM dbo.Hearings h
    JOIN dbo.Cases c ON c.CaseId = h.CaseId AND c.IsDeleted = 0 AND c.Status <> 3
    WHERE h.UserId = @UserId AND h.IsDeleted = 0 AND h.Outcome <> 3
      AND h.HearingDate >= @From AND h.HearingDate < @To
    GROUP BY h.HearingDate
    ORDER BY h.HearingDate;
END;
GO


-- usp_Case_Archive.sql
-- Archive (@Archive = 1) or restore a case.
CREATE OR ALTER PROCEDURE dbo.usp_Case_Archive
    @UserId       uniqueidentifier,
    @CaseId       uniqueidentifier,
    @Archive      bit,
    @RowVersion   binary(8),
    @RowsAffected int OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.Cases
    SET Status = CASE WHEN @Archive = 1 THEN 3 WHEN DisposalDate IS NOT NULL THEN 2 ELSE 1 END,
        UpdatedAt = SYSUTCDATETIME()
    WHERE CaseId = @CaseId AND UserId = @UserId AND IsDeleted = 0 AND RowVersion = @RowVersion;
    SET @RowsAffected = @@ROWCOUNT;
END;
GO


-- usp_Case_Dispose.sql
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


-- usp_Case_Get.sql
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


-- usp_Case_List.sql
-- Cases page: search (case number, CNR, client or any party, court) + filters + paging.
-- @View: 0 All (not archived), 1 Upcoming, 2 Decided, 3 Past, 4 Date awaited, 5 Archived
CREATE OR ALTER PROCEDURE dbo.usp_Case_List
    @UserId   uniqueidentifier,
    @View     tinyint = 0,
    @Search   nvarchar(100) = NULL,
    @CourtId  uniqueidentifier = NULL,
    @CaseType nvarchar(50) = NULL,
    @Page     int = 1,
    @PageSize int = 25
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Today date = CAST(SYSDATETIMEOFFSET() AT TIME ZONE 'India Standard Time' AS date);
    SET @Search = NULLIF(LTRIM(RTRIM(@Search)), N'');
    SET @CaseType = NULLIF(LTRIM(RTRIM(@CaseType)), N'');
    IF @Page < 1 SET @Page = 1;
    IF @PageSize NOT BETWEEN 1 AND 200 SET @PageSize = 25;

    SELECT c.CaseId, c.CaseNumber, c.CaseYear, c.CNR, c.CaseType, c.Stage, c.Status, c.NextHearingDate,
           ct.Name AS CourtName, ct.CourtLevel,
           (SELECT TOP (1) p.Name FROM dbo.CaseParties p
             WHERE p.CaseId = c.CaseId AND p.Role = 1 ORDER BY p.SortOrder) AS ClientName,
           (SELECT TOP (1) p.Name FROM dbo.CaseParties p
             WHERE p.CaseId = c.CaseId AND p.Role = 2 ORDER BY p.SortOrder) AS OppositeParty,
           COUNT(*) OVER () AS TotalRows
    FROM dbo.Cases c
    JOIN dbo.Courts ct ON ct.CourtId = c.CourtId
    WHERE c.UserId = @UserId
      AND c.IsDeleted = 0
      AND (@View <> 0 OR c.Status IN (1, 2))
      AND (@View <> 1 OR (c.Status = 1 AND c.NextHearingDate >= @Today))
      AND (@View <> 2 OR c.Status = 2)
      AND (@View <> 3 OR (c.Status = 1 AND c.NextHearingDate < @Today))
      AND (@View <> 4 OR (c.Status = 1 AND c.NextHearingDate IS NULL))
      AND (@View <> 5 OR c.Status = 3)
      AND (@CourtId IS NULL OR c.CourtId = @CourtId)
      AND (@CaseType IS NULL OR c.CaseType = @CaseType)
      AND (@Search IS NULL
           OR c.CaseNumber LIKE @Search + N'%'
           OR c.CNR = @Search
           OR ct.Name LIKE N'%' + @Search + N'%'
           OR EXISTS (SELECT 1 FROM dbo.CaseParties p
                      WHERE p.CaseId = c.CaseId AND p.Name LIKE N'%' + @Search + N'%'))
    ORDER BY CASE WHEN @View = 1 THEN c.NextHearingDate END ASC,
             CASE WHEN @View = 2 THEN c.DisposalDate END DESC,
             c.NextHearingDate DESC, c.UpdatedAt DESC
    OFFSET (@Page - 1) * @PageSize ROWS FETCH NEXT @PageSize ROWS ONLY
    OPTION (RECOMPILE);
END;
GO


-- usp_Case_ListByCourtLevel.sql
-- Court Diary menu: High Court (1) or District Court (2) view of the signed-in user's cases.
CREATE OR ALTER PROCEDURE dbo.usp_Case_ListByCourtLevel
    @UserId     uniqueidentifier,
    @CourtLevel tinyint,          -- 1 High Court, 2 District Court
    @View       tinyint = 1,      -- 1 Upcoming, 2 Decided, 3 Past
    @Search     nvarchar(50) = NULL,
    @Page       int = 1,
    @PageSize   int = 50
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Today date = CAST(SYSDATETIMEOFFSET() AT TIME ZONE 'India Standard Time' AS date);
    SET @Search = NULLIF(LTRIM(RTRIM(@Search)), N'');
    IF @Page < 1 SET @Page = 1;
    IF @PageSize NOT BETWEEN 1 AND 200 SET @PageSize = 50;

    SELECT c.CaseId, c.CaseNumber, c.CaseYear, c.CNR, c.CaseType, c.Stage, c.Status, c.NextHearingDate,
           ct.Name AS CourtName, ct.CourtLevel,
           (SELECT TOP (1) p.Name FROM dbo.CaseParties p
             WHERE p.CaseId = c.CaseId AND p.Role = 1 ORDER BY p.SortOrder) AS ClientName,
           (SELECT TOP (1) p.Name FROM dbo.CaseParties p
             WHERE p.CaseId = c.CaseId AND p.Role = 2 ORDER BY p.SortOrder) AS OppositeParty,
           COUNT(*) OVER () AS TotalRows
    FROM dbo.Cases c
    JOIN dbo.Courts ct ON ct.CourtId = c.CourtId
    WHERE c.UserId = @UserId
      AND c.IsDeleted = 0
      AND ct.CourtLevel = @CourtLevel
      AND (@View <> 1 OR (c.Status = 1 AND c.NextHearingDate >= @Today))
      AND (@View <> 2 OR c.Status = 2)
      AND (@View <> 3 OR (c.Status = 1 AND c.NextHearingDate < @Today))
      AND (@Search IS NULL OR c.CaseNumber LIKE @Search + N'%' OR c.CNR = @Search)
    ORDER BY CASE WHEN @View = 1 THEN c.NextHearingDate END ASC,
             c.NextHearingDate DESC
    OFFSET (@Page - 1) * @PageSize ROWS FETCH NEXT @PageSize ROWS ONLY
    OPTION (RECOMPILE);
END;
GO


-- usp_Case_Save.sql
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


-- usp_Case_SoftDelete.sql
CREATE OR ALTER PROCEDURE dbo.usp_Case_SoftDelete
    @UserId uniqueidentifier,
    @CaseId uniqueidentifier
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRAN;
        UPDATE dbo.Cases SET IsDeleted = 1, UpdatedAt = SYSUTCDATETIME()
        WHERE CaseId = @CaseId AND UserId = @UserId AND IsDeleted = 0;
        IF @@ROWCOUNT = 0
            THROW 50005, 'Case not found.', 1;
        UPDATE dbo.Hearings SET IsDeleted = 1, UpdatedAt = SYSUTCDATETIME()
        WHERE CaseId = @CaseId AND UserId = @UserId AND IsDeleted = 0;
        UPDATE dbo.Tasks SET IsDeleted = 1, UpdatedAt = SYSUTCDATETIME()
        WHERE CaseId = @CaseId AND UserId = @UserId AND IsDeleted = 0;
    COMMIT;
END;
GO


-- usp_Case_UpdateNotes.sql
CREATE OR ALTER PROCEDURE dbo.usp_Case_UpdateNotes
    @UserId       uniqueidentifier,
    @CaseId       uniqueidentifier,
    @Notes        nvarchar(max),
    @RowVersion   binary(8),
    @RowsAffected int OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    IF LEN(ISNULL(@Notes, N'')) > 20000
        THROW 50002, 'Case notes can be up to 20,000 characters.', 1;
    UPDATE dbo.Cases
    SET Notes = NULLIF(@Notes, N''), UpdatedAt = SYSUTCDATETIME()
    WHERE CaseId = @CaseId AND UserId = @UserId AND IsDeleted = 0 AND RowVersion = @RowVersion;
    SET @RowsAffected = @@ROWCOUNT;
END;
GO


-- usp_Court_Create.sql
-- @UserId NULL with @IsSystem = 1 creates a system court (admin court master).
CREATE OR ALTER PROCEDURE dbo.usp_Court_Create
    @UserId    uniqueidentifier = NULL,
    @IsSystem  bit = 0,
    @Name      nvarchar(150),
    @CourtType tinyint,
    @District  nvarchar(100) = NULL,
    @State     nvarchar(100) = NULL,
    @CourtId   uniqueidentifier OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    IF @CourtType NOT BETWEEN 1 AND 8
        THROW 50003, 'Choose a court type.', 1;
    IF LEN(LTRIM(RTRIM(ISNULL(@Name, N'')))) = 0
        THROW 50003, 'Enter the court name.', 1;

    DECLARE @Owner uniqueidentifier = CASE WHEN @IsSystem = 1 THEN NULL ELSE @UserId END;
    IF @IsSystem = 0 AND @UserId IS NULL
        THROW 50003, 'A custom court needs an owner.', 1;

    DECLARE @New TABLE (CourtId uniqueidentifier);
    INSERT dbo.Courts (UserId, Name, CourtType, District, State)
    OUTPUT inserted.CourtId INTO @New
    VALUES (@Owner, LTRIM(RTRIM(@Name)), @CourtType, NULLIF(@District, N''), NULLIF(@State, N''));
    SELECT @CourtId = CourtId FROM @New;
END;
GO


-- usp_Court_List.sql
-- System courts plus the user's own custom courts.
CREATE OR ALTER PROCEDURE dbo.usp_Court_List
    @UserId uniqueidentifier = NULL,
    @SystemOnly bit = 0
AS
BEGIN
    SET NOCOUNT ON;
    SELECT CourtId, UserId, Name, CourtType, CourtLevel, District, State
    FROM dbo.Courts
    WHERE IsDeleted = 0
      AND (UserId IS NULL OR (@SystemOnly = 0 AND UserId = @UserId))
    ORDER BY CourtLevel, Name;
END;
GO


-- usp_Court_SoftDelete.sql
-- Admin removes a system court, or a user removes one of their own custom courts.
CREATE OR ALTER PROCEDURE dbo.usp_Court_SoftDelete
    @UserId   uniqueidentifier = NULL,
    @IsSystem bit = 0,
    @CourtId  uniqueidentifier
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.Courts SET IsDeleted = 1
    WHERE CourtId = @CourtId
      AND ((@IsSystem = 1 AND UserId IS NULL) OR (@IsSystem = 0 AND UserId = @UserId));
    IF @@ROWCOUNT = 0
        THROW 50003, 'Court not found.', 1;
END;
GO


-- usp_Digest_ItemsForUser.sql
-- Two result sets: the day's hearings and the day's open tasks.
CREATE OR ALTER PROCEDURE dbo.usp_Digest_ItemsForUser
    @UserId  uniqueidentifier,
    @ForDate date
AS
BEGIN
    SET NOCOUNT ON;
    EXEC dbo.usp_Hearing_ListByDate @UserId = @UserId, @HearingDate = @ForDate;

    SELECT t.TaskId, t.CaseId, c.CaseNumber, t.Title, t.TaskType, t.DueAt, t.Status, t.RowVersion
    FROM dbo.Tasks t
    LEFT JOIN dbo.Cases c ON c.CaseId = t.CaseId AND c.IsDeleted = 0
    WHERE t.UserId = @UserId AND t.IsDeleted = 0 AND t.Status = 0
      AND CAST(t.DueAt AT TIME ZONE 'India Standard Time' AS date) = @ForDate
    ORDER BY t.DueAt;
END;
GO


-- usp_Digest_UsersDue.sql
-- Users whose digest time falls in [@FromTime, @ToTime] today and who have not had this digest yet.
-- @Kind: 1 Morning daily list, 2 Evening "tomorrow's list"
CREATE OR ALTER PROCEDURE dbo.usp_Digest_UsersDue
    @Kind     tinyint,
    @ForDate  date,
    @FromTime time(0),
    @ToTime   time(0)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT u.UserId, u.FullName, u.Email
    FROM dbo.Users u
    WHERE u.EmailDigest = 1
      AND ((@Kind = 1 AND u.DigestTime BETWEEN @FromTime AND @ToTime)
        OR (@Kind = 2 AND u.EveningDigest = 1 AND u.EveningTime BETWEEN @FromTime AND @ToTime))
      AND NOT EXISTS (SELECT 1 FROM dbo.NotificationLog l
                      WHERE l.UserId = u.UserId AND l.Kind = @Kind AND l.ForDate = @ForDate);
END;
GO


-- usp_Export_Cases.sql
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


-- usp_Health_Check.sql
-- /health endpoint: proves the app can reach the database and execute procedures.
CREATE OR ALTER PROCEDURE dbo.usp_Health_Check
AS
BEGIN
    SET NOCOUNT ON;
    SELECT 1;
END;
GO


-- usp_Hearing_BulkShift.sql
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


-- usp_Hearing_ListByDate.sql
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


-- usp_Hearing_ListPending.sql
-- Pending matters: past dates with no proceedings entered.
CREATE OR ALTER PROCEDURE dbo.usp_Hearing_ListPending
    @UserId uniqueidentifier
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Today date = CAST(SYSDATETIMEOFFSET() AT TIME ZONE 'India Standard Time' AS date);
    SELECT h.HearingId, h.CaseId, h.HearingDate, c.CaseNumber, c.CaseYear, ct.CourtId, ct.Name AS CourtName,
           (SELECT TOP (1) p.Name FROM dbo.CaseParties p WHERE p.CaseId = c.CaseId AND p.Role = 1 ORDER BY p.SortOrder) AS ClientName,
           (SELECT TOP (1) p.Name FROM dbo.CaseParties p WHERE p.CaseId = c.CaseId AND p.Role = 2 ORDER BY p.SortOrder) AS OppositeParty,
           c.Stage, h.Purpose, c.JudgeName, h.Outcome, h.Proceedings, h.RowVersion
    FROM dbo.Hearings h
    JOIN dbo.Cases c   ON c.CaseId = h.CaseId AND c.IsDeleted = 0 AND c.Status = 1
    JOIN dbo.Courts ct ON ct.CourtId = c.CourtId
    WHERE h.UserId = @UserId AND h.HearingDate < @Today AND h.IsDeleted = 0 AND h.Outcome = 0
    ORDER BY h.HearingDate, ct.Name, c.CaseNumber;
END;
GO


-- usp_Hearing_RecordProceedings.sql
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


-- usp_Hearing_Reschedule.sql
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


-- usp_Hearing_Schedule.sql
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


-- usp_Note_Get.sql
CREATE OR ALTER PROCEDURE dbo.usp_Note_Get
    @UserId uniqueidentifier,
    @NoteId uniqueidentifier
AS
BEGIN
    SET NOCOUNT ON;
    SELECT NoteId, Body, CreatedAt, UpdatedAt, RowVersion
    FROM dbo.Notes
    WHERE NoteId = @NoteId AND UserId = @UserId AND IsDeleted = 0;
END;
GO


-- usp_Note_List.sql
-- Notes popup list: newest first, first 200 characters for the preview.
CREATE OR ALTER PROCEDURE dbo.usp_Note_List
    @UserId uniqueidentifier
AS
BEGIN
    SET NOCOUNT ON;
    SELECT NoteId, LEFT(Body, 200) AS Preview, LEN(Body) AS BodyLength, CreatedAt, UpdatedAt
    FROM dbo.Notes
    WHERE UserId = @UserId AND IsDeleted = 0
    ORDER BY UpdatedAt DESC, CreatedAt DESC;
END;
GO


-- usp_Note_Save.sql
-- Inserts when @NoteId is NULL, otherwise updates with the RowVersion concurrency check.
CREATE OR ALTER PROCEDURE dbo.usp_Note_Save
    @UserId       uniqueidentifier,
    @NoteId       uniqueidentifier = NULL,
    @Body         nvarchar(max),
    @RowVersion   binary(8) = NULL,
    @SavedNoteId  uniqueidentifier OUTPUT,
    @RowsAffected int OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    IF LEN(ISNULL(@Body, N'')) = 0 OR LEN(@Body) > 10000
        THROW 50008, 'A note must be 1 to 10,000 characters.', 1;

    IF @NoteId IS NULL
    BEGIN
        DECLARE @New TABLE (NoteId uniqueidentifier);
        INSERT dbo.Notes (UserId, Body) OUTPUT inserted.NoteId INTO @New VALUES (@UserId, @Body);
        SELECT @SavedNoteId = NoteId FROM @New;
        SET @RowsAffected = 1;
    END
    ELSE
    BEGIN
        UPDATE dbo.Notes SET Body = @Body, UpdatedAt = SYSUTCDATETIME()
        WHERE NoteId = @NoteId AND UserId = @UserId AND IsDeleted = 0 AND RowVersion = @RowVersion;
        SET @RowsAffected = @@ROWCOUNT;
        SET @SavedNoteId = @NoteId;
    END;
END;
GO


-- usp_Note_SoftDelete.sql
CREATE OR ALTER PROCEDURE dbo.usp_Note_SoftDelete
    @UserId uniqueidentifier,
    @NoteId uniqueidentifier
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.Notes SET IsDeleted = 1, UpdatedAt = SYSUTCDATETIME()
    WHERE NoteId = @NoteId AND UserId = @UserId AND IsDeleted = 0;
    IF @@ROWCOUNT = 0
        THROW 50007, 'Note not found.', 1;
END;
GO


-- usp_NotificationLog_Add.sql
CREATE OR ALTER PROCEDURE dbo.usp_NotificationLog_Add
    @UserId  uniqueidentifier,
    @Kind    tinyint,
    @ForDate date,
    @Channel tinyint,
    @Status  tinyint,
    @Detail  nvarchar(400) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    INSERT dbo.NotificationLog (UserId, Kind, ForDate, Channel, Status, Detail)
    VALUES (@UserId, @Kind, @ForDate, @Channel, @Status, @Detail);
END;
GO


-- usp_Otp_Create.sql
-- Stores a salted SHA-256 hash of a 6-digit code, valid for @ValidMinutes.
-- Rate limit: @MaxPerHour codes per number per hour. Returns IsNewUser so the verify page knows to ask for consent.
CREATE OR ALTER PROCEDURE dbo.usp_Otp_Create
    @MobileNumber varchar(15),
    @Code         varchar(6),
    @ValidMinutes int = 5,
    @MaxPerHour   int = 5
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @Now datetime2(0) = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM dbo.OtpCodes
               WHERE MobileNumber = @MobileNumber AND Attempts >= 5
                 AND CreatedAt > DATEADD(MINUTE, -15, @Now))
        THROW 50011, 'Too many wrong codes. Try again in 15 minutes.', 1;

    IF (SELECT COUNT(*) FROM dbo.OtpCodes
        WHERE MobileNumber = @MobileNumber AND CreatedAt > DATEADD(HOUR, -1, @Now)) >= @MaxPerHour
        THROW 50010, 'Too many codes requested. Try again in an hour.', 1;

    DECLARE @Salt varbinary(16) = CRYPT_GEN_RANDOM(16);

    BEGIN TRAN;
        -- Only the newest code is valid.
        UPDATE dbo.OtpCodes SET ConsumedAt = @Now
        WHERE MobileNumber = @MobileNumber AND ConsumedAt IS NULL;

        INSERT dbo.OtpCodes (MobileNumber, Salt, CodeHash, ExpiresAt)
        VALUES (@MobileNumber, @Salt,
                HASHBYTES('SHA2_256', @Salt + CAST(@Code AS varbinary(6))),
                DATEADD(MINUTE, @ValidMinutes, @Now));
    COMMIT;

    SELECT CAST(CASE WHEN EXISTS (SELECT 1 FROM dbo.Users WHERE MobileNumber = @MobileNumber)
                     THEN 0 ELSE 1 END AS bit) AS IsNewUser;
END;
GO


-- usp_Otp_Verify.sql
-- Checks hash, expiry and attempts (max 5). Creates the user on first sign-in (consent required).
-- Returns the signed-in user's claims row.
CREATE OR ALTER PROCEDURE dbo.usp_Otp_Verify
    @MobileNumber   varchar(15),
    @Code           varchar(6),
    @ConsentVersion varchar(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @Now datetime2(0) = SYSUTCDATETIME();
    DECLARE @OtpId uniqueidentifier, @Salt varbinary(16), @Hash varbinary(32),
            @ExpiresAt datetime2(0), @Attempts tinyint;

    SELECT TOP (1) @OtpId = OtpId, @Salt = Salt, @Hash = CodeHash, @ExpiresAt = ExpiresAt, @Attempts = Attempts
    FROM dbo.OtpCodes
    WHERE MobileNumber = @MobileNumber AND ConsumedAt IS NULL
    ORDER BY CreatedAt DESC;

    IF @OtpId IS NULL OR @ExpiresAt < @Now
        THROW 50013, 'The code has expired. Request a new one.', 1;

    IF @Attempts >= 5
        THROW 50011, 'Too many wrong codes. Try again in 15 minutes.', 1;

    IF HASHBYTES('SHA2_256', @Salt + CAST(@Code AS varbinary(6))) <> @Hash
    BEGIN
        UPDATE dbo.OtpCodes SET Attempts = Attempts + 1 WHERE OtpId = @OtpId;
        IF @Attempts + 1 >= 5
            THROW 50011, 'Too many wrong codes. Try again in 15 minutes.', 1;
        THROW 50012, 'That code is not correct.', 1;
    END;

    DECLARE @UserId uniqueidentifier = (SELECT UserId FROM dbo.Users WHERE MobileNumber = @MobileNumber);

    IF @UserId IS NULL AND @ConsentVersion IS NULL
        THROW 50014, 'Please accept the privacy notice to create your account.', 1;

    BEGIN TRAN;
        UPDATE dbo.OtpCodes SET ConsumedAt = @Now WHERE OtpId = @OtpId;

        IF @UserId IS NULL
        BEGIN
            DECLARE @New TABLE (UserId uniqueidentifier);
            INSERT dbo.Users (MobileNumber, ConsentVersion, ConsentAt)
            OUTPUT inserted.UserId INTO @New
            VALUES (@MobileNumber, @ConsentVersion, @Now);
            SELECT @UserId = UserId FROM @New;
        END;

        UPDATE dbo.Users SET LastSignInAt = @Now WHERE UserId = @UserId;
        INSERT dbo.AuditLog (UserId, Action) VALUES (@UserId, 'SignIn');
    COMMIT;

    SELECT UserId, MobileNumber, FullName, Role, SecurityStamp
    FROM dbo.Users WHERE UserId = @UserId;
END;
GO


-- usp_Purge_Run.sql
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


-- usp_Task_Complete.sql
CREATE OR ALTER PROCEDURE dbo.usp_Task_Complete
    @UserId uniqueidentifier,
    @TaskId uniqueidentifier,
    @Done   bit = 1
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.Tasks SET Status = CASE WHEN @Done = 1 THEN 1 ELSE 0 END, UpdatedAt = SYSUTCDATETIME()
    WHERE TaskId = @TaskId AND UserId = @UserId AND IsDeleted = 0;
    IF @@ROWCOUNT = 0
        THROW 50006, 'Task not found.', 1;
END;
GO


-- usp_Task_DueForReminder.sql
-- Claims open tasks that are due and not yet reminded (stamps RemindedAt) and returns them.
-- Tasks more than @MaxLateHours overdue are stamped without being returned, so nobody gets a stale alarm.
CREATE OR ALTER PROCEDURE dbo.usp_Task_DueForReminder
    @Now          datetimeoffset(0),
    @Batch        int = 500,
    @MaxLateHours int = 12
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Claimed TABLE (TaskId uniqueidentifier, UserId uniqueidentifier, CaseId uniqueidentifier NULL,
                            Title nvarchar(200), TaskType tinyint, DueAt datetimeoffset(0));
    UPDATE TOP (@Batch) t
    SET RemindedAt = @Now
    OUTPUT inserted.TaskId, inserted.UserId, inserted.CaseId, inserted.Title, inserted.TaskType, inserted.DueAt INTO @Claimed
    FROM dbo.Tasks t WITH (READPAST, UPDLOCK, ROWLOCK)
    WHERE t.Status = 0 AND t.RemindedAt IS NULL AND t.IsDeleted = 0 AND t.DueAt <= @Now;

    SELECT k.TaskId, k.UserId, k.CaseId, c.CaseNumber, k.Title, k.TaskType, k.DueAt,
           u.FullName, u.AlertSound
    FROM @Claimed k
    JOIN dbo.Users u ON u.UserId = k.UserId
    LEFT JOIN dbo.Cases c ON c.CaseId = k.CaseId
    WHERE k.DueAt > DATEADD(HOUR, -@MaxLateHours, @Now);
END;
GO


-- usp_Task_List.sql
-- @View: 0 All open, 1 Due today and overdue, 2 Upcoming, 3 Done (latest 100)
CREATE OR ALTER PROCEDURE dbo.usp_Task_List
    @UserId uniqueidentifier,
    @View   tinyint = 0,
    @CaseId uniqueidentifier = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Today date = CAST(SYSDATETIMEOFFSET() AT TIME ZONE 'India Standard Time' AS date);
    SELECT TOP (CASE WHEN @View = 3 THEN 100 ELSE 1000 END)
           t.TaskId, t.CaseId, c.CaseNumber, t.Title, t.TaskType, t.DueAt, t.Status, t.RowVersion
    FROM dbo.Tasks t
    LEFT JOIN dbo.Cases c ON c.CaseId = t.CaseId AND c.IsDeleted = 0
    WHERE t.UserId = @UserId AND t.IsDeleted = 0
      AND (@CaseId IS NULL OR t.CaseId = @CaseId)
      AND (@View <> 0 OR t.Status = 0)
      AND (@View <> 1 OR (t.Status = 0 AND CAST(t.DueAt AT TIME ZONE 'India Standard Time' AS date) <= @Today))
      AND (@View <> 2 OR (t.Status = 0 AND CAST(t.DueAt AT TIME ZONE 'India Standard Time' AS date) > @Today))
      AND (@View <> 3 OR t.Status = 1)
    ORDER BY CASE WHEN @View = 3 THEN t.UpdatedAt END DESC, t.DueAt;
END;
GO


-- usp_Task_Save.sql
CREATE OR ALTER PROCEDURE dbo.usp_Task_Save
    @UserId       uniqueidentifier,
    @TaskId       uniqueidentifier = NULL,
    @CaseId       uniqueidentifier = NULL,
    @Title        nvarchar(200),
    @TaskType     tinyint,
    @DueAt        datetimeoffset(0),
    @RowVersion   binary(8) = NULL,
    @SavedTaskId  uniqueidentifier OUTPUT,
    @RowsAffected int OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET @Title = LTRIM(RTRIM(@Title));
    IF LEN(ISNULL(@Title, N'')) = 0
        THROW 50006, 'Enter a title.', 1;
    IF @TaskType NOT IN (1, 2, 3, 9)
        THROW 50006, 'Choose a task type.', 1;
    IF @CaseId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.Cases WHERE CaseId = @CaseId AND UserId = @UserId AND IsDeleted = 0)
        THROW 50005, 'Case not found.', 1;

    IF @TaskId IS NULL
    BEGIN
        DECLARE @New TABLE (TaskId uniqueidentifier);
        INSERT dbo.Tasks (UserId, CaseId, Title, TaskType, DueAt)
        OUTPUT inserted.TaskId INTO @New
        VALUES (@UserId, @CaseId, @Title, @TaskType, @DueAt);
        SELECT @SavedTaskId = TaskId FROM @New;
        SET @RowsAffected = 1;
    END
    ELSE
    BEGIN
        UPDATE dbo.Tasks
        SET CaseId = @CaseId, Title = @Title, TaskType = @TaskType,
            RemindedAt = CASE WHEN DueAt <> @DueAt THEN NULL ELSE RemindedAt END,
            DueAt = @DueAt, UpdatedAt = SYSUTCDATETIME()
        WHERE TaskId = @TaskId AND UserId = @UserId AND IsDeleted = 0 AND RowVersion = @RowVersion;
        SET @RowsAffected = @@ROWCOUNT;
        SET @SavedTaskId = @TaskId;
    END;
END;
GO


-- usp_Task_SoftDelete.sql
CREATE OR ALTER PROCEDURE dbo.usp_Task_SoftDelete
    @UserId uniqueidentifier,
    @TaskId uniqueidentifier
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.Tasks SET IsDeleted = 1, UpdatedAt = SYSUTCDATETIME()
    WHERE TaskId = @TaskId AND UserId = @UserId AND IsDeleted = 0;
    IF @@ROWCOUNT = 0
        THROW 50006, 'Task not found.', 1;
END;
GO


-- usp_User_Delete.sql
-- DPDP erasure: removes all of a user's data at once.
CREATE OR ALTER PROCEDURE dbo.usp_User_Delete
    @UserId uniqueidentifier
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @Mobile varchar(15) = (SELECT MobileNumber FROM dbo.Users WHERE UserId = @UserId);
    IF @Mobile IS NULL
        THROW 50015, 'Account not found.', 1;

    BEGIN TRAN;
        DELETE dbo.Notes             WHERE UserId = @UserId;
        DELETE dbo.Tasks             WHERE UserId = @UserId;
        DELETE dbo.Hearings          WHERE UserId = @UserId;
        DELETE dbo.CaseParties       WHERE UserId = @UserId;
        DELETE dbo.Cases             WHERE UserId = @UserId;
        DELETE dbo.Courts            WHERE UserId = @UserId;
        DELETE dbo.NotificationLog   WHERE UserId = @UserId;
        DELETE dbo.OtpCodes          WHERE MobileNumber = @Mobile;
        DELETE dbo.Users             WHERE UserId = @UserId;
        INSERT dbo.AuditLog (UserId, Action, Detail) VALUES (@UserId, 'AccountDelete', N'All user data erased');
    COMMIT;
END;
GO


-- usp_User_Get.sql
CREATE OR ALTER PROCEDURE dbo.usp_User_Get
    @UserId uniqueidentifier
AS
BEGIN
    SET NOCOUNT ON;
    SELECT UserId, MobileNumber, FullName, Email, EnrolmentNo, PrimaryCourts, ChamberAddress,
           DigestTime, EmailDigest, EveningDigest, EveningTime, AlertSound,
           Role, SecurityStamp, ConsentVersion, ConsentAt, CreatedAt, RowVersion
    FROM dbo.Users
    WHERE UserId = @UserId;
END;
GO


-- usp_User_SignOutEverywhere.sql
-- A new security stamp ends every open session at its next revalidation.
CREATE OR ALTER PROCEDURE dbo.usp_User_SignOutEverywhere
    @UserId uniqueidentifier
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRAN;
        UPDATE dbo.Users SET SecurityStamp = NEWID() WHERE UserId = @UserId;
        INSERT dbo.AuditLog (UserId, Action) VALUES (@UserId, 'SignOutEverywhere');
    COMMIT;
END;
GO


-- usp_User_UpdateProfile.sql
CREATE OR ALTER PROCEDURE dbo.usp_User_UpdateProfile
    @UserId         uniqueidentifier,
    @FullName       nvarchar(100),
    @Email          nvarchar(256),
    @EnrolmentNo    nvarchar(50),
    @PrimaryCourts  nvarchar(300),
    @ChamberAddress nvarchar(400),
    @RowVersion     binary(8),
    @RowsAffected   int OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.Users
    SET FullName = NULLIF(LTRIM(RTRIM(@FullName)), N''),
        Email = NULLIF(LTRIM(RTRIM(@Email)), N''),
        EnrolmentNo = NULLIF(LTRIM(RTRIM(@EnrolmentNo)), N''),
        PrimaryCourts = NULLIF(LTRIM(RTRIM(@PrimaryCourts)), N''),
        ChamberAddress = NULLIF(LTRIM(RTRIM(@ChamberAddress)), N'')
    WHERE UserId = @UserId AND RowVersion = @RowVersion;
    SET @RowsAffected = @@ROWCOUNT;
END;
GO


-- usp_User_UpdateSettings.sql
CREATE OR ALTER PROCEDURE dbo.usp_User_UpdateSettings
    @UserId        uniqueidentifier,
    @DigestTime    time(0),
    @EmailDigest   bit,
    @EveningDigest bit,
    @EveningTime   time(0),
    @AlertSound    varchar(20),
    @RowVersion    binary(8),
    @RowsAffected  int OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.Users
    SET DigestTime = @DigestTime, EmailDigest = @EmailDigest,
        EveningDigest = @EveningDigest, EveningTime = @EveningTime, AlertSound = @AlertSound
    WHERE UserId = @UserId AND RowVersion = @RowVersion;
    SET @RowsAffected = @@ROWCOUNT;
END;
GO


-- 01_AppRole.sql
-- The app's database user may only EXECUTE procedures in dbo; it has no direct table rights.
-- Create the login/user for your environment, then: ALTER ROLE app_executor ADD MEMBER [<app user>];
-- (On Azure SQL use the App Service managed identity: CREATE USER [<app-name>] FROM EXTERNAL PROVIDER;)
IF DATABASE_PRINCIPAL_ID(N'app_executor') IS NULL
    CREATE ROLE app_executor AUTHORIZATION dbo;
GO
GRANT EXECUTE ON SCHEMA::dbo TO app_executor;
GO


PRINT 'Court Diary database is ready.';
GO
