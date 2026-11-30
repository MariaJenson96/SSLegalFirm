namespace CourtDiary.Core.Models;

/// <summary>Court dates are Indian dates: every "today" in the app is today in IST.</summary>
public static class IndiaTime
{
    public static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");

    public static DateTimeOffset ToIst(DateTimeOffset value) => TimeZoneInfo.ConvertTime(value, Zone);
    public static DateOnly Today(DateTimeOffset utcNow) => DateOnly.FromDateTime(ToIst(utcNow).DateTime);
    public static TimeOnly TimeOfDay(DateTimeOffset utcNow) => TimeOnly.FromDateTime(ToIst(utcNow).DateTime);

    /// <summary>A local IST date and time as an offset value (+05:30).</summary>
    public static DateTimeOffset At(DateOnly date, TimeOnly time) =>
        new(date.ToDateTime(time), Zone.GetUtcOffset(date.ToDateTime(time)));
}

public interface IClock
{
    DateTimeOffset UtcNow { get; }
    DateOnly TodayIst => IndiaTime.Today(UtcNow);
}

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
