namespace CourtDiary.Web.BackgroundJobs;

// Settings from the "Jobs" section of appsettings.json.
public class JobOptions
{
    public bool Enabled { get; set; } = true;
    public int DigestMinutes { get; set; } = 15;
    public int ReminderSeconds { get; set; } = 60;
    public int PurgeHourIst { get; set; } = 2;
    public int PurgeAfterDays { get; set; } = 30;
}
