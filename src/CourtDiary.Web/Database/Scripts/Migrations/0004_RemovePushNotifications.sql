-- Web push notifications were removed from the app. Drop what they used.
-- Each step checks first, so this is safe on any database.

DROP PROCEDURE IF EXISTS dbo.usp_PushSubscription_Upsert;
DROP PROCEDURE IF EXISTS dbo.usp_PushSubscription_Delete;
DROP PROCEDURE IF EXISTS dbo.usp_PushSubscription_ListByUser;
GO

DROP TABLE IF EXISTS dbo.PushSubscriptions;
GO

-- Users.PushDigest ("push the daily list") is no longer used.
IF OBJECT_ID(N'dbo.DF_Users_PushDigest', N'D') IS NOT NULL
    ALTER TABLE dbo.Users DROP CONSTRAINT DF_Users_PushDigest;
GO

IF COL_LENGTH(N'dbo.Users', N'PushDigest') IS NOT NULL
    ALTER TABLE dbo.Users DROP COLUMN PushDigest;
GO
