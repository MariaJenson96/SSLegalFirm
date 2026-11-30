using CourtDiary.Core.Abstractions;
using CourtDiary.Core.Models;
using Microsoft.Extensions.Logging;

namespace CourtDiary.Core.Services;

// Implemented by the web app: shows the reminder as a toast in the user's open tabs.
public interface IReminderNotifier
{
    void Publish(DueReminder reminder);
}

public class ReminderService
{
    private readonly ITaskRepository _tasks;
    private readonly INotificationRepository _notifications;
    private readonly PushService _push;
    private readonly IReminderNotifier _inApp;
    private readonly IClock _clock;
    private readonly ILogger<ReminderService> _log;

    public ReminderService(ITaskRepository tasks, INotificationRepository notifications, PushService push,
        IReminderNotifier inApp, IClock clock, ILogger<ReminderService> log)
    {
        _tasks = tasks;
        _notifications = notifications;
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
            await _notifications.LogAsync(task.UserId, NotificationKind.TaskReminder, IndiaTime.Today(task.DueAt),
                channel, NotificationStatus.Sent, detail, ct);
        }

        return dueTasks.Count;
    }
}
