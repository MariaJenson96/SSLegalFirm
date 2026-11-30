using System.Data;
using CourtDiary.Core.Abstractions;
using CourtDiary.Core.Forms;
using CourtDiary.Core.Models;
using Microsoft.Data.SqlClient;
using Microsoft.Data.SqlClient.Server;

namespace CourtDiary.Data;

public sealed class CaseRepository(SqlConnectionFactory db) : Repository(db), ICaseRepository
{
    public async Task<PagedResult<CaseListItem>> ListAsync(Guid userId, CaseQuery q, CancellationToken ct)
    {
        var (items, total) = await ListPageAsync("dbo.usp_Case_List", p =>
        {
            p.Guid("@UserId", userId);
            p.TinyInt("@View", (byte)q.View);
            p.NVarChar("@Search", string.IsNullOrWhiteSpace(q.Search) ? null : q.Search.Trim(), 100);
            p.Guid("@CourtId", q.CourtId);
            p.NVarChar("@CaseType", q.CaseType, 50);
            p.Int("@Page", q.Page);
            p.Int("@PageSize", q.PageSize);
        }, ct);
        return new PagedResult<CaseListItem>(items, total, q.Page, q.PageSize);
    }

    public async Task<PagedResult<CaseListItem>> ListByCourtLevelAsync(Guid userId, CourtLevel level, CaseView view,
        string? search, int page, int pageSize, CancellationToken ct)
    {
        var (items, total) = await ListPageAsync("dbo.usp_Case_ListByCourtLevel", p =>
        {
            p.Guid("@UserId", userId);
            p.TinyInt("@CourtLevel", (byte)level);
            p.TinyInt("@View", (byte)view);
            p.NVarChar("@Search", string.IsNullOrWhiteSpace(search) ? null : search, 50);
            p.Int("@Page", page);
            p.Int("@PageSize", pageSize);
        }, ct);
        return new PagedResult<CaseListItem>(items, total, page, pageSize);
    }

    private async Task<(List<CaseListItem>, int)> ListPageAsync(string proc, Action<SqlParameterCollection> parameters, CancellationToken ct)
    {
        var total = 0;
        var items = await QueryAsync<CaseListItem>(proc, parameters, (SqlDataReader r) =>
        {
            int oId = r.GetOrdinal("CaseId"), oNo = r.GetOrdinal("CaseNumber"), oYear = r.GetOrdinal("CaseYear"),
                oCnr = r.GetOrdinal("CNR"), oType = r.GetOrdinal("CaseType"), oStage = r.GetOrdinal("Stage"),
                oStatus = r.GetOrdinal("Status"), oNext = r.GetOrdinal("NextHearingDate"), oCourt = r.GetOrdinal("CourtName"),
                oLevel = r.GetOrdinal("CourtLevel"), oClient = r.GetOrdinal("ClientName"), oOpp = r.GetOrdinal("OppositeParty"),
                oTotal = r.GetOrdinal("TotalRows");
            return (SqlDataReader x) =>
            {
                total = x.GetInt32(oTotal);
                return new CaseListItem(x.GetGuid(oId), x.GetString(oNo), x.Int16N(oYear), x.StrN(oCnr), x.StrN(oType),
                    x.StrN(oStage), (CaseStatus)x.GetByte(oStatus), x.DateOnlyN(oNext), x.GetString(oCourt),
                    (CourtLevel)x.GetByte(oLevel), x.StrN(oClient), x.StrN(oOpp));
            };
        }, ct);
        return (items, total);
    }

