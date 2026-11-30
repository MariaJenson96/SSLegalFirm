namespace CourtDiary.Core.Models;

public sealed record SignedInUser(Guid UserId, string MobileNumber, string? FullName, UserRole Role, Guid SecurityStamp);

public sealed record UserProfile(
    Guid UserId, string MobileNumber, string? FullName, string? Email, string? EnrolmentNo,
    string? PrimaryCourts, string? ChamberAddress,
    TimeOnly DigestTime, bool EmailDigest, bool PushDigest, bool EveningDigest, TimeOnly EveningTime,
    string AlertSound, UserRole Role, Guid SecurityStamp, string ConsentVersion, DateTime ConsentAt,
    DateTime CreatedAt, byte[] RowVersion);

public sealed record Court(Guid CourtId, Guid? OwnerUserId, string Name, CourtType CourtType, CourtLevel CourtLevel,
    string? District, string? State)
{
    public bool IsCustom => OwnerUserId is not null;
}

public sealed record CaseListItem(
    Guid CaseId, string CaseNumber, short? CaseYear, string? Cnr, string? CaseType, string? Stage,
    CaseStatus Status, DateOnly? NextHearingDate, string CourtName, CourtLevel CourtLevel,
    string? ClientName, string? OppositeParty)
{
    public string DisplayNumber => CaseYear is null ? CaseNumber : $"{CaseNumber}/{CaseYear}";
    public string Parties => (ClientName, OppositeParty) switch
    {
        (null, null) => "",
        (not null, null) => ClientName,
        (null, not null) => $"v. {OppositeParty}",
        _ => $"{ClientName} v. {OppositeParty}"
    };
}

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize)
{
    public int PageCount => PageSize <= 0 ? 1 : Math.Max(1, (int)Math.Ceiling(Total / (double)PageSize));
    public static PagedResult<T> Empty(int pageSize) => new([], 0, 1, pageSize);
}

public sealed record CaseQuery(CaseView View = CaseView.All, string? Search = null, Guid? CourtId = null,
    string? CaseType = null, int Page = 1, int PageSize = 25);

public sealed record CaseRecord(
    Guid CaseId, Guid CourtId, string CourtName, CourtType CourtType, CourtLevel CourtLevel,
    string CaseNumber, short? CaseYear, string? Cnr, string? CaseType, string? JudgeName, string? Stage,
    CaseStatus Status, DateOnly? FilingDate, DateOnly? DisposalDate, string? Outcome, DateOnly? NextHearingDate,
    string? Notes, DateTime UpdatedAt, byte[] RowVersion)
{
    public string DisplayNumber => CaseYear is null ? CaseNumber : $"{CaseNumber}/{CaseYear}";
}

public sealed record Party(Guid? PartyId, PartyRole Role, string Name, string? Phone, PartySide? Side, int SortOrder);

public sealed record Hearing(Guid HearingId, DateOnly HearingDate, string? Purpose, string? Proceedings,
    HearingOutcome Outcome, DateTime UpdatedAt, byte[] RowVersion);

public sealed record CaseDetail(CaseRecord Case, IReadOnlyList<Party> Parties, IReadOnlyList<Hearing> Hearings)
{
    /// <summary>The earliest hearing that is still scheduled (no proceedings yet).</summary>
    public Hearing? NextScheduled => Hearings.Where(h => h.Outcome == HearingOutcome.Scheduled)
                                             .OrderBy(h => h.HearingDate).FirstOrDefault();
    public string? ClientName => Parties.FirstOrDefault(p => p.Role == PartyRole.Client)?.Name;
    public string? OppositeParty => Parties.FirstOrDefault(p => p.Role == PartyRole.OppositeParty)?.Name;
}

/// <summary>One hearing row for Today, Pending, the print list and the digest.</summary>
public sealed record HearingListItem(
    Guid HearingId, Guid CaseId, DateOnly HearingDate, string CaseNumber, short? CaseYear,
    Guid CourtId, string CourtName, string? ClientName, string? OppositeParty, string? Stage, string? Purpose,
    string? JudgeName, HearingOutcome Outcome, string? Proceedings, byte[] RowVersion)
{
    public string DisplayNumber => CaseYear is null ? CaseNumber : $"{CaseNumber}/{CaseYear}";
    public bool IsRecorded => Outcome != HearingOutcome.Scheduled;
    public string Parties => (ClientName, OppositeParty) switch
    {
        (null, null) => "",
        (not null, null) => ClientName,
        (null, not null) => $"v. {OppositeParty}",
        _ => $"{ClientName} v. {OppositeParty}"
    };
}

public sealed record CourtGroup<T>(string CourtName, IReadOnlyList<T> Items);

public sealed record RecordProceedings(Guid HearingId, string? Proceedings, HearingOutcome Outcome,
    DateOnly? NextDate, string? NextPurpose, string? DisposalOutcome, byte[] RowVersion);

public sealed record CalendarDayCount(DateOnly Date, int HearingCount, int OpenCount);

public sealed record CalendarCell(DateOnly Date, bool InMonth, bool IsToday, bool IsSunday, int HearingCount, int OpenCount);

public sealed record TaskItem(Guid TaskId, Guid? CaseId, string? CaseNumber, string Title, TaskType TaskType,
    DateTimeOffset DueAt, bool Done, byte[] RowVersion);

public sealed record NoteSummary(Guid NoteId, string Preview, int BodyLength, DateTime CreatedAt, DateTime UpdatedAt)
{
    public string FirstLine
    {
        get
        {
            var line = Preview.Split('\n', 2)[0].TrimEnd('\r').Trim();
            return line.Length == 0 ? "(blank first line)" : line.Length > 80 ? line[..80] + "…" : line;
        }
    }
}

public sealed record Note(Guid NoteId, string Body, DateTime CreatedAt, DateTime UpdatedAt, byte[] RowVersion);

public sealed record PushSubscriptionInfo(string Endpoint, string P256dh, string Auth, string? UserAgent = null);

public sealed record PushMessage(string Title, string Body, string Url, string Tag);

public enum PushResult { Sent, Gone, Failed, Disabled }

public sealed record DigestRecipient(Guid UserId, string? FullName, string? Email, bool EmailDigest, bool PushDigest);

public sealed record DigestItems(IReadOnlyList<HearingListItem> Hearings, IReadOnlyList<TaskItem> Tasks)
{
    public bool IsEmpty => Hearings.Count == 0 && Tasks.Count == 0;
}

public sealed record DueReminder(Guid TaskId, Guid UserId, Guid? CaseId, string? CaseNumber, string Title,
    TaskType TaskType, DateTimeOffset DueAt, string? FullName, string AlertSound);

public sealed record AdminStats(int TotalUsers, int NewUsers7d, int ActiveUsers30d, int TotalCases, int HearingsToday,
    int UsersWithPush, int TotalNotes);

public sealed record AdminUserRow(Guid UserId, string MobileNumber, string? FullName, string? Email, string? EnrolmentNo,
    UserRole Role, DateTime CreatedAt, DateTime? LastSignInAt, int CaseCount, int PushCount);
