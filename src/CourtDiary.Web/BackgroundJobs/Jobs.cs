using CourtDiary.Core.Abstractions;
using CourtDiary.Core.Models;
using CourtDiary.Core.Services;

namespace CourtDiary.Web.BackgroundJobs;

public sealed class JobOptions
{
    public bool Enabled { get; set; } = true;
    public int DigestMinutes { get; set; } = 15;
    public int ReminderSeconds { get; set; } = 60;
    public int PurgeHourIst { get; set; } = 2;
    public int PurgeAfterDays { get; set; } = 30;
}

/// <summary>
/// Runs on a PeriodicTimer. Each run first takes sp_getapplock on the job's name so only one App Service
/// instance does the work, and retries 3 times before logging an error (which alerts in Application Insights).
/// </summary>
public abstract class ScheduledJob(IServiceScopeFactory scopes, ILogger logger) : BackgroundService
{
    protected abstract string Name { get; }
    protected abstract TimeSpan Interval { get; }
    protected virtual TimeSpan FirstRunDelay => TimeSpan.FromSeconds(15);
    protected abstract Task RunAsync(IServiceProvider services, CancellationToken ct);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(FirstRunDelay, stoppingToken);
            using var timer = new PeriodicTimer(Interval);
            do { await RunWithRetryAsync(stoppingToken); }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }

    protected async Task RunWithRetryAsync(CancellationToken ct)
    {
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<IMaintenanceRepository>();
                var ran = await db.RunExclusiveAsync(Name, t => RunAsync(scope.ServiceProvider, t), ct);
                if (!ran) logger.LogDebug("{Job} skipped: another instance holds the lock", Name);
                return;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                if (attempt == 3)
                {
                    logger.LogError(ex, "{Job} failed after 3 attempts", Name);
                    return;
                }
                logger.LogWarning(ex, "{Job} attempt {Attempt} failed; retrying", Name, attempt);
                await Task.Delay(TimeSpan.FromSeconds(5 * attempt), ct);
            }
        }
    }
}

/// <summary>Daily list at the user's digest time (default 8:00 AM IST) and the optional evening "tomorrow's list".</summary>
public sealed class DigestJob(IServiceScopeFactory scopes, JobOptions options, ILogger<DigestJob> logger) : ScheduledJob(scopes, logger)
{
    protected override string Name => "DigestJob";
    protected override TimeSpan Interval => TimeSpan.FromMinutes(Math.Max(1, options.DigestMinutes));

    protected override async Task RunAsync(IServiceProvider services, CancellationToken ct)
    {
        var digest = services.GetRequiredService<DigestService>();
        var morning = await digest.RunAsync(NotificationKind.MorningDigest, ct);
        var evening = await digest.RunAsync(NotificationKind.EveningDigest, ct);
        if (morning + evening > 0) logger.LogInformation("Digest sent to {Morning} morning and {Evening} evening users", morning, evening);
    }
}

/// <summary>Finds tasks due now, sends push, raises the in-app toast and stamps RemindedAt.</summary>
public sealed class TaskReminderJob(IServiceScopeFactory scopes, JobOptions options, ILogger<TaskReminderJob> logger) : ScheduledJob(scopes, logger)
{
    protected override string Name => "TaskReminderJob";
    protected override TimeSpan Interval => TimeSpan.FromSeconds(Math.Max(10, options.ReminderSeconds));
    protected override TimeSpan FirstRunDelay => TimeSpan.FromSeconds(5);

    protected override async Task RunAsync(IServiceProvider services, CancellationToken ct)
    {
        var count = await services.GetRequiredService<ReminderService>().RunAsync(ct);
        if (count > 0) logger.LogInformation("Sent {Count} task reminders", count);
    }
}

/// <summary>Nightly at 2:00 AM IST: hard-deletes rows soft-deleted over 30 days ago, expired OTPs and old logs.</summary>
public sealed class PurgeJob(IServiceScopeFactory scopes, JobOptions options, IClock clock, ILogger<PurgeJob> logger) : ScheduledJob(scopes, logger)
{
    protected override string Name => "PurgeJob";
    protected override TimeSpan Interval => TimeSpan.FromDays(1);

    protected override TimeSpan FirstRunDelay
    {
        get
        {
            var nowIst = IndiaTime.ToIst(clock.UtcNow);
            var next = new DateTimeOffset(nowIst.Date.AddHours(options.PurgeHourIst), nowIst.Offset);
            if (next <= nowIst) next = next.AddDays(1);
            return next - nowIst;
        }
    }

    protected override async Task RunAsync(IServiceProvider services, CancellationToken ct)
    {
        var rows = await services.GetRequiredService<IMaintenanceRepository>().PurgeAsync(options.PurgeAfterDays, ct);
        logger.LogInformation("Purge removed {Rows} rows", rows);
    }
}
