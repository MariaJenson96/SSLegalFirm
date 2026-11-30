using System.Security.Cryptography;
using CourtDiary.Core.Abstractions;
using CourtDiary.Core.Forms;
using CourtDiary.Core.Models;
using Microsoft.Extensions.Options;

namespace CourtDiary.Core.Services;

public class OtpRequested
{
    public string Mobile { get; set; } = "";
    public bool IsNewUser { get; set; }
}

public class AuthService
{
    private readonly IAuthRepository _auth;
    private readonly IAdminRepository _admin;
    private readonly IUserRepository _users;
    private readonly ISmsSender _sms;
    private readonly CourtDiaryOptions _options;

    public AuthService(IAuthRepository auth, IAdminRepository admin, IUserRepository users, ISmsSender sms,
        IOptions<CourtDiaryOptions> options)
    {
        _auth = auth;
        _admin = admin;
        _users = users;
        _sms = sms;
        _options = options.Value;
    }

    public async Task<OtpRequested> RequestOtpAsync(string? mobileInput, CancellationToken ct)
    {
        var mobile = PhoneRules.NormaliseMobile(mobileInput);
        if (mobile == null)
            throw new BusinessRuleException(0, "Enter a valid 10-digit mobile number.");

        var code = RandomNumberGenerator.GetInt32(0, 1000000).ToString("D6");
        var isNewUser = await _auth.CreateOtpAsync(mobile, code, ct);
        await _sms.SendOtpAsync(mobile, code, ct);

        return new OtpRequested { Mobile = mobile, IsNewUser = isNewUser };
    }

    public async Task<SignedInUser> VerifyAsync(string? mobileInput, string? code, bool consent, CancellationToken ct)
    {
        var mobile = PhoneRules.NormaliseMobile(mobileInput);
        if (mobile == null)
            throw new BusinessRuleException(0, "Start again and enter your mobile number.");

        code = code?.Trim();
        if (code == null || code.Length != 6 || !code.All(char.IsAsciiDigit))
            throw new BusinessRuleException(BusinessRuleException.OtpWrong, "Enter the 6-digit code.");

        var consentVersion = consent ? _options.ConsentVersion : null;
        var user = await _auth.VerifyOtpAsync(mobile, code, consentVersion, ct);

        // Numbers listed in AdminMobiles are promoted on sign-in.
        if (user.Role != UserRole.Admin && _options.AdminMobiles.Contains(mobile))
        {
            await _admin.SetRoleAsync(user.UserId, UserRole.Admin, ct);

            // Changing the role also changes the security stamp, so read it again.
            var profile = await _users.GetAsync(user.UserId, ct);
            user.Role = UserRole.Admin;
            if (profile != null)
                user.SecurityStamp = profile.SecurityStamp;
        }

        return user;
    }
}
