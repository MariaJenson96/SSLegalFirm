using CourtDiary.Web.Database;
using CourtDiary.Web.Infrastructure;
using CourtDiary.Web.Models;

namespace CourtDiary.Web.Services;

// Sends reminders for tasks that are due. They show as a toast with sound in the user's open tabs.
public class ReminderService
{
    private readonly SqlConnectionFactory _db;
    private readonly TaskService _tasks;
    private readonly ReminderHub _hub;

    public ReminderService(SqlConnectionFactory db, TaskService tasks, ReminderHub hub)
    {
        _db = db;
        _tasks = tasks;
        _hub = hub;
    }

    public async Task<int> RunAsync(CancellationToken ct)
    {
        var dueTasks = await _tasks.ClaimDueAsync(DateTimeOffset.UtcNow, ct);

        foreach (var task in dueTasks)
        {
            _hub.Publish(task);
            await NotificationLog.AddAsync(_db, task.UserId, NotificationKind.TaskReminder, IndiaTime.Today(task.DueAt),
                NotificationChannel.InApp, NotificationStatus.Sent, null, ct);
        }

        return dueTasks.Count;
    }
}
