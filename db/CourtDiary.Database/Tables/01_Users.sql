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
