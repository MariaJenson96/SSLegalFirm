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
