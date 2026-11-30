using CourtDiary.Core.Abstractions;
using CourtDiary.Core.Forms;
using CourtDiary.Core.Models;

namespace CourtDiary.Core.Services;

public class HearingService
{
    private readonly IHearingRepository _hearings;

    public HearingService(IHearingRepository hearings)
    {
        _hearings = hearings;
    }

    public Task<List<HearingListItem>> ListByDateAsync(Guid userId, DateOnly date, CancellationToken ct)
    {
        return _hearings.ListByDateAsync(userId, date, ct);
    }

    public Task<List<HearingListItem>> ListPendingAsync(Guid userId, CancellationToken ct)
    {
        return _hearings.ListPendingAsync(userId, ct);
    }

    // Closes the hearing, adds the next one and updates the case (one transaction in the procedure).
    public Task RecordAsync(Guid userId, RecordProceedingsForm form, CancellationToken ct)
    {
        return _hearings.RecordProceedingsAsync(userId, form.ToCommand(), ct);
    }

    public Task RescheduleAsync(Guid userId, Guid hearingId, RescheduleForm form, byte[] rowVersion, CancellationToken ct)
    {
        return _hearings.RescheduleAsync(userId, hearingId, form.NewDate!.Value, form.Reason?.Trim(), rowVersion, ct);
    }

    public Task<int> BulkShiftAsync(Guid userId, BulkShiftForm form, CancellationToken ct)
    {
        return _hearings.BulkShiftAsync(userId, form.FromDate!.Value, form.ToDate!.Value, form.Reason?.Trim(), ct);
    }

    public Task ScheduleAsync(Guid userId, Guid caseId, DateOnly date, string? purpose, CancellationToken ct)
    {
        return _hearings.ScheduleAsync(userId, caseId, date, purpose, ct);
    }

    public static List<CourtGroup> GroupByCourt(IEnumerable<HearingListItem> hearings)
    {
        var groups = new List<CourtGroup>();
        foreach (var g in hearings.GroupBy(h => h.CourtName).OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase))
        {
            groups.Add(new CourtGroup
            {
                CourtName = g.Key,
                Items = g.OrderBy(h => h.CaseNumber).ToList()
            });
        }
        return groups;
    }
}

public class CalendarService
{
    private readonly IHearingRepository _hearings;

    public CalendarService(IHearingRepository hearings)
    {
        _hearings = hearings;
    }

    public async Task<List<CalendarCell>> MonthAsync(Guid userId, DateOnly anyDayInMonth, DateOnly today, CancellationToken ct)
    {
        var firstDay = new DateOnly(anyDayInMonth.Year, anyDayInMonth.Month, 1);
        var counts = await _hearings.MonthCountsAsync(userId, firstDay, ct);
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
