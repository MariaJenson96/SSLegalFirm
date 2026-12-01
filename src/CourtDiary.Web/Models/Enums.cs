namespace CourtDiary.Web.Models;

public enum UserRole : byte { Advocate = 1, Admin = 9 }
public enum CaseStatus : byte { Active = 1, Disposed = 2, Archived = 3 }
public enum HearingOutcome : byte { Scheduled = 0, Held = 1, Adjourned = 2, Rescheduled = 3, Disposed = 4 }

public enum CourtType : byte
{
    HighCourt = 1, District = 2, Sessions = 3, Civil = 4, Magistrate = 5,
    Family = 6, ConsumerCommission = 7, Tribunal = 8
}

public enum CourtLevel : byte { HighCourt = 1, DistrictCourt = 2, Other = 3 }
public enum PartyRole : byte { Client = 1, OppositeParty = 2, OpposingCounsel = 3 }
public enum PartySide : byte { Petitioner = 1, Respondent = 2 }
public enum TaskType : byte { Filing = 1, BailApplication = 2, ClientMeeting = 3, Other = 9 }

// Filters on the Cases page. Upcoming, Decided and Past are also used by the Court Diary menu.
public enum CaseView : byte { All = 0, Upcoming = 1, Decided = 2, Past = 3, DateAwaited = 4, Archived = 5 }
public enum TaskView : byte { Open = 0, DueToday = 1, Upcoming = 2, Done = 3 }
public enum NotificationKind : byte { MorningDigest = 1, EveningDigest = 2, TaskReminder = 3 }

// Stored in NotificationLog.Channel. (2 was web push, which has been removed.)
public enum NotificationChannel : byte { None = 0, Email = 1, InApp = 4 }
public enum NotificationStatus : byte { Sent = 1, Failed = 2, NothingToSend = 3 }

public static class EnumLabels
{
    public static string Label(this CourtType t) => t switch
    {
        CourtType.HighCourt => "High Court",
        CourtType.District => "District Court",
        CourtType.Sessions => "Sessions Court",
        CourtType.Civil => "Civil Court",
        CourtType.Magistrate => "Magistrate Court",
        CourtType.Family => "Family Court",
        CourtType.ConsumerCommission => "Consumer Commission",
        CourtType.Tribunal => "Tribunal",
        _ => t.ToString()
    };

    public static string Label(this CourtLevel l) => l switch
    {
        CourtLevel.HighCourt => "High Court",
        CourtLevel.DistrictCourt => "District Court",
        _ => "Other courts"
    };

    public static string Label(this CaseStatus s) => s switch
    {
        CaseStatus.Active => "Active",
        CaseStatus.Disposed => "Disposed",
        CaseStatus.Archived => "Archived",
        _ => s.ToString()
    };

    public static string Label(this HearingOutcome o) => o switch
    {
        HearingOutcome.Scheduled => "Scheduled",
        HearingOutcome.Held => "Held",
        HearingOutcome.Adjourned => "Adjourned",
        HearingOutcome.Rescheduled => "Rescheduled",
        HearingOutcome.Disposed => "Disposed",
        _ => o.ToString()
    };

    public static string Label(this PartyRole r) => r switch
    {
        PartyRole.Client => "Client",
        PartyRole.OppositeParty => "Opposite party",
        PartyRole.OpposingCounsel => "Opposing counsel",
        _ => r.ToString()
    };

    public static string Label(this PartySide s) => s == PartySide.Petitioner ? "Petitioner" : "Respondent";

    public static string Label(this TaskType t) => t switch
    {
        TaskType.Filing => "Filing",
        TaskType.BailApplication => "Bail application",
        TaskType.ClientMeeting => "Client meeting",
        _ => "Other"
    };

    public static string Label(this CaseView v) => v switch
    {
        CaseView.All => "All",
        CaseView.Upcoming => "Upcoming",
        CaseView.Decided => "Decided",
        CaseView.Past => "Past",
        CaseView.DateAwaited => "Date awaited",
        CaseView.Archived => "Archived",
        _ => v.ToString()
    };
}
