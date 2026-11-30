using CourtDiary.Core.Abstractions;
using CourtDiary.Core.Forms;
using CourtDiary.Core.Models;

namespace CourtDiary.Core.Services;

public sealed class HearingService(IHearingRepository hearings)
{
    public Task<IReadOnlyList<HearingListItem>> ListByDateAsync(Guid userId, DateOnly date, CancellationToken ct) =>
        hearings.ListByDateAsync(userId, date, ct);

    public Task<IReadOnlyList<HearingListItem>> ListPendingAsync(Guid userId, CancellationToken ct) =>
        hearings.ListPendingAsync(userId, ct);

    /// <summary>Close the hearing, add the next one and update the case, in one transaction.</summary>
    public Task RecordAsync(Guid userId, RecordProceedingsForm form, CancellationToken ct) =>
        hearings.RecordProceedingsAsync(userId, form.ToCommand(), ct);

    public Task RescheduleAsync(Guid userId, Guid hearingId, RescheduleForm form, byte[] rowVersion, CancellationToken ct) =>
        hearings.RescheduleAsync(userId, hearingId, form.NewDate!.Value, form.Reason?.Trim(), rowVersion, ct);

    public Task<int> BulkShiftAsync(Guid userId, BulkShiftForm form, CancellationToken ct) =>
        hearings.BulkShiftAsync(userId, form.FromDate!.Value, form.ToDate!.Value, form.Reason?.Trim(), ct);

    public Task ScheduleAsync(Guid userId, Guid caseId, DateOnly date, string? purpose, CancellationToken ct) =>
        hearings.ScheduleAsync(userId, caseId, date, purpose, ct);

    public static IReadOnlyList<CourtGroup<HearingListItem>> GroupByCourt(IEnumerable<HearingListItem> items) =>
        items.GroupBy(h => h.CourtName)
             .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
             .Select(g => new CourtGroup<HearingListItem>(g.Key, g.OrderBy(h => h.CaseNumber).ToList()))
             .ToList();
}

public sealed class CalendarService(IHearingRepository hearings)
{
    public async Task<IReadOnlyList<CalendarCell>> MonthAsync(Guid userId, DateOnly anyDayInMonth, DateOnly today, CancellationToken ct)
    {
        var first = new DateOnly(anyDayInMonth.Year, anyDayInMonth.Month, 1);
        var counts = await hearings.MonthCountsAsync(userId, first, ct);
        return BuildMonth(first, counts, today);
    }

    /// <summary>Monday-first weeks covering the whole month; cells outside the month carry no counts.</summary>
    public static IReadOnlyList<CalendarCell> BuildMonth(DateOnly monthStart, IEnumerable<CalendarDayCount> counts, DateOnly today)
    {
        var first = new DateOnly(monthStart.Year, monthStart.Month, 1);
        var byDate = counts.ToDictionary(c => c.Date);
        var offset = ((int)first.DayOfWeek + 6) % 7;           // Monday = 0
        var start = first.AddDays(-offset);
        var last = first.AddMonths(1).AddDays(-1);
        var cellCount = (int)Math.Ceiling((offset + last.Day) / 7.0) * 7;
        var cells = new List<CalendarCell>(cellCount);
        for (var i = 0; i < cellCount; i++)
        {
            var d = start.AddDays(i);
            var inMonth = d.Month == first.Month;
            byDate.TryGetValue(d, out var c);
            cells.Add(new CalendarCell(d, inMonth, d == today, d.DayOfWeek == DayOfWeek.Sunday,
                inMonth ? c?.HearingCount ?? 0 : 0, inMonth ? c?.OpenCount ?? 0 : 0));
        }
        return cells;
    }
}
