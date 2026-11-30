CREATE OR ALTER PROCEDURE dbo.usp_PushSubscription_Upsert
    @UserId    uniqueidentifier,
    @Endpoint  nvarchar(800),
    @P256dh    varchar(200),
    @Auth      varchar(100),
    @UserAgent nvarchar(300) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRAN;
        UPDATE dbo.PushSubscriptions WITH (UPDLOCK, SERIALIZABLE)
        SET UserId = @UserId, P256dh = @P256dh, Auth = @Auth, UserAgent = @UserAgent
        WHERE Endpoint = @Endpoint;
        IF @@ROWCOUNT = 0
            INSERT dbo.PushSubscriptions (UserId, Endpoint, P256dh, Auth, UserAgent)
            VALUES (@UserId, @Endpoint, @P256dh, @Auth, @UserAgent);
    COMMIT;
END;
GO
