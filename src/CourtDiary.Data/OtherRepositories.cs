using System.Data;
using System.Globalization;
using System.Text;
using CourtDiary.Core.Abstractions;
using CourtDiary.Core.Forms;
using CourtDiary.Core.Models;
using CsvHelper;
using Microsoft.Data.SqlClient;

namespace CourtDiary.Data;

public sealed class TaskRepository(SqlConnectionFactory db) : Repository(db), ITaskRepository
{
    internal static Func<SqlDataReader, TaskItem> TaskMapper(SqlDataReader r)
    {
        int oId = r.GetOrdinal("TaskId"), oCase = r.GetOrdinal("CaseId"), oNo = r.GetOrdinal("CaseNumber"),
            oTitle = r.GetOrdinal("Title"), oType = r.GetOrdinal("TaskType"), oDue = r.GetOrdinal("DueAt"),
            oStatus = r.GetOrdinal("Status"), oRv = r.GetOrdinal("RowVersion");
        return (SqlDataReader x) => new TaskItem(x.GetGuid(oId), x.GuidN(oCase), x.StrN(oNo), x.GetString(oTitle), (TaskType)x.GetByte(oType),
            x.GetDateTimeOffset(oDue), x.GetByte(oStatus) == 1, x.Bytes(oRv));
    }

    public async Task<IReadOnlyList<TaskItem>> ListAsync(Guid userId, TaskView view, Guid? caseId, CancellationToken ct) =>
        await QueryAsync("dbo.usp_Task_List", p =>
        {
            p.Guid("@UserId", userId);
            p.TinyInt("@View", (byte)view);
            p.Guid("@CaseId", caseId);
        }, TaskMapper, ct);

    public Task<Guid> SaveAsync(Guid userId, TaskForm f, CancellationToken ct) =>
        RunAsync("dbo.usp_Task_Save", p =>
        {
            p.Guid("@UserId", userId);
            p.Guid("@TaskId", f.TaskId);
            p.Guid("@CaseId", f.CaseId);
            p.NVarChar("@Title", f.Title, 200);
            p.TinyInt("@TaskType", (byte)f.TaskType);
            p.DateTimeOffset("@DueAt", f.DueAt);
            p.RowVersion(f.RowVersion);
            p.OutGuid("@SavedTaskId");
            p.Add("@RowsAffected", SqlDbType.Int).Direction = ParameterDirection.Output;
        }, async (cmd, t) =>
        {
            await cmd.ExecuteNonQueryAsync(t);
            if ((int)cmd.Parameters["@RowsAffected"].Value == 0) throw new ConcurrencyException();
            return (Guid)cmd.Parameters["@SavedTaskId"].Value;
        }, ct);

    public Task CompleteAsync(Guid userId, Guid taskId, bool done, CancellationToken ct) =>
        RunAsync("dbo.usp_Task_Complete", p =>
        {
            p.Guid("@UserId", userId);
            p.Guid("@TaskId", taskId);
            p.Bit("@Done", done);
        }, ct);

    public Task DeleteAsync(Guid userId, Guid taskId, CancellationToken ct) =>
        RunAsync("dbo.usp_Task_SoftDelete", p =>
        {
            p.Guid("@UserId", userId);
            p.Guid("@TaskId", taskId);
        }, ct);

    public async Task<IReadOnlyList<DueReminder>> ClaimDueAsync(DateTimeOffset now, CancellationToken ct) =>
        await QueryAsync<DueReminder>("dbo.usp_Task_DueForReminder", p => p.DateTimeOffset("@Now", now), (SqlDataReader r) =>
        {
            int oId = r.GetOrdinal("TaskId"), oUser = r.GetOrdinal("UserId"), oCase = r.GetOrdinal("CaseId"),
                oNo = r.GetOrdinal("CaseNumber"), oTitle = r.GetOrdinal("Title"), oType = r.GetOrdinal("TaskType"),
                oDue = r.GetOrdinal("DueAt"), oName = r.GetOrdinal("FullName"), oSound = r.GetOrdinal("AlertSound");
            return (SqlDataReader x) => new DueReminder(x.GetGuid(oId), x.GetGuid(oUser), x.GuidN(oCase), x.StrN(oNo), x.GetString(oTitle),
                (TaskType)x.GetByte(oType), x.GetDateTimeOffset(oDue), x.StrN(oName), x.GetString(oSound));
        }, ct);
}

