using System.Data;
using CourtDiary.Web.Database;
using CourtDiary.Web.Models;

namespace CourtDiary.Web.Services;

// Records every daily list and reminder we send (or try to send).
public static class NotificationLog
{
    public static async Task AddAsync(SqlConnectionFactory db, Guid userId, NotificationKind kind, DateOnly forDate,
        NotificationChannel channel, NotificationStatus status, string? detail, CancellationToken ct)
    {
        using var conn = db.Create();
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
}
