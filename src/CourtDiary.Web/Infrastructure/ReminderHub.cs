using CourtDiary.Core.Models;
using CourtDiary.Core.Services;

namespace CourtDiary.Web.Infrastructure;

// The reminder job raises this event; MainLayout listens and shows a toast in the user's open tabs.
public class ReminderHub : IReminderNotifier
{
    public event Action<DueReminder>? Reminded;

    public void Publish(DueReminder reminder)
    {
        Reminded?.Invoke(reminder);
    }
}
