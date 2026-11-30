using CourtDiary.Core.Services;

namespace CourtDiary.Web.BackgroundJobs;

// Sends reminders for tasks that are due.
public class TaskReminderJob : ScheduledJob
{
    private readonly JobOptions _options;
    private readonly ILogger<TaskReminderJob> _log;

    public TaskReminderJob(IServiceScopeFactory scopes, JobOptions options, ILogger<TaskReminderJob> log) : base(scopes, log)
    {
        _options = options;
        _log = log;
    }

    protected override string Name => "TaskReminderJob";
    protected override TimeSpan Interval => TimeSpan.FromSeconds(Math.Max(10, _options.ReminderSeconds));
    protected override TimeSpan FirstRunDelay => TimeSpan.FromSeconds(5);

    protected override async Task RunAsync(IServiceProvider services, CancellationToken ct)
    {
        int count = await services.GetRequiredService<ReminderService>().RunAsync(ct);
        if (count > 0)
            _log.LogInformation("Sent {Count} task reminders", count);
    }
}
