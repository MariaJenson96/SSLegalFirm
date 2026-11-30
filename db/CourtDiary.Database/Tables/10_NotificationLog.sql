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
