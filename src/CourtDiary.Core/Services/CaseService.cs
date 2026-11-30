using CourtDiary.Core.Abstractions;
using CourtDiary.Core.Forms;
using CourtDiary.Core.Models;

namespace CourtDiary.Core.Services;

public sealed class CaseService(ICaseRepository cases, ICourtRepository courts)
{
    public static readonly string[] CommonCaseTypes =
    [
        "Writ Petition", "Civil Suit", "Original Suit", "Criminal Appeal", "Criminal Revision", "Bail Application",
        "Anticipatory Bail", "Second Appeal", "First Appeal", "Civil Revision", "Execution Petition",
        "Matrimonial", "Maintenance", "Cheque Bounce (NI Act 138)", "Consumer Complaint", "Arbitration", "Other"
    ];

    public Task<PagedResult<CaseListItem>> ListAsync(Guid userId, CaseQuery query, CancellationToken ct) =>
        cases.ListAsync(userId, query, ct);

    /// <summary>Court Diary menu: only High Court (1) or District Court (2) cases of the signed-in user.</summary>
    public Task<PagedResult<CaseListItem>> ListByCourtLevelAsync(Guid userId, CourtLevel level, CaseView view, string? search,
        int page, CancellationToken ct)
    {
        if (level is not (CourtLevel.HighCourt or CourtLevel.DistrictCourt))
            throw new ArgumentOutOfRangeException(nameof(level));
        if (view is not (CaseView.Upcoming or CaseView.Decided or CaseView.Past))
            view = CaseView.Upcoming;
        return cases.ListByCourtLevelAsync(userId, level, view, search?.Trim(), page, 50, ct);
    }

    public Task<CaseDetail?> GetAsync(Guid userId, Guid caseId, CancellationToken ct) => cases.GetAsync(userId, caseId, ct);

    public Task<Guid> SaveAsync(Guid userId, CaseForm form, CancellationToken ct)
    {
        form.CaseNumber = form.CaseNumber.Trim();
        form.Cnr = string.IsNullOrWhiteSpace(form.Cnr) ? null : form.Cnr.Trim().ToUpperInvariant();
        form.Parties = form.Parties.Where(p => !string.IsNullOrWhiteSpace(p.Name) || !string.IsNullOrWhiteSpace(p.Phone)).ToList();
        if (form.CaseId is not null) form.NextHearingDate = null;
        return cases.SaveAsync(userId, form, ct);
    }

    public Task DisposeAsync(Guid userId, Guid caseId, DisposeForm form, byte[] rowVersion, CancellationToken ct) =>
        cases.DisposeAsync(userId, caseId, form.DisposalDate!.Value, form.Outcome?.Trim(), rowVersion, ct);

    public Task ArchiveAsync(Guid userId, Guid caseId, bool archive, byte[] rowVersion, CancellationToken ct) =>
        cases.ArchiveAsync(userId, caseId, archive, rowVersion, ct);

    public Task UpdateNotesAsync(Guid userId, Guid caseId, string? notes, byte[] rowVersion, CancellationToken ct) =>
        cases.UpdateNotesAsync(userId, caseId, string.IsNullOrWhiteSpace(notes) ? null : notes, rowVersion, ct);

    public Task DeleteAsync(Guid userId, Guid caseId, CancellationToken ct) => cases.DeleteAsync(userId, caseId, ct);

    public Task<IReadOnlyList<Court>> ListCourtsAsync(Guid userId, CancellationToken ct) => courts.ListAsync(userId, false, ct);

    public Task<Guid> AddCustomCourtAsync(Guid userId, CourtForm form, CancellationToken ct) =>
        courts.CreateAsync(userId, false, form, ct);
}
