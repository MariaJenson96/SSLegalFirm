namespace CourtDiary.Core.Models;

// All court dates are Indian dates, so "today" always means today in IST.
public static class IndiaTime
{
    public static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");

    public static DateTimeOffset ToIst(DateTimeOffset value)
    {
        return TimeZoneInfo.ConvertTime(value, Zone);
    }

    public static DateOnly Today(DateTimeOffset utcNow)
    {
        return DateOnly.FromDateTime(ToIst(utcNow).DateTime);
    }

    public static TimeOnly TimeOfDay(DateTimeOffset utcNow)
    {
        return TimeOnly.FromDateTime(ToIst(utcNow).DateTime);
    }

    // Builds an IST date and time (+05:30).
    public static DateTimeOffset At(DateOnly date, TimeOnly time)
    {
        var local = date.ToDateTime(time);
        return new DateTimeOffset(local, Zone.GetUtcOffset(local));
    }
}

public interface IClock
{
    DateTimeOffset UtcNow { get; }
    DateOnly TodayIst => IndiaTime.Today(UtcNow);
}

public class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
