using System.Data;
using CourtDiary.Web.Database;
using CourtDiary.Web.Models;

namespace CourtDiary.Web.Services;

// Used by the Admin page only.
public class AdminService
{
    private readonly SqlConnectionFactory _db;

    public AdminService(SqlConnectionFactory db)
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

    // Support lookup by mobile number, name or email.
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
}
