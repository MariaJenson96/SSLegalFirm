-- @UserId NULL with @IsSystem = 1 creates a system court (admin court master).
CREATE OR ALTER PROCEDURE dbo.usp_Court_Create
    @UserId    uniqueidentifier = NULL,
    @IsSystem  bit = 0,
    @Name      nvarchar(150),
    @CourtType tinyint,
    @District  nvarchar(100) = NULL,
    @State     nvarchar(100) = NULL,
    @CourtId   uniqueidentifier OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    IF @CourtType NOT BETWEEN 1 AND 8
        THROW 50003, 'Choose a court type.', 1;
    IF LEN(LTRIM(RTRIM(ISNULL(@Name, N'')))) = 0
        THROW 50003, 'Enter the court name.', 1;

    DECLARE @Owner uniqueidentifier = CASE WHEN @IsSystem = 1 THEN NULL ELSE @UserId END;
    IF @IsSystem = 0 AND @UserId IS NULL
        THROW 50003, 'A custom court needs an owner.', 1;

    DECLARE @New TABLE (CourtId uniqueidentifier);
    INSERT dbo.Courts (UserId, Name, CourtType, District, State)
    OUTPUT inserted.CourtId INTO @New
    VALUES (@Owner, LTRIM(RTRIM(@Name)), @CourtType, NULLIF(@District, N''), NULLIF(@State, N''));
    SELECT @CourtId = CourtId FROM @New;
END;
GO
