using System.Data;
using System.Security.Cryptography;
using CourtDiary.Web.Database;
using CourtDiary.Web.Forms;
using CourtDiary.Web.Infrastructure;
using CourtDiary.Web.Models;
using Microsoft.Extensions.Options;

namespace CourtDiary.Web.Services;

public class OtpRequested
{
    public string Mobile { get; set; } = "";
    public bool IsNewUser { get; set; }
}

// Sign-in with mobile number + one-time code (OTP).
public class AuthService
{
    private readonly SqlConnectionFactory _db;
    private readonly SmsSender _sms;
    private readonly CourtDiaryOptions _options;

    public AuthService(SqlConnectionFactory db, SmsSender sms, IOptions<CourtDiaryOptions> options)
    {
        _db = db;
        _sms = sms;
        _options = options.Value;
    }

    // Makes a new 6-digit code, saves its hash in the database and sends it by SMS.
    public async Task<OtpRequested> RequestOtpAsync(string? mobileInput, CancellationToken ct)
    {
        var mobile = PhoneRules.NormaliseMobile(mobileInput);
        if (mobile == null)
            throw new BusinessRuleException(0, "Enter a valid 10-digit mobile number.");

        var code = RandomNumberGenerator.GetInt32(0, 1000000).ToString("D6");

        bool isNewUser;
        using (var conn = _db.Create())
        using (var cmd = Db.Procedure(conn, "dbo.usp_Otp_Create"))
        {
            cmd.Parameters.Add("@MobileNumber", SqlDbType.VarChar, 15).Value = mobile;
            cmd.Parameters.Add("@Code", SqlDbType.VarChar, 6).Value = code;

            await conn.OpenAsync(ct);
            isNewUser = (bool)(await Db.ScalarAsync(cmd, ct))!;
        }

        await _sms.SendOtpAsync(mobile, code, ct);
        return new OtpRequested { Mobile = mobile, IsNewUser = isNewUser };
    }

    // Checks the code. A new number needs consent; the procedure then creates the account.
    public async Task<SignedInUser> VerifyAsync(string? mobileInput, string? code, bool consent, CancellationToken ct)
    {
        var mobile = PhoneRules.NormaliseMobile(mobileInput);
        if (mobile == null)
            throw new BusinessRuleException(0, "Start again and enter your mobile number.");

        code = code?.Trim();
        if (code == null || code.Length != 6 || !code.All(char.IsAsciiDigit))
            throw new BusinessRuleException(BusinessRuleException.OtpWrong, "Enter the 6-digit code.");

        using var conn = _db.Create();
        await conn.OpenAsync(ct);

        var user = new SignedInUser();
        using (var cmd = Db.Procedure(conn, "dbo.usp_Otp_Verify"))
        {
            cmd.Parameters.Add("@MobileNumber", SqlDbType.VarChar, 15).Value = mobile;
            cmd.Parameters.Add("@Code", SqlDbType.VarChar, 6).Value = code;
            cmd.Parameters.Add("@ConsentVersion", SqlDbType.VarChar, 10).Value = Db.Value(consent ? _options.ConsentVersion : null);

            using var reader = await Db.ReadAsync(cmd, ct);
            await reader.ReadAsync(ct);
            user.UserId = (Guid)reader["UserId"];
            user.MobileNumber = (string)reader["MobileNumber"];
            user.FullName = reader["FullName"] as string;
            user.Role = (UserRole)(byte)reader["Role"];
            user.SecurityStamp = (Guid)reader["SecurityStamp"];
        }

        // Numbers listed in AdminMobiles (appsettings) become Admin when they sign in.
        if (user.Role != UserRole.Admin && _options.AdminMobiles.Contains(mobile))
        {
            using (var cmd = Db.Procedure(conn, "dbo.usp_Admin_SetRole"))
            {
                cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = user.UserId;
                cmd.Parameters.Add("@Role", SqlDbType.TinyInt).Value = (byte)UserRole.Admin;
                await Db.ExecuteAsync(cmd, ct);
            }

            // Changing the role also changes the security stamp, so read it again.
            using (var cmd = Db.Procedure(conn, "dbo.usp_User_Get"))
            {
                cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = user.UserId;
                using var reader = await Db.ReadAsync(cmd, ct);
                if (await reader.ReadAsync(ct))
                    user.SecurityStamp = (Guid)reader["SecurityStamp"];
            }
            user.Role = UserRole.Admin;
        }

        return user;
    }
}
