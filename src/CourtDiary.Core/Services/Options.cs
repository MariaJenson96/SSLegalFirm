namespace CourtDiary.Core.Services;

public sealed class CourtDiaryOptions
{
    public const string Section = "CourtDiary";

    /// <summary>Public address used in email links, for example https://app.courtdiary.in.</summary>
    public string BaseUrl { get; set; } = "https://localhost:5001";

    /// <summary>Version of the privacy notice users consent to at sign-up (max 10 characters).</summary>
    public string ConsentVersion { get; set; } = "2026-11";

    /// <summary>Mobile numbers that are made Admin when they sign in.</summary>
    public string[] AdminMobiles { get; set; } = [];

    public string GrievanceOfficer { get; set; } = "Grievance Officer, Court Diary";
    public string GrievanceEmail { get; set; } = "grievance@courtdiary.example";
}
