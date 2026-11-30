using System.Data;

namespace CourtDiary.Web.Database;

// Used by the background jobs and the /health check.
public class DatabaseMaintenance
{
    private readonly SqlConnectionFactory _db;

    public DatabaseMaintenance(SqlConnectionFactory db)
    {
        _db = db;
    }

    // Removes deleted rows older than "days", old OTPs and old logs. Returns how many rows went.
    public async Task<int> PurgeAsync(int days, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Purge_Run");
        cmd.Parameters.Add("@Days", SqlDbType.Int).Value = days;

        await conn.OpenAsync(ct);
        var deleted = await Db.ScalarAsync(cmd, ct);
        return (int)deleted!;
    }

    public async Task<bool> PingAsync(CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Health_Check");

        await conn.OpenAsync(ct);
        var result = await Db.ScalarAsync(cmd, ct);
        return (int)result! == 1;
    }

    // Background jobs run on every server. sp_getapplock makes sure only one server does the work.
    // The lock belongs to this connection and is released when the connection closes.
    public async Task<bool> RunExclusiveAsync(string lockName, Func<CancellationToken, Task> work, CancellationToken ct)
    {
        using var conn = _db.Create();
        await conn.OpenAsync(ct);

        using (var cmd = Db.Procedure(conn, "sp_getapplock"))
        {
            cmd.Parameters.Add("@Resource", SqlDbType.NVarChar, 255).Value = "CourtDiary." + lockName;
            cmd.Parameters.Add("@LockMode", SqlDbType.VarChar, 32).Value = "Exclusive";
            cmd.Parameters.Add("@LockOwner", SqlDbType.VarChar, 32).Value = "Session";
            cmd.Parameters.Add("@LockTimeout", SqlDbType.Int).Value = 0;
            var result = cmd.Parameters.Add("@Result", SqlDbType.Int);
            result.Direction = ParameterDirection.ReturnValue;

            await cmd.ExecuteNonQueryAsync(ct);
            if ((int)result.Value < 0)
                return false;   // another server has the lock
        }

        await work(ct);
        return true;
    }
}
