using CourtDiary.Web.Database;
using CourtDiary.Web.Models;

namespace CourtDiary.Web.Services;

// Implemented by ReminderHub: shows the reminder as a toast in the user's open tabs.
public interface IReminderNotifier
{
    void Publish(DueReminder reminder);
}

// Sends reminders for tasks that are due: a toast in open tabs, plus a push notification.
public class ReminderService
{
    private readonly SqlConnectionFactory _db;
    private readonly TaskService _tasks;
    private readonly PushService _push;
    private readonly IReminderNotifier _inApp;
    private readonly IClock _clock;
    private readonly ILogger<ReminderService> _log;

    public ReminderService(SqlConnectionFactory db, TaskService tasks, PushService push, IReminderNotifier inApp,
        IClock clock, ILogger<ReminderService> log)
    {
        _db = db;
        _tasks = tasks;
        _push = push;
        _inApp = inApp;
        _clock = clock;
        _log = log;
    }

    public async Task<int> RunAsync(CancellationToken ct)
    {
        var dueTasks = await _tasks.ClaimDueAsync(_clock.UtcNow, ct);

        foreach (var task in dueTasks)
        {
            _inApp.Publish(task);

            var time = IndiaTime.ToIst(task.DueAt).ToString("h:mm tt");
            var body = task.TaskType.Label() + " · due " + time;
            if (task.CaseNumber != null)
                body = task.CaseNumber + " · " + body;

            int sent = 0;
            try
            {
                var message = new PushMessage { Title = task.Title, Body = body, Url = "/tasks", Tag = "task-" + task.TaskId };
                sent = await _push.SendToUserAsync(task.UserId, message, ct);
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Push for task {TaskId} failed", task.TaskId);
            }

            var channel = sent > 0 ? NotificationChannel.Push : NotificationChannel.None;
            var detail = sent > 0 ? null : "In-app only";
            await NotificationLog.AddAsync(_db, task.UserId, NotificationKind.TaskReminder, IndiaTime.Today(task.DueAt),
                channel, NotificationStatus.Sent, detail, ct);
        }

        return dueTasks.Count;
    }
}