    public Task<CaseDetail?> GetAsync(Guid userId, Guid caseId, CancellationToken ct) =>
        RunAsync("dbo.usp_Case_Get", p =>
        {
            p.Guid("@UserId", userId);
            p.Guid("@CaseId", caseId);
        }, async (cmd, t) =>
        {
            await using var r = await cmd.ExecuteReaderAsync(t);
            if (!await r.ReadAsync(t)) return null;
            var c = new CaseRecord(
                r.GetGuid(r.GetOrdinal("CaseId")), r.GetGuid(r.GetOrdinal("CourtId")), r.GetString(r.GetOrdinal("CourtName")),
                (CourtType)r.GetByte(r.GetOrdinal("CourtType")), (CourtLevel)r.GetByte(r.GetOrdinal("CourtLevel")),
                r.GetString(r.GetOrdinal("CaseNumber")), r.Int16N(r.GetOrdinal("CaseYear")), r.StrN(r.GetOrdinal("CNR")),
                r.StrN(r.GetOrdinal("CaseType")), r.StrN(r.GetOrdinal("JudgeName")), r.StrN(r.GetOrdinal("Stage")),
                (CaseStatus)r.GetByte(r.GetOrdinal("Status")), r.DateOnlyN(r.GetOrdinal("FilingDate")),
                r.DateOnlyN(r.GetOrdinal("DisposalDate")), r.StrN(r.GetOrdinal("Outcome")),
                r.DateOnlyN(r.GetOrdinal("NextHearingDate")), r.StrN(r.GetOrdinal("Notes")),
                r.GetDateTime(r.GetOrdinal("UpdatedAt")), r.Bytes(r.GetOrdinal("RowVersion")));

            await r.NextResultAsync(t);
            var parties = new List<Party>();
            if (r.HasRows)
            {
                int oId = r.GetOrdinal("PartyId"), oRole = r.GetOrdinal("Role"), oName = r.GetOrdinal("Name"),
                    oPhone = r.GetOrdinal("Phone"), oSide = r.GetOrdinal("Side"), oSort = r.GetOrdinal("SortOrder");
                while (await r.ReadAsync(t))
                    parties.Add(new Party(r.GetGuid(oId), (PartyRole)r.GetByte(oRole), r.GetString(oName), r.StrN(oPhone),
                        r.IsDBNull(oSide) ? null : (PartySide)r.GetByte(oSide), r.GetInt32(oSort)));
            }

            await r.NextResultAsync(t);
            var hearings = new List<Hearing>();
            if (r.HasRows)
            {
                int oId = r.GetOrdinal("HearingId"), oDate = r.GetOrdinal("HearingDate"), oPurpose = r.GetOrdinal("Purpose"),
                    oProc = r.GetOrdinal("Proceedings"), oOut = r.GetOrdinal("Outcome"), oUpd = r.GetOrdinal("UpdatedAt"),
                    oRv = r.GetOrdinal("RowVersion");
                while (await r.ReadAsync(t))
                    hearings.Add(new Hearing(r.GetGuid(oId), r.DateOnly(oDate), r.StrN(oPurpose), r.StrN(oProc),
                        (HearingOutcome)r.GetByte(oOut), r.GetDateTime(oUpd), r.Bytes(oRv)));
            }
            return new CaseDetail(c, parties, hearings);
        }, ct);

    private static readonly SqlMetaData[] PartyListShape =
    [
        new("PartyId", SqlDbType.UniqueIdentifier),
        new("Role", SqlDbType.TinyInt),
        new("Name", SqlDbType.NVarChar, 150),
        new("Phone", SqlDbType.VarChar, 15),
        new("Side", SqlDbType.TinyInt),
        new("SortOrder", SqlDbType.Int)
    ];

    private static IEnumerable<SqlDataRecord>? PartyRows(IEnumerable<PartyForm> parties)
    {
        var rows = new List<SqlDataRecord>();
        var sort = 0;
        foreach (var p in parties)
        {
            var rec = new SqlDataRecord(PartyListShape);
            if (p.PartyId is { } id) rec.SetGuid(0, id); else rec.SetDBNull(0);
            rec.SetByte(1, (byte)p.Role);
            rec.SetString(2, p.Name.Trim());
            if (string.IsNullOrWhiteSpace(p.Phone)) rec.SetDBNull(3); else rec.SetString(3, p.Phone.Trim());
            if (p.Side is { } s) rec.SetByte(4, (byte)s); else rec.SetDBNull(4);
            rec.SetInt32(5, sort++);
            rows.Add(rec);
        }
        return rows.Count == 0 ? null : rows;     // an empty TVP must be sent as null
    }

