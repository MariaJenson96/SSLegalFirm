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
