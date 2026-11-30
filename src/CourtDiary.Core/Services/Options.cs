namespace CourtDiary.Core.Services;

// Settings from the "CourtDiary" section of appsettings.json.
public class CourtDiaryOptions
{
    public const string Section = "CourtDiary";

    // Address used for links in emails.
    public string BaseUrl { get; set; } = "https://localhost:5001";

    // Version of the privacy notice that new users accept (max 10 characters).
    public string ConsentVersion { get; set; } = "2026-11";

    // These mobile numbers become Admin when they sign in.
    public string[] AdminMobiles { get; set; } = [];

    public string GrievanceOfficer { get; set; } = "Grievance Officer, Court Diary";
    public string GrievanceEmail { get; set; } = "grievance@courtdiary.example";
}
