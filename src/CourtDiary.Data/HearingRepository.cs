using System.Data;
using CourtDiary.Core.Abstractions;
using CourtDiary.Core.Models;
using Microsoft.Data.SqlClient;

namespace CourtDiary.Data;

public class HearingRepository : IHearingRepository
{
    private readonly SqlConnectionFactory _db;

    public HearingRepository(SqlConnectionFactory db)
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

    public async Task<List<HearingListItem>> ListPendingAsync(Guid userId, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Hearing_ListPending");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;

        await conn.OpenAsync(ct);
        using var reader = await Db.ReadAsync(cmd, ct);
        return await ReadHearingsAsync(reader, ct);
    }

    // Also used by NotificationRepository for the daily list.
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

    public async Task RecordProceedingsAsync(Guid userId, RecordProceedings command, CancellationToken ct)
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

    public async Task RescheduleAsync(Guid userId, Guid hearingId, DateOnly newDate, string? reason, byte[] rowVersion, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Hearing_Reschedule");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;
        cmd.Parameters.Add("@HearingId", SqlDbType.UniqueIdentifier).Value = hearingId;
        cmd.Parameters.Add("@NewDate", SqlDbType.Date).Value = Db.Date(newDate);
        cmd.Parameters.Add("@Reason", SqlDbType.NVarChar, 200).Value = Db.Value(reason);
        cmd.Parameters.Add("@RowVersion", SqlDbType.Binary, 8).Value = rowVersion;
        var rows = Db.AddOutput(cmd, "@RowsAffected", SqlDbType.Int);

        await conn.OpenAsync(ct);
        await Db.ExecuteAsync(cmd, ct);
        Db.CheckRowsAffected(rows);
    }

    public async Task<int> BulkShiftAsync(Guid userId, DateOnly fromDate, DateOnly toDate, string? reason, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Hearing_BulkShift");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;
        cmd.Parameters.Add("@FromDate", SqlDbType.Date).Value = Db.Date(fromDate);
        cmd.Parameters.Add("@ToDate", SqlDbType.Date).Value = Db.Date(toDate);
        cmd.Parameters.Add("@Reason", SqlDbType.NVarChar, 200).Value = Db.Value(reason);
        var shifted = Db.AddOutput(cmd, "@Shifted", SqlDbType.Int);

        await conn.OpenAsync(ct);
        await Db.ExecuteAsync(cmd, ct);
        return (int)shifted.Value;
    }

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

    public async Task<List<CalendarDayCount>> MonthCountsAsync(Guid userId, DateOnly monthStart, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Calendar_MonthCounts");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;
        cmd.Parameters.Add("@MonthStart", SqlDbType.Date).Value = Db.Date(monthStart);

        await conn.OpenAsync(ct);
        using var reader = await Db.ReadAsync(cmd, ct);

        var days = new List<CalendarDayCount>();
        while (await reader.ReadAsync(ct))
        {
            days.Add(new CalendarDayCount
            {
                Date = Db.ToDate(reader["HearingDate"]),
                HearingCount = (int)reader["HearingCount"],
                OpenCount = (int)reader["OpenCount"]
            });
        }
        return days;
    }
}
