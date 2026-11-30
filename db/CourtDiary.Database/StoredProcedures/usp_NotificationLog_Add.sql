CREATE OR ALTER PROCEDURE dbo.usp_NotificationLog_Add
    @UserId  uniqueidentifier,
    @Kind    tinyint,
    @ForDate date,
    @Channel tinyint,
    @Status  tinyint,
    @Detail  nvarchar(400) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    INSERT dbo.NotificationLog (UserId, Kind, ForDate, Channel, Status, Detail)
    VALUES (@UserId, @Kind, @ForDate, @Channel, @Status, @Detail);
END;
GO
