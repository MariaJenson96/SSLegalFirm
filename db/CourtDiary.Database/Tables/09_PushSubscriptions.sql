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