    public Task<Guid> SaveAsync(Guid userId, CaseForm f, CancellationToken ct) =>
        RunAsync("dbo.usp_Case_Save", p =>
        {
            p.Guid("@UserId", userId);
            p.Guid("@CaseId", f.CaseId);
            p.Guid("@CourtId", f.CourtId);
            p.NVarChar("@CaseNumber", f.CaseNumber, 50);
            p.SmallInt("@CaseYear", f.CaseYear);
            p.Char("@CNR", f.Cnr, 16);
            p.NVarChar("@CaseType", f.CaseType, 50);
            p.NVarChar("@JudgeName", f.JudgeName, 100);
            p.NVarChar("@Stage", f.Stage, 100);
            p.Date("@FilingDate", f.FilingDate);
            p.Date("@NextHearingDate", f.NextHearingDate);
            p.Add(new SqlParameter("@Parties", SqlDbType.Structured) { TypeName = "dbo.PartyList", Value = PartyRows(f.Parties) });
            p.RowVersion(f.RowVersion);
            p.OutGuid("@SavedCaseId");
            p.Add("@RowsAffected", SqlDbType.Int).Direction = ParameterDirection.Output;
        }, async (cmd, t) =>
        {
            await cmd.ExecuteNonQueryAsync(t);
            if ((int)cmd.Parameters["@RowsAffected"].Value == 0) throw new ConcurrencyException();
            return (Guid)cmd.Parameters["@SavedCaseId"].Value;
        }, ct);

    public Task DisposeAsync(Guid userId, Guid caseId, DateOnly disposalDate, string? outcome, byte[] rowVersion, CancellationToken ct) =>
        RunConcurrentAsync("dbo.usp_Case_Dispose", p =>
        {
            p.Guid("@UserId", userId);
            p.Guid("@CaseId", caseId);
            p.Date("@DisposalDate", disposalDate);
            p.NVarChar("@Outcome", outcome, 200);
            p.RowVersion(rowVersion);
        }, ct);

    public Task ArchiveAsync(Guid userId, Guid caseId, bool archive, byte[] rowVersion, CancellationToken ct) =>
        RunConcurrentAsync("dbo.usp_Case_Archive", p =>
        {
            p.Guid("@UserId", userId);
            p.Guid("@CaseId", caseId);
            p.Bit("@Archive", archive);
            p.RowVersion(rowVersion);
        }, ct);

    public Task UpdateNotesAsync(Guid userId, Guid caseId, string? notes, byte[] rowVersion, CancellationToken ct) =>
        RunConcurrentAsync("dbo.usp_Case_UpdateNotes", p =>
        {
            p.Guid("@UserId", userId);
            p.Guid("@CaseId", caseId);
            p.NVarChar("@Notes", notes, -1);
            p.RowVersion(rowVersion);
        }, ct);

    public Task DeleteAsync(Guid userId, Guid caseId, CancellationToken ct) =>
        RunAsync("dbo.usp_Case_SoftDelete", p =>
        {
            p.Guid("@UserId", userId);
            p.Guid("@CaseId", caseId);
        }, ct);
}

public sealed class HearingRepository(SqlConnectionFactory db) : Repository(db), IHearingRepository
{
    internal static Func<SqlDataReader, HearingListItem> HearingMapper(SqlDataReader r)
    {
        int oId = r.GetOrdinal("HearingId"), oCase = r.GetOrdinal("CaseId"), oDate = r.GetOrdinal("HearingDate"),
            oNo = r.GetOrdinal("CaseNumber"), oYear = r.GetOrdinal("CaseYear"), oCourtId = r.GetOrdinal("CourtId"),
            oCourt = r.GetOrdinal("CourtName"), oClient = r.GetOrdinal("ClientName"), oOpp = r.GetOrdinal("OppositeParty"),
            oStage = r.GetOrdinal("Stage"), oPurpose = r.GetOrdinal("Purpose"), oJudge = r.GetOrdinal("JudgeName"),
            oOut = r.GetOrdinal("Outcome"), oProc = r.GetOrdinal("Proceedings"), oRv = r.GetOrdinal("RowVersion");
        return (SqlDataReader x) => new HearingListItem(x.GetGuid(oId), x.GetGuid(oCase), x.DateOnly(oDate), x.GetString(oNo), x.Int16N(oYear),
            x.GetGuid(oCourtId), x.GetString(oCourt), x.StrN(oClient), x.StrN(oOpp), x.StrN(oStage), x.StrN(oPurpose),
            x.StrN(oJudge), (HearingOutcome)x.GetByte(oOut), x.StrN(oProc), x.Bytes(oRv));
    }

