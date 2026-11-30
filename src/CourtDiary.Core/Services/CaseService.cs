using CourtDiary.Core.Abstractions;
using CourtDiary.Core.Forms;
using CourtDiary.Core.Models;

namespace CourtDiary.Core.Services;

public class CaseService
{
    public static readonly string[] CommonCaseTypes =
    {
        "Writ Petition", "Civil Suit", "Original Suit", "Criminal Appeal", "Criminal Revision", "Bail Application",
        "Anticipatory Bail", "Second Appeal", "First Appeal", "Civil Revision", "Execution Petition",
        "Matrimonial", "Maintenance", "Cheque Bounce (NI Act 138)", "Consumer Complaint", "Arbitration", "Other"
    };

    private readonly ICaseRepository _cases;
    private readonly ICourtRepository _courts;

    public CaseService(ICaseRepository cases, ICourtRepository courts)
    {
        _cases = cases;
        _courts = courts;
    }

    public Task<PagedResult<CaseListItem>> ListAsync(Guid userId, CaseQuery query, CancellationToken ct)
    {
        return _cases.ListAsync(userId, query, ct);
    }

    // Court Diary menu: High Court or District Court cases of this user only.
    public Task<PagedResult<CaseListItem>> ListByCourtLevelAsync(Guid userId, CourtLevel level, CaseView view,
        string? search, int page, CancellationToken ct)
    {
        if (level != CourtLevel.HighCourt && level != CourtLevel.DistrictCourt)
            throw new ArgumentOutOfRangeException(nameof(level));

        if (view != CaseView.Upcoming && view != CaseView.Decided && view != CaseView.Past)
            view = CaseView.Upcoming;

        return _cases.ListByCourtLevelAsync(userId, level, view, search?.Trim(), page, 50, ct);
    }

    public Task<CaseDetail?> GetAsync(Guid userId, Guid caseId, CancellationToken ct)
    {
        return _cases.GetAsync(userId, caseId, ct);
    }

    public Task<Guid> SaveAsync(Guid userId, CaseForm form, CancellationToken ct)
    {
        form.CaseNumber = form.CaseNumber.Trim();
        form.Cnr = string.IsNullOrWhiteSpace(form.Cnr) ? null : form.Cnr.Trim().ToUpperInvariant();
        form.Parties = form.Parties.Where(p => !p.IsBlank).ToList();

        // The first hearing is only added for a new case. Later dates go through Record or Set next date.
        if (form.CaseId != null)
            form.NextHearingDate = null;

        return _cases.SaveAsync(userId, form, ct);
    }

    public Task DisposeAsync(Guid userId, Guid caseId, DisposeForm form, byte[] rowVersion, CancellationToken ct)
    {
        return _cases.DisposeAsync(userId, caseId, form.DisposalDate!.Value, form.Outcome?.Trim(), rowVersion, ct);
    }

    public Task ArchiveAsync(Guid userId, Guid caseId, bool archive, byte[] rowVersion, CancellationToken ct)
    {
        return _cases.ArchiveAsync(userId, caseId, archive, rowVersion, ct);
    }

    public Task UpdateNotesAsync(Guid userId, Guid caseId, string? notes, byte[] rowVersion, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(notes))
            notes = null;
        return _cases.UpdateNotesAsync(userId, caseId, notes, rowVersion, ct);
    }

    public Task DeleteAsync(Guid userId, Guid caseId, CancellationToken ct)
    {
        return _cases.DeleteAsync(userId, caseId, ct);
    }

    public Task<List<Court>> ListCourtsAsync(Guid userId, CancellationToken ct)
    {
        return _courts.ListAsync(userId, false, ct);
    }

    public Task<Guid> AddCustomCourtAsync(Guid userId, CourtForm form, CancellationToken ct)
    {
        return _courts.CreateAsync(userId, false, form, ct);
    }
}
