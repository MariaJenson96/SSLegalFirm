using System.Data;
using CourtDiary.Web.Database;
using CourtDiary.Web.Forms;
using CourtDiary.Web.Models;
using Microsoft.Data.SqlClient;

namespace CourtDiary.Web.Services;

public class CaseService
{
    public static readonly string[] CommonCaseTypes =
    {
        "Writ Petition", "Civil Suit", "Original Suit", "Criminal Appeal", "Criminal Revision", "Bail Application",
        "Anticipatory Bail", "Second Appeal", "First Appeal", "Civil Revision", "Execution Petition",
        "Matrimonial", "Maintenance", "Cheque Bounce (NI Act 138)", "Consumer Complaint", "Arbitration", "Other"
    };

    private readonly SqlConnectionFactory _db;

    public CaseService(SqlConnectionFactory db)
    {
        _db = db;
    }

    // Cases page: search, filters and paging.
    public async Task<PagedResult<CaseListItem>> ListAsync(Guid userId, CaseQuery query, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Case_List");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;
        cmd.Parameters.Add("@View", SqlDbType.TinyInt).Value = (byte)query.View;
        cmd.Parameters.Add("@Search", SqlDbType.NVarChar, 100).Value = Db.Value(string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim());
        cmd.Parameters.Add("@CourtId", SqlDbType.UniqueIdentifier).Value = Db.Value(query.CourtId);
        cmd.Parameters.Add("@CaseType", SqlDbType.NVarChar, 50).Value = Db.Value(query.CaseType);
        cmd.Parameters.Add("@Page", SqlDbType.Int).Value = query.Page;
        cmd.Parameters.Add("@PageSize", SqlDbType.Int).Value = query.PageSize;

        await conn.OpenAsync(ct);
        var result = await ReadCaseListAsync(cmd, ct);
        result.Page = query.Page;
        result.PageSize = query.PageSize;
        return result;
    }

    // Court Diary menu: High Court or District Court cases of this user only.
    public async Task<PagedResult<CaseListItem>> ListByCourtLevelAsync(Guid userId, CourtLevel level, CaseView view,
        string? search, int page, CancellationToken ct)
    {
        if (level != CourtLevel.HighCourt && level != CourtLevel.DistrictCourt)
            throw new ArgumentOutOfRangeException(nameof(level));

        if (view != CaseView.Upcoming && view != CaseView.Decided && view != CaseView.Past)
            view = CaseView.Upcoming;

        search = search?.Trim();
        const int pageSize = 50;

        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Case_ListByCourtLevel");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;
        cmd.Parameters.Add("@CourtLevel", SqlDbType.TinyInt).Value = (byte)level;
        cmd.Parameters.Add("@View", SqlDbType.TinyInt).Value = (byte)view;
        cmd.Parameters.Add("@Search", SqlDbType.NVarChar, 50).Value = Db.Value(string.IsNullOrWhiteSpace(search) ? null : search);
        cmd.Parameters.Add("@Page", SqlDbType.Int).Value = page;
        cmd.Parameters.Add("@PageSize", SqlDbType.Int).Value = pageSize;

        await conn.OpenAsync(ct);
        var result = await ReadCaseListAsync(cmd, ct);
        result.Page = page;
        result.PageSize = pageSize;
        return result;
    }

    // Both list procedures return the same columns, plus TotalRows for paging.
    private static async Task<PagedResult<CaseListItem>> ReadCaseListAsync(SqlCommand cmd, CancellationToken ct)
    {
        var result = new PagedResult<CaseListItem>();
        using var reader = await Db.ReadAsync(cmd, ct);
        while (await reader.ReadAsync(ct))
        {
            result.Total = (int)reader["TotalRows"];
            result.Items.Add(new CaseListItem
            {
                CaseId = (Guid)reader["CaseId"],
                CaseNumber = (string)reader["CaseNumber"],
                CaseYear = reader["CaseYear"] as short?,
                Cnr = reader["CNR"] as string,
                CaseType = reader["CaseType"] as string,
                Stage = reader["Stage"] as string,
                Status = (CaseStatus)(byte)reader["Status"],
                NextHearingDate = Db.ToNullableDate(reader["NextHearingDate"]),
                CourtName = (string)reader["CourtName"],
                CourtLevel = (CourtLevel)(byte)reader["CourtLevel"],
                ClientName = reader["ClientName"] as string,
                OppositeParty = reader["OppositeParty"] as string
            });
        }
        return result;
    }

