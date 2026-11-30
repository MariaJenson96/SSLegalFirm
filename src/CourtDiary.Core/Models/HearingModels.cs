namespace CourtDiary.Core.Models;

public class Hearing
{
    public Guid HearingId { get; set; }
    public DateOnly HearingDate { get; set; }
    public string? Purpose { get; set; }
    public string? Proceedings { get; set; }
    public HearingOutcome Outcome { get; set; }
    public DateTime UpdatedAt { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

// A hearing row as shown on Today, Pending, the print page and the daily list.
public class HearingListItem
{
    public Guid HearingId { get; set; }
    public Guid CaseId { get; set; }
    public DateOnly HearingDate { get; set; }
    public string CaseNumber { get; set; } = "";
    public short? CaseYear { get; set; }
    public Guid CourtId { get; set; }
    public string CourtName { get; set; } = "";
    public string? ClientName { get; set; }
    public string? OppositeParty { get; set; }
    public string? Stage { get; set; }
    public string? Purpose { get; set; }
    public string? JudgeName { get; set; }
    public HearingOutcome Outcome { get; set; }
    public string? Proceedings { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public string DisplayNumber => CaseFormat.Number(CaseNumber, CaseYear);
    public string Parties => CaseFormat.Parties(ClientName, OppositeParty);
    public bool IsRecorded => Outcome != HearingOutcome.Scheduled;
}

public class CourtGroup
{
    public string CourtName { get; set; } = "";
    public List<HearingListItem> Items { get; set; } = [];
}

public class RecordProceedings
{
    public Guid HearingId { get; set; }
    public string? Proceedings { get; set; }
    public HearingOutcome Outcome { get; set; }
    public DateOnly? NextDate { get; set; }
    public string? NextPurpose { get; set; }
    public string? DisposalOutcome { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public class CalendarDayCount
{
    public DateOnly Date { get; set; }
    public int HearingCount { get; set; }
    public int OpenCount { get; set; }
}

public class CalendarCell
{
    public DateOnly Date { get; set; }
    public bool InMonth { get; set; }
    public bool IsToday { get; set; }
    public bool IsSunday { get; set; }
    public int HearingCount { get; set; }
    public int OpenCount { get; set; }
}