public sealed class NoteRepository(SqlConnectionFactory db) : Repository(db), INoteRepository
{
    public async Task<IReadOnlyList<NoteSummary>> ListAsync(Guid userId, CancellationToken ct) =>
        await QueryAsync<NoteSummary>("dbo.usp_Note_List", p => p.Guid("@UserId", userId), (SqlDataReader r) =>
        {
            int oId = r.GetOrdinal("NoteId"), oPrev = r.GetOrdinal("Preview"), oLen = r.GetOrdinal("BodyLength"),
                oCr = r.GetOrdinal("CreatedAt"), oUpd = r.GetOrdinal("UpdatedAt");
            return (SqlDataReader x) => new NoteSummary(x.GetGuid(oId), x.GetString(oPrev), Convert.ToInt32(x.GetValue(oLen)),
                x.GetDateTime(oCr), x.GetDateTime(oUpd));
        }, ct);

    public async Task<Note?> GetAsync(Guid userId, Guid noteId, CancellationToken ct)
    {
        var rows = await QueryAsync<Note>("dbo.usp_Note_Get", p =>
        {
            p.Guid("@UserId", userId);
            p.Guid("@NoteId", noteId);
        }, (SqlDataReader r) =>
        {
            int oId = r.GetOrdinal("NoteId"), oBody = r.GetOrdinal("Body"), oCr = r.GetOrdinal("CreatedAt"),
                oUpd = r.GetOrdinal("UpdatedAt"), oRv = r.GetOrdinal("RowVersion");
            return (SqlDataReader x) => new Note(x.GetGuid(oId), x.GetString(oBody), x.GetDateTime(oCr), x.GetDateTime(oUpd), x.Bytes(oRv));
        }, ct);
        return rows.FirstOrDefault();
    }

    public Task<Guid> SaveAsync(Guid userId, Guid? noteId, string body, byte[]? rowVersion, CancellationToken ct) =>
        RunAsync("dbo.usp_Note_Save", p =>
        {
            p.Guid("@UserId", userId);
            p.Guid("@NoteId", noteId);
            p.NVarChar("@Body", body, -1);
            p.RowVersion(rowVersion);
            p.OutGuid("@SavedNoteId");
            p.Add("@RowsAffected", SqlDbType.Int).Direction = ParameterDirection.Output;
        }, async (cmd, t) =>
        {
            await cmd.ExecuteNonQueryAsync(t);
            if ((int)cmd.Parameters["@RowsAffected"].Value == 0) throw new ConcurrencyException("This note was changed on another tab or device. Reopen it to continue.");
            return (Guid)cmd.Parameters["@SavedNoteId"].Value;
        }, ct);

    public Task DeleteAsync(Guid userId, Guid noteId, CancellationToken ct) =>
        RunAsync("dbo.usp_Note_SoftDelete", p =>
        {
            p.Guid("@UserId", userId);
            p.Guid("@NoteId", noteId);
        }, ct);
}

public sealed class NotificationRepository(SqlConnectionFactory db) : Repository(db), INotificationRepository
{
    public async Task<IReadOnlyList<DigestRecipient>> UsersDueAsync(NotificationKind kind, DateOnly forDate, TimeOnly from,
        TimeOnly to, CancellationToken ct) =>
        await QueryAsync<DigestRecipient>("dbo.usp_Digest_UsersDue", p =>
        {
            p.TinyInt("@Kind", (byte)kind);
            p.Date("@ForDate", forDate);
            p.Time("@FromTime", from);
            p.Time("@ToTime", to);
        }, (SqlDataReader r) =>
        {
            int oId = r.GetOrdinal("UserId"), oName = r.GetOrdinal("FullName"), oEmail = r.GetOrdinal("Email"),
                oEd = r.GetOrdinal("EmailDigest"), oPd = r.GetOrdinal("PushDigest");
            return (SqlDataReader x) => new DigestRecipient(x.GetGuid(oId), x.StrN(oName), x.StrN(oEmail), x.GetBoolean(oEd), x.GetBoolean(oPd));
        }, ct);