    // usp_Case_Get returns three result sets: the case, its parties and its hearings.
    public async Task<CaseDetail?> GetAsync(Guid userId, Guid caseId, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Case_Get");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;
        cmd.Parameters.Add("@CaseId", SqlDbType.UniqueIdentifier).Value = caseId;

        await conn.OpenAsync(ct);
        using var reader = await Db.ReadAsync(cmd, ct);

        if (!await reader.ReadAsync(ct))
            return null;

        var detail = new CaseDetail();
        detail.Case = new CaseRecord
        {
            CaseId = (Guid)reader["CaseId"],
            CourtId = (Guid)reader["CourtId"],
            CourtName = (string)reader["CourtName"],
            CourtType = (CourtType)(byte)reader["CourtType"],
            CourtLevel = (CourtLevel)(byte)reader["CourtLevel"],
            CaseNumber = (string)reader["CaseNumber"],
            CaseYear = reader["CaseYear"] as short?,
            Cnr = reader["CNR"] as string,
            CaseType = reader["CaseType"] as string,
            JudgeName = reader["JudgeName"] as string,
            Stage = reader["Stage"] as string,
            Status = (CaseStatus)(byte)reader["Status"],
            FilingDate = Db.ToNullableDate(reader["FilingDate"]),
            DisposalDate = Db.ToNullableDate(reader["DisposalDate"]),
            Outcome = reader["Outcome"] as string,
            NextHearingDate = Db.ToNullableDate(reader["NextHearingDate"]),
            Notes = reader["Notes"] as string,
            UpdatedAt = (DateTime)reader["UpdatedAt"],
            RowVersion = (byte[])reader["RowVersion"]
        };

        await reader.NextResultAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            detail.Parties.Add(new Party
            {
                PartyId = (Guid)reader["PartyId"],
                Role = (PartyRole)(byte)reader["Role"],
                Name = (string)reader["Name"],
                Phone = reader["Phone"] as string,
                Side = reader["Side"] == DBNull.Value ? null : (PartySide)(byte)reader["Side"],
                SortOrder = (int)reader["SortOrder"]
            });
        }

