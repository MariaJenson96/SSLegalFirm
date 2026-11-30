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
