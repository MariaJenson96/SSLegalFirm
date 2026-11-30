using CourtDiary.Core.Abstractions;
using CourtDiary.Core.Models;

namespace CourtDiary.Web.BackgroundJobs;

// Runs every night at 2:00 AM IST and removes deleted rows older than 30 days, old OTPs and old logs.
public class PurgeJob : ScheduledJob
{
    private readonly JobOptions _options;
    private readonly IClock _clock;
    private readonly ILogger<PurgeJob> _log;

    public PurgeJob(IServiceScopeFactory scopes, JobOptions options, IClock clock, ILogger<PurgeJob> log) : base(scopes, log)
    {
        _options = options;
        _clock = clock;
        _log = log;
    }

    protected override string Name => "PurgeJob";
    protected override TimeSpan Interval => TimeSpan.FromDays(1);

    // Wait until the next 2:00 AM IST before the first run.
    protected override TimeSpan FirstRunDelay
    {
        get
        {
            var now = IndiaTime.ToIst(_clock.UtcNow);
            var next = new DateTimeOffset(now.Date.AddHours(_options.PurgeHourIst), now.Offset);
            if (next <= now)
                next = next.AddDays(1);
            return next - now;
        }
    }

    protected override async Task RunAsync(IServiceProvider services, CancellationToken ct)
    {
        var db = services.GetRequiredService<IMaintenanceRepository>();
        int rows = await db.PurgeAsync(_options.PurgeAfterDays, ct);
        _log.LogInformation("Purge removed {Rows} rows", rows);
    }
}
