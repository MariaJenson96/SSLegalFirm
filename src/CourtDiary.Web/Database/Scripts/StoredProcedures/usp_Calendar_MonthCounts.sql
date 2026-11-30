CREATE OR ALTER PROCEDURE dbo.usp_Calendar_MonthCounts
    @UserId     uniqueidentifier,
    @MonthStart date
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @From date = DATEFROMPARTS(YEAR(@MonthStart), MONTH(@MonthStart), 1);
    DECLARE @To date = DATEADD(MONTH, 1, @From);
    SELECT h.HearingDate, COUNT(*) AS HearingCount,
           SUM(CASE WHEN h.Outcome = 0 THEN 1 ELSE 0 END) AS OpenCount
    FROM dbo.Hearings h
    JOIN dbo.Cases c ON c.CaseId = h.CaseId AND c.IsDeleted = 0 AND c.Status <> 3
    WHERE h.UserId = @UserId AND h.IsDeleted = 0 AND h.Outcome <> 3
      AND h.HearingDate >= @From AND h.HearingDate < @To
    GROUP BY h.HearingDate
    ORDER BY h.HearingDate;
END;
GO
