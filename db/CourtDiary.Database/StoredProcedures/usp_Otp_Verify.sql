-- Checks hash, expiry and attempts (max 5). Creates the user on first sign-in (consent required).
-- Returns the signed-in user's claims row.
CREATE OR ALTER PROCEDURE dbo.usp_Otp_Verify
    @MobileNumber   varchar(15),
    @Code           varchar(6),
    @ConsentVersion varchar(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @Now datetime2(0) = SYSUTCDATETIME();
    DECLARE @OtpId uniqueidentifier, @Salt varbinary(16), @Hash varbinary(32),
            @ExpiresAt datetime2(0), @Attempts tinyint;

    SELECT TOP (1) @OtpId = OtpId, @Salt = Salt, @Hash = CodeHash, @ExpiresAt = ExpiresAt, @Attempts = Attempts
    FROM dbo.OtpCodes
    WHERE MobileNumber = @MobileNumber AND ConsumedAt IS NULL
    ORDER BY CreatedAt DESC;

    IF @OtpId IS NULL OR @ExpiresAt < @Now
        THROW 50013, 'The code has expired. Request a new one.', 1;

    IF @Attempts >= 5
        THROW 50011, 'Too many wrong codes. Try again in 15 minutes.', 1;

    IF HASHBYTES('SHA2_256', @Salt + CAST(@Code AS varbinary(6))) <> @Hash
    BEGIN
        UPDATE dbo.OtpCodes SET Attempts = Attempts + 1 WHERE OtpId = @OtpId;
        IF @Attempts + 1 >= 5
            THROW 50011, 'Too many wrong codes. Try again in 15 minutes.', 1;
        THROW 50012, 'That code is not correct.', 1;
    END;

    DECLARE @UserId uniqueidentifier = (SELECT UserId FROM dbo.Users WHERE MobileNumber = @MobileNumber);

    IF @UserId IS NULL AND @ConsentVersion IS NULL
        THROW 50014, 'Please accept the privacy notice to create your account.', 1;

    BEGIN TRAN;
        UPDATE dbo.OtpCodes SET ConsumedAt = @Now WHERE OtpId = @OtpId;

        IF @UserId IS NULL
        BEGIN
            DECLARE @New TABLE (UserId uniqueidentifier);
            INSERT dbo.Users (MobileNumber, ConsentVersion, ConsentAt)
            OUTPUT inserted.UserId INTO @New
            VALUES (@MobileNumber, @ConsentVersion, @Now);
            SELECT @UserId = UserId FROM @New;
        END;

        UPDATE dbo.Users SET LastSignInAt = @Now WHERE UserId = @UserId;
        INSERT dbo.AuditLog (UserId, Action) VALUES (@UserId, 'SignIn');
    COMMIT;

    SELECT UserId, MobileNumber, FullName, Role, SecurityStamp
    FROM dbo.Users WHERE UserId = @UserId;
END;
GO