    public async Task<IReadOnlyList<HearingListItem>> ListByDateAsync(Guid userId, DateOnly date, CancellationToken ct) =>
        await QueryAsync("dbo.usp_Hearing_ListByDate", p =>
        {
            p.Guid("@UserId", userId);
            p.Date("@HearingDate", date);
        }, HearingMapper, ct);

    public async Task<IReadOnlyList<HearingListItem>> ListPendingAsync(Guid userId, CancellationToken ct) =>
        await QueryAsync("dbo.usp_Hearing_ListPending", p => p.Guid("@UserId", userId), HearingMapper, ct);

    public Task RecordProceedingsAsync(Guid userId, RecordProceedings c, CancellationToken ct) =>
        RunConcurrentAsync("dbo.usp_Hearing_RecordProceedings", p =>
        {
            p.Guid("@UserId", userId);
            p.Guid("@HearingId", c.HearingId);
            p.NVarChar("@Proceedings", c.Proceedings, 2000);
            p.TinyInt("@Outcome", (byte)c.Outcome);
            p.Date("@NextHearingDate", c.NextDate);
            p.NVarChar("@NextPurpose", c.NextPurpose, 100);
            p.NVarChar("@DisposalOutcome", c.DisposalOutcome, 200);
            p.RowVersion(c.RowVersion);
        }, ct);

    public Task RescheduleAsync(Guid userId, Guid hearingId, DateOnly newDate, string? reason, byte[] rowVersion, CancellationToken ct) =>
        RunConcurrentAsync("dbo.usp_Hearing_Reschedule", p =>
        {
            p.Guid("@UserId", userId);
            p.Guid("@HearingId", hearingId);
            p.Date("@NewDate", newDate);
            p.NVarChar("@Reason", reason, 200);
            p.RowVersion(rowVersion);
        }, ct);

    public Task<int> BulkShiftAsync(Guid userId, DateOnly fromDate, DateOnly toDate, string? reason, CancellationToken ct) =>
        RunAsync("dbo.usp_Hearing_BulkShift", p =>
        {
            p.Guid("@UserId", userId);
            p.Date("@FromDate", fromDate);
            p.Date("@ToDate", toDate);
            p.NVarChar("@Reason", reason, 200);
            p.Add("@Shifted", SqlDbType.Int).Direction = ParameterDirection.Output;
        }, async (cmd, t) =>
        {
            await cmd.ExecuteNonQueryAsync(t);
            return (int)cmd.Parameters["@Shifted"].Value;
        }, ct);

    public Task ScheduleAsync(Guid userId, Guid caseId, DateOnly date, string? purpose, CancellationToken ct) =>
        RunAsync("dbo.usp_Hearing_Schedule", p =>
        {
            p.Guid("@UserId", userId);
            p.Guid("@CaseId", caseId);
            p.Date("@HearingDate", date);
            p.NVarChar("@Purpose", purpose, 100);
        }, ct);

    public async Task<IReadOnlyList<CalendarDayCount>> MonthCountsAsync(Guid userId, DateOnly monthStart, CancellationToken ct) =>
        await QueryAsync<CalendarDayCount>("dbo.usp_Calendar_MonthCounts", p =>
        {
            p.Guid("@UserId", userId);
            p.Date("@MonthStart", monthStart);
        }, (SqlDataReader r) =>
        {
            int oDate = r.GetOrdinal("HearingDate"), oCount = r.GetOrdinal("HearingCount"), oOpen = r.GetOrdinal("OpenCount");
            return (SqlDataReader x) => new CalendarDayCount(x.DateOnly(oDate), x.GetInt32(oCount), x.GetInt32(oOpen));
        }, ct);
}
