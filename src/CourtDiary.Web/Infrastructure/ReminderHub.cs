using CourtDiary.Web.Models;

namespace CourtDiary.Web.Infrastructure;

// The reminder job raises this event; MainLayout listens and shows a toast in the user's open tabs.
public class ReminderHub
{
    public event Action<DueReminder>? Reminded;

    public void Publish(DueReminder reminder)
    {
        Reminded?.Invoke(reminder);
    }
}