    public Task<DigestItems> ItemsForUserAsync(Guid userId, DateOnly forDate, CancellationToken ct) =>
        RunAsync("dbo.usp_Digest_ItemsForUser", p =>
        {
            p.Guid("@UserId", userId);
            p.Date("@ForDate", forDate);
        }, async (cmd, t) =>
        {
            await using var r = await cmd.ExecuteReaderAsync(t);
            var hearings = new List<HearingListItem>();
            if (r.HasRows)
            {
                var map = HearingRepository.HearingMapper(r);
                while (await r.ReadAsync(t)) hearings.Add(map(r));
            }
            await r.NextResultAsync(t);
            var tasks = new List<TaskItem>();
            if (r.HasRows)
            {
                var map = TaskRepository.TaskMapper(r);
                while (await r.ReadAsync(t)) tasks.Add(map(r));
            }
            return new DigestItems(hearings, tasks);
        }, ct);

    public Task LogAsync(Guid userId, NotificationKind kind, DateOnly forDate, NotificationChannel channel,
        NotificationStatus status, string? detail, CancellationToken ct) =>
        RunAsync("dbo.usp_NotificationLog_Add", p =>
        {
            p.Guid("@UserId", userId);
            p.TinyInt("@Kind", (byte)kind);
            p.Date("@ForDate", forDate);
            p.TinyInt("@Channel", (byte)channel);
            p.TinyInt("@Status", (byte)status);
            p.NVarChar("@Detail", detail, 400);
        }, ct);

    public Task UpsertPushAsync(Guid userId, PushSubscriptionInfo s, CancellationToken ct) =>
        RunAsync("dbo.usp_PushSubscription_Upsert", p =>
        {
            p.Guid("@UserId", userId);
            p.NVarChar("@Endpoint", s.Endpoint, 800);
            p.VarChar("@P256dh", s.P256dh, 200);
            p.VarChar("@Auth", s.Auth, 100);
            p.NVarChar("@UserAgent", s.UserAgent is { Length: > 300 } ua ? ua[..300] : s.UserAgent, 300);
        }, ct);

    public Task DeletePushAsync(string endpoint, Guid? userId, CancellationToken ct) =>
        RunAsync("dbo.usp_PushSubscription_Delete", p =>
        {
            p.NVarChar("@Endpoint", endpoint, 800);
            p.Guid("@UserId", userId);
        }, ct);

    public async Task<IReadOnlyList<PushSubscriptionInfo>> ListPushAsync(Guid userId, CancellationToken ct) =>
        await QueryAsync<PushSubscriptionInfo>("dbo.usp_PushSubscription_ListByUser", p => p.Guid("@UserId", userId), (SqlDataReader r) =>
        {
            int oEnd = r.GetOrdinal("Endpoint"), oP = r.GetOrdinal("P256dh"), oAuth = r.GetOrdinal("Auth"), oUa = r.GetOrdinal("UserAgent");
            return (SqlDataReader x) => new PushSubscriptionInfo(x.GetString(oEnd), x.GetString(oP), x.GetString(oAuth), x.StrN(oUa));
        }, ct);
}

public sealed class ExportRepository(SqlConnectionFactory db) : Repository(db), IExportRepository
{
    public Task WriteCasesCsvAsync(Guid userId, Stream output, CancellationToken ct) =>
        RunAsync("dbo.usp_Export_Cases", p => p.Guid("@UserId", userId), async (cmd, t) =>
        {
            await using var r = await cmd.ExecuteReaderAsync(CommandBehavior.SequentialAccess, t);
            // UTF-8 with BOM so Excel shows Tamil and Hindi names correctly.
            await using var writer = new StreamWriter(output, new UTF8Encoding(true), 64 * 1024, leaveOpen: true);
            // Injection = Escape stops cells such as "=HYPERLINK(...)" running as formulas in Excel.
            var options = new CsvWriterOptions { Injection = CsvInjection.Escape, FormatProvider = CultureInfo.InvariantCulture };
            await using var csv = CsvWriter.Create(writer, options, true);
            for (var i = 0; i < r.FieldCount; i++) csv.WriteField(r.GetName(i));
            await csv.EndRecordAsync(t);
            while (await r.ReadAsync(t))
            {
                for (var i = 0; i < r.FieldCount; i++)
                {
                    var v = r.GetValue(i);
                    csv.WriteField(v switch
                    {
                        DBNull => "",
                        DateTime d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        _ => Convert.ToString(v, CultureInfo.InvariantCulture)
                    });
                }
                await csv.EndRecordAsync(t);
            }
            await csv.FlushAsync(t);
            return 0;
        }, ct);
}
