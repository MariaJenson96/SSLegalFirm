-- @UserId NULL is used by the push sender when the push service answers 404/410 (dead subscription).
CREATE OR ALTER PROCEDURE dbo.usp_PushSubscription_Delete
    @Endpoint nvarchar(800),
    @UserId   uniqueidentifier = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DELETE dbo.PushSubscriptions
    WHERE Endpoint = @Endpoint AND (@UserId IS NULL OR UserId = @UserId);
END;
GO
