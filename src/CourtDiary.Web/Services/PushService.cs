using System.Data;
using CourtDiary.Web.Database;
using CourtDiary.Web.Models;

namespace CourtDiary.Web.Services;

// Browser push notifications: saving subscriptions and sending messages.
public class PushService
{
    private readonly SqlConnectionFactory _db;
    private readonly IPushSender _sender;
    private readonly ILogger<PushService> _log;

    public PushService(SqlConnectionFactory db, IPushSender sender, ILogger<PushService> log)
    {
        _db = db;
        _sender = sender;
        _log = log;
    }

    public bool IsConfigured => _sender.IsConfigured;
    public string? PublicKey => _sender.PublicKey;

    public async Task SaveSubscriptionAsync(Guid userId, PushSubscriptionInfo sub, CancellationToken ct)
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

    // userId = null removes the subscription whoever it belongs to (used when the browser has dropped it).
    public async Task RemoveSubscriptionAsync(Guid? userId, string endpoint, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_PushSubscription_Delete");
        cmd.Parameters.Add("@Endpoint", SqlDbType.NVarChar, 800).Value = endpoint;
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = Db.Value(userId);

        await conn.OpenAsync(ct);
        await Db.ExecuteAsync(cmd, ct);
    }

    public async Task<List<PushSubscriptionInfo>> ListSubscriptionsAsync(Guid userId, CancellationToken ct)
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

    // Sends to every browser the user has turned notifications on in. Returns how many it reached.
    public async Task<int> SendToUserAsync(Guid userId, PushMessage message, CancellationToken ct)
    {
        if (!_sender.IsConfigured)
            return 0;

        int sent = 0;
        foreach (var sub in await ListSubscriptionsAsync(userId, ct))
        {
            var result = await _sender.SendAsync(sub, message, ct);
            if (result == PushResult.Sent)
            {
                sent++;
            }
            else if (result == PushResult.Gone)
            {
                // The browser has dropped this subscription, so remove it.
                await RemoveSubscriptionAsync(null, sub.Endpoint, ct);
                _log.LogInformation("Removed an old push subscription for user {UserId}", userId);
            }
        }
        return sent;
    }
}
