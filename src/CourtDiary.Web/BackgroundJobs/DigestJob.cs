using CourtDiary.Core.Models;
using CourtDiary.Core.Services;

namespace CourtDiary.Web.BackgroundJobs;

// Sends the morning daily list and the optional evening "tomorrow's list".
public class DigestJob : ScheduledJob
{
    private readonly JobOptions _options;
    private readonly ILogger<DigestJob> _log;

    public DigestJob(IServiceScopeFactory scopes, JobOptions options, ILogger<DigestJob> log) : base(scopes, log)
    {
        _options = options;
        _log = log;
    }

    protected override string Name => "DigestJob";
    protected override TimeSpan Interval => TimeSpan.FromMinutes(Math.Max(1, _options.DigestMinutes));

    protected override async Task RunAsync(IServiceProvider services, CancellationToken ct)
    {
        var digest = services.GetRequiredService<DigestService>();
        int morning = await digest.RunAsync(NotificationKind.MorningDigest, ct);
        int evening = await digest.RunAsync(NotificationKind.EveningDigest, ct);

        if (morning + evening > 0)
            _log.LogInformation("Daily list sent to {Morning} users (morning) and {Evening} users (evening)", morning, evening);
    }
}
