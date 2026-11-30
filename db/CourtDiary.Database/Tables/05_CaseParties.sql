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
