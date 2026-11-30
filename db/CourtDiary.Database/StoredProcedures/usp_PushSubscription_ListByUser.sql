CREATE OR ALTER PROCEDURE dbo.usp_PushSubscription_ListByUser
    @UserId uniqueidentifier
AS
BEGIN
    SET NOCOUNT ON;
    SELECT SubscriptionId, Endpoint, P256dh, Auth, UserAgent, CreatedAt
    FROM dbo.PushSubscriptions
    WHERE UserId = @UserId;
END;
GO
