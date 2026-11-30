CREATE OR ALTER PROCEDURE dbo.usp_User_UpdateProfile
    @UserId         uniqueidentifier,
    @FullName       nvarchar(100),
    @Email          nvarchar(256),
    @EnrolmentNo    nvarchar(50),
    @PrimaryCourts  nvarchar(300),
    @ChamberAddress nvarchar(400),
    @RowVersion     binary(8),
    @RowsAffected   int OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.Users
    SET FullName = NULLIF(LTRIM(RTRIM(@FullName)), N''),
        Email = NULLIF(LTRIM(RTRIM(@Email)), N''),
        EnrolmentNo = NULLIF(LTRIM(RTRIM(@EnrolmentNo)), N''),
        PrimaryCourts = NULLIF(LTRIM(RTRIM(@PrimaryCourts)), N''),
        ChamberAddress = NULLIF(LTRIM(RTRIM(@ChamberAddress)), N'')
    WHERE UserId = @UserId AND RowVersion = @RowVersion;
    SET @RowsAffected = @@ROWCOUNT;
END;
GO
