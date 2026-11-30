using System.Data;
using CourtDiary.Web.Database;
using CourtDiary.Web.Forms;
using CourtDiary.Web.Models;
using Microsoft.Data.SqlClient;

namespace CourtDiary.Web.Services;

public class HearingService
{
    private readonly SqlConnectionFactory _db;

    public HearingService(SqlConnectionFactory db)
    {
        _db = db;
    }

    public async Task<List<HearingListItem>> ListByDateAsync(Guid userId, DateOnly date, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Hearing_ListByDate");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;
        cmd.Parameters.Add("@HearingDate", SqlDbType.Date).Value = Db.Date(date);

        await conn.OpenAsync(ct);
        using var reader = await Db.ReadAsync(cmd, ct);
        return await ReadHearingsAsync(reader, ct);
    }

    // Past hearings with no proceedings entered yet.
    public async Task<List<HearingListItem>> ListPendingAsync(Guid userId, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Hearing_ListPending");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;

        await conn.OpenAsync(ct);
        using var reader = await Db.ReadAsync(cmd, ct);
        return await ReadHearingsAsync(reader, ct);
    }

    // Also used by DigestService for the daily list.
    public static async Task<List<HearingListItem>> ReadHearingsAsync(SqlDataReader reader, CancellationToken ct)
    {
        var list = new List<HearingListItem>();
        while (await reader.ReadAsync(ct))
        {
            list.Add(new HearingListItem
            {
                HearingId = (Guid)reader["HearingId"],
                CaseId = (Guid)reader["CaseId"],
                HearingDate = Db.ToDate(reader["HearingDate"]),
                CaseNumber = (string)reader["CaseNumber"],
                CaseYear = reader["CaseYear"] as short?,
                CourtId = (Guid)reader["CourtId"],
                CourtName = (string)reader["CourtName"],
                ClientName = reader["ClientName"] as string,
                OppositeParty = reader["OppositeParty"] as string,
                Stage = reader["Stage"] as string,
                Purpose = reader["Purpose"] as string,
                JudgeName = reader["JudgeName"] as string,
                Outcome = (HearingOutcome)(byte)reader["Outcome"],
                Proceedings = reader["Proceedings"] as string,
                RowVersion = (byte[])reader["RowVersion"]
            });
        }
        return list;
    }

    // Closes the hearing, adds the next one and updates the case (one transaction in the procedure).
    public Task RecordAsync(Guid userId, RecordProceedingsForm form, CancellationToken ct)
    {
        return RecordAsync(userId, form.ToCommand(), ct);
    }

    public async Task RecordAsync(Guid userId, RecordProceedings command, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Hearing_RecordProceedings");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;
        cmd.Parameters.Add("@HearingId", SqlDbType.UniqueIdentifier).Value = command.HearingId;
        cmd.Parameters.Add("@Proceedings", SqlDbType.NVarChar, 2000).Value = Db.Value(command.Proceedings);
        cmd.Parameters.Add("@Outcome", SqlDbType.TinyInt).Value = (byte)command.Outcome;
        cmd.Parameters.Add("@NextHearingDate", SqlDbType.Date).Value = Db.Date(command.NextDate);
        cmd.Parameters.Add("@NextPurpose", SqlDbType.NVarChar, 100).Value = Db.Value(command.NextPurpose);
        cmd.Parameters.Add("@DisposalOutcome", SqlDbType.NVarChar, 200).Value = Db.Value(command.DisposalOutcome);
        cmd.Parameters.Add("@RowVersion", SqlDbType.Binary, 8).Value = command.RowVersion;
        var rows = Db.AddOutput(cmd, "@RowsAffected", SqlDbType.Int);

        await conn.OpenAsync(ct);
        await Db.ExecuteAsync(cmd, ct);
        Db.CheckRowsAffected(rows);
    }

    // Postpone or advance one hearing. The old date stays in the history as "Rescheduled".
    public async Task RescheduleAsync(Guid userId, Guid hearingId, RescheduleForm form, byte[] rowVersion, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Hearing_Reschedule");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;
        cmd.Parameters.Add("@HearingId", SqlDbType.UniqueIdentifier).Value = hearingId;
        cmd.Parameters.Add("@NewDate", SqlDbType.Date).Value = Db.Date(form.NewDate);
        cmd.Parameters.Add("@Reason", SqlDbType.NVarChar, 200).Value = Db.Value(form.Reason?.Trim());
        cmd.Parameters.Add("@RowVersion", SqlDbType.Binary, 8).Value = rowVersion;
        var rows = Db.AddOutput(cmd, "@RowsAffected", SqlDbType.Int);

        await conn.OpenAsync(ct);
        await Db.ExecuteAsync(cmd, ct);
        Db.CheckRowsAffected(rows);
    }

    // Court holiday or strike: move every scheduled hearing of one date. Returns how many moved.
    public async Task<int> BulkShiftAsync(Guid userId, BulkShiftForm form, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Hearing_BulkShift");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;
        cmd.Parameters.Add("@FromDate", SqlDbType.Date).Value = Db.Date(form.FromDate);
        cmd.Parameters.Add("@ToDate", SqlDbType.Date).Value = Db.Date(form.ToDate);
        cmd.Parameters.Add("@Reason", SqlDbType.NVarChar, 200).Value = Db.Value(form.Reason?.Trim());
        var shifted = Db.AddOutput(cmd, "@Shifted", SqlDbType.Int);

        await conn.OpenAsync(ct);
        await Db.ExecuteAsync(cmd, ct);
        return (int)shifted.Value;
    }

    // Adds a hearing to a case that has no date yet ("Date awaited").
    public async Task ScheduleAsync(Guid userId, Guid caseId, DateOnly date, string? purpose, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Hearing_Schedule");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;
        cmd.Parameters.Add("@CaseId", SqlDbType.UniqueIdentifier).Value = caseId;
        cmd.Parameters.Add("@HearingDate", SqlDbType.Date).Value = Db.Date(date);
        cmd.Parameters.Add("@Purpose", SqlDbType.NVarChar, 100).Value = Db.Value(purpose);

        await conn.OpenAsync(ct);
        await Db.ExecuteAsync(cmd, ct);
    }

    public static List<CourtGroup> GroupByCourt(IEnumerable<HearingListItem> hearings)
    {
        var groups = new List<CourtGroup>();
        foreach (var g in hearings.GroupBy(h => h.CourtName).OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase))
        {
            groups.Add(new CourtGroup
            {
                CourtName = g.Key,
                Items = g.OrderBy(h => h.CaseNumber).ToList()
            });
        }
        return groups;
    }
}
