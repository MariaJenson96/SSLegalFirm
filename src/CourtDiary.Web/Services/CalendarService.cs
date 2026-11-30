using System.Data;
using CourtDiary.Web.Database;
using CourtDiary.Web.Models;

namespace CourtDiary.Web.Services;

public class CalendarService
{
    private readonly SqlConnectionFactory _db;

    public CalendarService(SqlConnectionFactory db)
    {
        _db = db;
    }

    public async Task<List<CalendarCell>> MonthAsync(Guid userId, DateOnly anyDayInMonth, DateOnly today, CancellationToken ct)
    {
        var firstDay = new DateOnly(anyDayInMonth.Year, anyDayInMonth.Month, 1);

        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Calendar_MonthCounts");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;
        cmd.Parameters.Add("@MonthStart", SqlDbType.Date).Value = Db.Date(firstDay);

        await conn.OpenAsync(ct);
        using var reader = await Db.ReadAsync(cmd, ct);

        var counts = new List<CalendarDayCount>();
        while (await reader.ReadAsync(ct))
        {
            counts.Add(new CalendarDayCount
            {
                Date = Db.ToDate(reader["HearingDate"]),
                HearingCount = (int)reader["HearingCount"],
                OpenCount = (int)reader["OpenCount"]
            });
        }

        return BuildMonth(firstDay, counts, today);
    }

    // Builds full weeks (Monday to Sunday) that cover the month.
    public static List<CalendarCell> BuildMonth(DateOnly month, List<CalendarDayCount> counts, DateOnly today)
    {
        var firstDay = new DateOnly(month.Year, month.Month, 1);
        var lastDay = firstDay.AddMonths(1).AddDays(-1);

        // How many days of the previous month to show before the 1st (Monday = 0).
        int daysBefore = ((int)firstDay.DayOfWeek + 6) % 7;
        int weeks = (int)Math.Ceiling((daysBefore + lastDay.Day) / 7.0);
        var start = firstDay.AddDays(-daysBefore);

        var cells = new List<CalendarCell>();
        for (int i = 0; i < weeks * 7; i++)
        {
            var date = start.AddDays(i);
            var cell = new CalendarCell
            {
                Date = date,
                InMonth = date.Month == firstDay.Month,
                IsToday = date == today,
                IsSunday = date.DayOfWeek == DayOfWeek.Sunday
            };

            var count = counts.FirstOrDefault(c => c.Date == date);
            if (cell.InMonth && count != null)
            {
                cell.HearingCount = count.HearingCount;
                cell.OpenCount = count.OpenCount;
            }
            cells.Add(cell);
        }
        return cells;
    }
}
