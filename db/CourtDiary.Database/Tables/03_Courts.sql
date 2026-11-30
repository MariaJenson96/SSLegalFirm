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
