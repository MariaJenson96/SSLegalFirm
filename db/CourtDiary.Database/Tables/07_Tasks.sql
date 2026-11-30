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
