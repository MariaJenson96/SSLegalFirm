namespace CourtDiary.Core.Models;

public class Court
{
    public Guid CourtId { get; set; }
    public Guid? OwnerUserId { get; set; }   // null for courts in the system list
    public string Name { get; set; } = "";
    public CourtType CourtType { get; set; }
    public CourtLevel CourtLevel { get; set; }
    public string? District { get; set; }
    public string? State { get; set; }

    public bool IsCustom => OwnerUserId != null;
}

public class CaseListItem
{
    public Guid CaseId { get; set; }
    public string CaseNumber { get; set; } = "";
    public short? CaseYear { get; set; }
    public string? Cnr { get; set; }
    public string? CaseType { get; set; }
    public string? Stage { get; set; }
    public CaseStatus Status { get; set; }
    public DateOnly? NextHearingDate { get; set; }
    public string CourtName { get; set; } = "";
    public CourtLevel CourtLevel { get; set; }
    public string? ClientName { get; set; }
    public string? OppositeParty { get; set; }

    public string DisplayNumber => CaseFormat.Number(CaseNumber, CaseYear);
    public string Parties => CaseFormat.Parties(ClientName, OppositeParty);
}

public class CaseQuery
{
    public CaseView View { get; set; } = CaseView.All;
    public string? Search { get; set; }
    public Guid? CourtId { get; set; }
    public string? CaseType { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}

public class PagedResult<T>
{
    public List<T> Items { get; set; } = [];
    public int Total { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;

    public int PageCount => PageSize <= 0 ? 1 : Math.Max(1, (int)Math.Ceiling(Total / (double)PageSize));
}

public class CaseRecord
{
    public Guid CaseId { get; set; }
    public Guid CourtId { get; set; }
    public string CourtName { get; set; } = "";
    public CourtType CourtType { get; set; }
    public CourtLevel CourtLevel { get; set; }
    public string CaseNumber { get; set; } = "";
    public short? CaseYear { get; set; }
    public string? Cnr { get; set; }
    public string? CaseType { get; set; }
    public string? JudgeName { get; set; }
    public string? Stage { get; set; }
    public CaseStatus Status { get; set; }
    public DateOnly? FilingDate { get; set; }
    public DateOnly? DisposalDate { get; set; }
    public string? Outcome { get; set; }
    public DateOnly? NextHearingDate { get; set; }
    public string? Notes { get; set; }
    public DateTime UpdatedAt { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public string DisplayNumber => CaseFormat.Number(CaseNumber, CaseYear);
}

public class Party
{
    public Guid? PartyId { get; set; }
    public PartyRole Role { get; set; }
    public string Name { get; set; } = "";
    public string? Phone { get; set; }
    public PartySide? Side { get; set; }
    public int SortOrder { get; set; }
}

public class CaseDetail
{
    public CaseRecord Case { get; set; } = new();
    public List<Party> Parties { get; set; } = [];
    public List<Hearing> Hearings { get; set; } = [];

    // The earliest hearing that has no proceedings yet.
    public Hearing? NextScheduled =>
        Hearings.Where(h => h.Outcome == HearingOutcome.Scheduled).OrderBy(h => h.HearingDate).FirstOrDefault();

    public string? ClientName => Parties.FirstOrDefault(p => p.Role == PartyRole.Client)?.Name;
    public string? OppositeParty => Parties.FirstOrDefault(p => p.Role == PartyRole.OppositeParty)?.Name;
}

public static class CaseFormat
{
    public static string Number(string caseNumber, short? year)
    {
        if (year == null)
            return caseNumber;
        return caseNumber + "/" + year;
    }

    public static string Parties(string? client, string? opposite)
    {
        if (client != null && opposite != null)
            return client + " v. " + opposite;
        if (client != null)
            return client;
        if (opposite != null)
            return "v. " + opposite;
        return "";
    }
}
