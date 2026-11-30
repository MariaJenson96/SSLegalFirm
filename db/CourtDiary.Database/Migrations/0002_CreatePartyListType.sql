-- Table-valued parameter used by usp_Case_Save
IF TYPE_ID(N'dbo.PartyList') IS NULL
CREATE TYPE dbo.PartyList AS TABLE (
    PartyId uniqueidentifier NULL,
    Role    tinyint          NOT NULL,  -- 1 Client, 2 Opposite party, 3 Opposing counsel
    Name    nvarchar(150)    NOT NULL,
    Phone   varchar(15)      NULL,
    Side    tinyint          NULL,      -- 1 Petitioner, 2 Respondent
    SortOrder int            NOT NULL DEFAULT 0
);

GO
