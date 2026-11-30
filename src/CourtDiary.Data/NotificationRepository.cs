using System.Data;
using CourtDiary.Core.Abstractions;
using CourtDiary.Core.Models;

namespace CourtDiary.Data;

public class NotificationRepository : INotificationRepository
{
    private readonly SqlConnectionFactory _db;

    public NotificationRepository(SqlConnectionFactory db)
    {
        _db = db;
    }

    public async Task<List<DigestRecipient>> UsersDueAsync(NotificationKind kind, DateOnly forDate, TimeOnly from, TimeOnly to, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Digest_UsersDue");
        cmd.Parameters.Add("@Kind", SqlDbType.TinyInt).Value = (byte)kind;
        cmd.Parameters.Add("@ForDate", SqlDbType.Date).Value = Db.Date(forDate);
        cmd.Parameters.Add("@FromTime", SqlDbType.Time).Value = from.ToTimeSpan();
        cmd.Parameters.Add("@ToTime", SqlDbType.Time).Value = to.ToTimeSpan();

        await conn.OpenAsync(ct);
        using var reader = await Db.ReadAsync(cmd, ct);

        var users = new List<DigestRecipient>();
        while (await reader.ReadAsync(ct))
        {
            users.Add(new DigestRecipient
            {
                UserId = (Guid)reader["UserId"],
                FullName = reader["FullName"] as string,
                Email = reader["Email"] as string,
                EmailDigest = (bool)reader["EmailDigest"],
                PushDigest = (bool)reader["PushDigest"]
            });
        }
        return users;
    }

    // Two result sets: the day's hearings, then the day's open tasks.
    public async Task<DigestItems> ItemsForUserAsync(Guid userId, DateOnly forDate, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Digest_ItemsForUser");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;
        cmd.Parameters.Add("@ForDate", SqlDbType.Date).Value = Db.Date(forDate);

        await conn.OpenAsync(ct);
        using var reader = await Db.ReadAsync(cmd, ct);

        var items = new DigestItems();
        items.Hearings = await HearingRepository.ReadHearingsAsync(reader, ct);
        await reader.NextResultAsync(ct);
        items.Tasks = await TaskRepository.ReadTasksAsync(reader, ct);
        return items;
    }

    public async Task LogAsync(Guid userId, NotificationKind kind, DateOnly forDate, NotificationChannel channel,
        NotificationStatus status, string? detail, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_NotificationLog_Add");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;
        cmd.Parameters.Add("@Kind", SqlDbType.TinyInt).Value = (byte)kind;
        cmd.Parameters.Add("@ForDate", SqlDbType.Date).Value = Db.Date(forDate);
        cmd.Parameters.Add("@Channel", SqlDbType.TinyInt).Value = (byte)channel;
        cmd.Parameters.Add("@Status", SqlDbType.TinyInt).Value = (byte)status;
        cmd.Parameters.Add("@Detail", SqlDbType.NVarChar, 400).Value = Db.Value(detail);

        await conn.OpenAsync(ct);
        await Db.ExecuteAsync(cmd, ct);
    }

    public async Task UpsertPushAsync(Guid userId, PushSubscriptionInfo sub, CancellationToken ct)
    {
        var userAgent = sub.UserAgent;
        if (userAgent != null && userAgent.Length > 300)
            userAgent = userAgent.Substring(0, 300);

        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_PushSubscription_Upsert");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;
        cmd.Parameters.Add("@Endpoint", SqlDbType.NVarChar, 800).Value = sub.Endpoint;
        cmd.Parameters.Add("@P256dh", SqlDbType.VarChar, 200).Value = sub.P256dh;
        cmd.Parameters.Add("@Auth", SqlDbType.VarChar, 100).Value = sub.Auth;
        cmd.Parameters.Add("@UserAgent", SqlDbType.NVarChar, 300).Value = Db.Value(userAgent);

        await conn.OpenAsync(ct);
        await Db.ExecuteAsync(cmd, ct);
    }

    public async Task DeletePushAsync(string endpoint, Guid? userId, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_PushSubscription_Delete");
        cmd.Parameters.Add("@Endpoint", SqlDbType.NVarChar, 800).Value = endpoint;
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = Db.Value(userId);

        await conn.OpenAsync(ct);
        await Db.ExecuteAsync(cmd, ct);
    }

    public async Task<List<PushSubscriptionInfo>> ListPushAsync(Guid userId, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_PushSubscription_ListByUser");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;

        await conn.OpenAsync(ct);
        using var reader = await Db.ReadAsync(cmd, ct);

        var list = new List<PushSubscriptionInfo>();
        while (await reader.ReadAsync(ct))
        {
            list.Add(new PushSubscriptionInfo
            {
                Endpoint = (string)reader["Endpoint"],
                P256dh = (string)reader["P256dh"],
                Auth = (string)reader["Auth"],
                UserAgent = reader["UserAgent"] as string
            });
        }
        return list;
    }
}