        await reader.NextResultAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            detail.Hearings.Add(new Hearing
            {
                HearingId = (Guid)reader["HearingId"],
                HearingDate = Db.ToDate(reader["HearingDate"]),
                Purpose = reader["Purpose"] as string,
                Proceedings = reader["Proceedings"] as string,
                Outcome = (HearingOutcome)(byte)reader["Outcome"],
                UpdatedAt = (DateTime)reader["UpdatedAt"],
                RowVersion = (byte[])reader["RowVersion"]
            });
        }

        return detail;
    }

    // Creates a new case (CaseId is null) or updates one, together with its parties.
    public async Task<Guid> SaveAsync(Guid userId, CaseForm form, CancellationToken ct)
    {
        form.CaseNumber = form.CaseNumber.Trim();
        form.Cnr = string.IsNullOrWhiteSpace(form.Cnr) ? null : form.Cnr.Trim().ToUpperInvariant();
        form.Parties = form.Parties.Where(p => !p.IsBlank).ToList();

        // The first hearing is only added for a new case. Later dates go through Record or Set next date.
        if (form.CaseId != null)
            form.NextHearingDate = null;

        // Parties go to the procedure as a table-valued parameter (dbo.PartyList).
        var parties = new DataTable();
        parties.Columns.Add("PartyId", typeof(Guid));
        parties.Columns.Add("Role", typeof(byte));
        parties.Columns.Add("Name", typeof(string));
        parties.Columns.Add("Phone", typeof(string));
        parties.Columns.Add("Side", typeof(byte));
        parties.Columns.Add("SortOrder", typeof(int));

        int sortOrder = 0;
        foreach (var p in form.Parties)
        {
            parties.Rows.Add(
                Db.Value(p.PartyId),
                (byte)p.Role,
                p.Name.Trim(),
                string.IsNullOrWhiteSpace(p.Phone) ? DBNull.Value : (object)p.Phone.Trim(),
                p.Side == null ? DBNull.Value : (object)(byte)p.Side.Value,
                sortOrder++);
        }

        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Case_Save");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;
        cmd.Parameters.Add("@CaseId", SqlDbType.UniqueIdentifier).Value = Db.Value(form.CaseId);
        cmd.Parameters.Add("@CourtId", SqlDbType.UniqueIdentifier).Value = Db.Value(form.CourtId);
        cmd.Parameters.Add("@CaseNumber", SqlDbType.NVarChar, 50).Value = form.CaseNumber;
        cmd.Parameters.Add("@CaseYear", SqlDbType.SmallInt).Value = Db.Value(form.CaseYear);
        cmd.Parameters.Add("@CNR", SqlDbType.Char, 16).Value = Db.Value(form.Cnr);
        cmd.Parameters.Add("@CaseType", SqlDbType.NVarChar, 50).Value = Db.Value(form.CaseType);
        cmd.Parameters.Add("@JudgeName", SqlDbType.NVarChar, 100).Value = Db.Value(form.JudgeName);
        cmd.Parameters.Add("@Stage", SqlDbType.NVarChar, 100).Value = Db.Value(form.Stage);
        cmd.Parameters.Add("@FilingDate", SqlDbType.Date).Value = Db.Date(form.FilingDate);
        cmd.Parameters.Add("@NextHearingDate", SqlDbType.Date).Value = Db.Date(form.NextHearingDate);
        var partiesParam = cmd.Parameters.Add("@Parties", SqlDbType.Structured);
        partiesParam.TypeName = "dbo.PartyList";
        partiesParam.Value = parties;
        cmd.Parameters.Add("@RowVersion", SqlDbType.Binary, 8).Value = Db.Value(form.RowVersion);
        var savedId = Db.AddOutput(cmd, "@SavedCaseId", SqlDbType.UniqueIdentifier);
        var rows = Db.AddOutput(cmd, "@RowsAffected", SqlDbType.Int);

        await conn.OpenAsync(ct);
        await Db.ExecuteAsync(cmd, ct);
        Db.CheckRowsAffected(rows);
        return (Guid)savedId.Value;
    }

    public async Task DisposeAsync(Guid userId, Guid caseId, DisposeForm form, byte[] rowVersion, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Case_Dispose");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;
        cmd.Parameters.Add("@CaseId", SqlDbType.UniqueIdentifier).Value = caseId;
        cmd.Parameters.Add("@DisposalDate", SqlDbType.Date).Value = Db.Date(form.DisposalDate);
        cmd.Parameters.Add("@Outcome", SqlDbType.NVarChar, 200).Value = Db.Value(form.Outcome?.Trim());
        cmd.Parameters.Add("@RowVersion", SqlDbType.Binary, 8).Value = rowVersion;
        var rows = Db.AddOutput(cmd, "@RowsAffected", SqlDbType.Int);

        await conn.OpenAsync(ct);
        await Db.ExecuteAsync(cmd, ct);
        Db.CheckRowsAffected(rows);
    }

    public async Task ArchiveAsync(Guid userId, Guid caseId, bool archive, byte[] rowVersion, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Case_Archive");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;
        cmd.Parameters.Add("@CaseId", SqlDbType.UniqueIdentifier).Value = caseId;
        cmd.Parameters.Add("@Archive", SqlDbType.Bit).Value = archive;
        cmd.Parameters.Add("@RowVersion", SqlDbType.Binary, 8).Value = rowVersion;
        var rows = Db.AddOutput(cmd, "@RowsAffected", SqlDbType.Int);

        await conn.OpenAsync(ct);
        await Db.ExecuteAsync(cmd, ct);
        Db.CheckRowsAffected(rows);
    }

    public async Task UpdateNotesAsync(Guid userId, Guid caseId, string? notes, byte[] rowVersion, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(notes))
            notes = null;

        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Case_UpdateNotes");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;
        cmd.Parameters.Add("@CaseId", SqlDbType.UniqueIdentifier).Value = caseId;
        cmd.Parameters.Add("@Notes", SqlDbType.NVarChar, -1).Value = Db.Value(notes);
        cmd.Parameters.Add("@RowVersion", SqlDbType.Binary, 8).Value = rowVersion;
        var rows = Db.AddOutput(cmd, "@RowsAffected", SqlDbType.Int);

        await conn.OpenAsync(ct);
        await Db.ExecuteAsync(cmd, ct);
        Db.CheckRowsAffected(rows);
    }

    public async Task DeleteAsync(Guid userId, Guid caseId, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Case_SoftDelete");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;
        cmd.Parameters.Add("@CaseId", SqlDbType.UniqueIdentifier).Value = caseId;

        await conn.OpenAsync(ct);
        await Db.ExecuteAsync(cmd, ct);
    }
}
