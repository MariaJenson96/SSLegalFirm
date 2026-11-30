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

