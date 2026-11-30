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
