namespace CourtDiary.Core.Models;

public class SignedInUser
{
    public Guid UserId { get; set; }
    public string MobileNumber { get; set; } = "";
    public string? FullName { get; set; }
    public UserRole Role { get; set; }
    public Guid SecurityStamp { get; set; }
}

public class UserProfile
{
    public Guid UserId { get; set; }
    public string MobileNumber { get; set; } = "";
    public string? FullName { get; set; }
    public string? Email { get; set; }
    public string? EnrolmentNo { get; set; }
    public string? PrimaryCourts { get; set; }
    public string? ChamberAddress { get; set; }
    public TimeOnly DigestTime { get; set; }
    public bool EmailDigest { get; set; }
    public bool PushDigest { get; set; }
    public bool EveningDigest { get; set; }
    public TimeOnly EveningTime { get; set; }
    public string AlertSound { get; set; } = "chime";
    public UserRole Role { get; set; }
    public Guid SecurityStamp { get; set; }
    public string ConsentVersion { get; set; } = "";
    public DateTime ConsentAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public class AdminStats
{
    public int TotalUsers { get; set; }
    public int NewUsers7d { get; set; }
    public int ActiveUsers30d { get; set; }
    public int TotalCases { get; set; }
    public int HearingsToday { get; set; }
    public int UsersWithPush { get; set; }
    public int TotalNotes { get; set; }
}

public class AdminUserRow
{
    public Guid UserId { get; set; }
    public string MobileNumber { get; set; } = "";
    public string? FullName { get; set; }
    public string? Email { get; set; }
    public string? EnrolmentNo { get; set; }
    public UserRole Role { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastSignInAt { get; set; }
    public int CaseCount { get; set; }
    public int PushCount { get; set; }
}
