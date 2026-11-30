-- Admin removes a system court, or a user removes one of their own custom courts.
CREATE OR ALTER PROCEDURE dbo.usp_Court_SoftDelete
    @UserId   uniqueidentifier = NULL,
    @IsSystem bit = 0,
    @CourtId  uniqueidentifier
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.Courts SET IsDeleted = 1
    WHERE CourtId = @CourtId
      AND ((@IsSystem = 1 AND UserId IS NULL) OR (@IsSystem = 0 AND UserId = @UserId));
    IF @@ROWCOUNT = 0
        THROW 50003, 'Court not found.', 1;
END;
GO
