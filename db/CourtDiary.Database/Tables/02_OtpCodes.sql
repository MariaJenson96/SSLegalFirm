-- Keyed by mobile number: a first-time user has no UserId until the OTP is verified.
IF OBJECT_ID(N'dbo.OtpCodes', N'U') IS NULL
BEGIN
CREATE TABLE dbo.OtpCodes (
    OtpId        uniqueidentifier NOT NULL CONSTRAINT DF_Otp_Id DEFAULT NEWSEQUENTIALID() CONSTRAINT PK_OtpCodes PRIMARY KEY,
    MobileNumber varchar(15)      NOT NULL,
    Salt         varbinary(16)    NOT NULL,
    CodeHash     varbinary(32)    NOT NULL,          -- SHA-256(salt + code)
    ExpiresAt    datetime2(0)     NOT NULL,
    Attempts     tinyint          NOT NULL CONSTRAINT DF_Otp_Attempts DEFAULT 0,
    ConsumedAt   datetime2(0)     NULL,
    CreatedAt    datetime2(0)     NOT NULL CONSTRAINT DF_Otp_CreatedAt DEFAULT SYSUTCDATETIME()
);
CREATE INDEX IX_OtpCodes_Mobile ON dbo.OtpCodes (MobileNumber, CreatedAt DESC);
END
