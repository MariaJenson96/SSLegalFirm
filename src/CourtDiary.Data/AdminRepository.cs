using System.Data;
using CourtDiary.Core.Abstractions;
using CourtDiary.Core.Models;

namespace CourtDiary.Data;

public class AdminRepository : IAdminRepository
{
    private readonly SqlConnectionFactory _db;

    public AdminRepository(SqlConnectionFactory db)
    {
        _db = db;
    }

    public async Task<AdminStats> StatsAsync(CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Admin_Stats");

        await conn.OpenAsync(ct);
        using var reader = await Db.ReadAsync(cmd, ct);
        await reader.ReadAsync(ct);

        return new AdminStats
        {
            TotalUsers = (int)reader["TotalUsers"],
            NewUsers7d = (int)reader["NewUsers7d"],
            ActiveUsers30d = (int)reader["ActiveUsers30d"],
            TotalCases = (int)reader["TotalCases"],
            HearingsToday = (int)reader["HearingsToday"],
            UsersWithPush = (int)reader["UsersWithPush"],
            TotalNotes = (int)reader["TotalNotes"]
        };
    }

    public async Task<List<AdminUserRow>> LookupAsync(string term, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Admin_UserLookup");
        cmd.Parameters.Add("@Term", SqlDbType.NVarChar, 100).Value = term;

        await conn.OpenAsync(ct);
        using var reader = await Db.ReadAsync(cmd, ct);

        var users = new List<AdminUserRow>();
        while (await reader.ReadAsync(ct))
        {
            users.Add(new AdminUserRow
            {
                UserId = (Guid)reader["UserId"],
                MobileNumber = (string)reader["MobileNumber"],
                FullName = reader["FullName"] as string,
                Email = reader["Email"] as string,
                EnrolmentNo = reader["EnrolmentNo"] as string,
                Role = (UserRole)(byte)reader["Role"],
                CreatedAt = (DateTime)reader["CreatedAt"],
                LastSignInAt = reader["LastSignInAt"] as DateTime?,
                CaseCount = (int)reader["CaseCount"],
                PushCount = (int)reader["PushCount"]
            });
        }
        return users;
    }

    public async Task SetRoleAsync(Guid userId, UserRole role, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Admin_SetRole");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;
        cmd.Parameters.Add("@Role", SqlDbType.TinyInt).Value = (byte)role;

        await conn.OpenAsync(ct);
        await Db.ExecuteAsync(cmd, ct);
    }
}
