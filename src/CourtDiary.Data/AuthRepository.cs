using System.Data;
using CourtDiary.Core.Abstractions;
using CourtDiary.Core.Models;

namespace CourtDiary.Data;

public class AuthRepository : IAuthRepository
{
    private readonly SqlConnectionFactory _db;

    public AuthRepository(SqlConnectionFactory db)
    {
        _db = db;
    }

    public async Task<bool> CreateOtpAsync(string mobile, string code, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Otp_Create");
        cmd.Parameters.Add("@MobileNumber", SqlDbType.VarChar, 15).Value = mobile;
        cmd.Parameters.Add("@Code", SqlDbType.VarChar, 6).Value = code;

        await conn.OpenAsync(ct);
        var isNewUser = await Db.ScalarAsync(cmd, ct);
        return (bool)isNewUser!;
    }

    public async Task<SignedInUser> VerifyOtpAsync(string mobile, string code, string? consentVersion, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Otp_Verify");
        cmd.Parameters.Add("@MobileNumber", SqlDbType.VarChar, 15).Value = mobile;
        cmd.Parameters.Add("@Code", SqlDbType.VarChar, 6).Value = code;
        cmd.Parameters.Add("@ConsentVersion", SqlDbType.VarChar, 10).Value = Db.Value(consentVersion);

        await conn.OpenAsync(ct);
        using var reader = await Db.ReadAsync(cmd, ct);
        await reader.ReadAsync(ct);

        return new SignedInUser
        {
            UserId = (Guid)reader["UserId"],
            MobileNumber = (string)reader["MobileNumber"],
            FullName = reader["FullName"] as string,
            Role = (UserRole)(byte)reader["Role"],
            SecurityStamp = (Guid)reader["SecurityStamp"]
        };
    }
}
