-- Stores a salted SHA-256 hash of a 6-digit code, valid for @ValidMinutes.
-- Rate limit: @MaxPerHour codes per number per hour. Returns IsNewUser so the verify page knows to ask for consent.
CREATE OR ALTER PROCEDURE dbo.usp_Otp_Create
    @MobileNumber varchar(15),
    @Code         varchar(6),
    @ValidMinutes int = 5,
    @MaxPerHour   int = 5
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @Now datetime2(0) = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM dbo.OtpCodes
               WHERE MobileNumber = @MobileNumber AND Attempts >= 5
                 AND CreatedAt > DATEADD(MINUTE, -15, @Now))
        THROW 50011, 'Too many wrong codes. Try again in 15 minutes.', 1;

    IF (SELECT COUNT(*) FROM dbo.OtpCodes
        WHERE MobileNumber = @MobileNumber AND CreatedAt > DATEADD(HOUR, -1, @Now)) >= @MaxPerHour
        THROW 50010, 'Too many codes requested. Try again in an hour.', 1;

    DECLARE @Salt varbinary(16) = CRYPT_GEN_RANDOM(16);

    BEGIN TRAN;
        -- Only the newest code is valid.
        UPDATE dbo.OtpCodes SET ConsumedAt = @Now
        WHERE MobileNumber = @MobileNumber AND ConsumedAt IS NULL;

        INSERT dbo.OtpCodes (MobileNumber, Salt, CodeHash, ExpiresAt)
        VALUES (@MobileNumber, @Salt,
                HASHBYTES('SHA2_256', @Salt + CAST(@Code AS varbinary(6))),
                DATEADD(MINUTE, @ValidMinutes, @Now));
    COMMIT;

    SELECT CAST(CASE WHEN EXISTS (SELECT 1 FROM dbo.Users WHERE MobileNumber = @MobileNumber)
                     THEN 0 ELSE 1 END AS bit) AS IsNewUser;
END;
GO
