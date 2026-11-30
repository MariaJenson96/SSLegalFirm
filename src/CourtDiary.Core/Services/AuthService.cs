using System.Security.Cryptography;
using CourtDiary.Core.Abstractions;
using CourtDiary.Core.Forms;
using CourtDiary.Core.Models;
using Microsoft.Extensions.Options;

namespace CourtDiary.Core.Services;

public sealed record OtpRequested(string Mobile, bool IsNewUser);

public sealed class AuthService(IAuthRepository auth, IAdminRepository admin, IUserRepository users, ISmsSender sms,
    IOptions<CourtDiaryOptions> options)
{
    private readonly CourtDiaryOptions _options = options.Value;

    public async Task<OtpRequested> RequestOtpAsync(string? mobileInput, CancellationToken ct)
    {
        var mobile = PhoneRules.NormaliseMobile(mobileInput)
                     ?? throw new BusinessRuleException(0, "Enter a valid 10-digit mobile number.");
        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        var isNew = await auth.CreateOtpAsync(mobile, code, ct);
        await sms.SendOtpAsync(mobile, code, ct);
        return new OtpRequested(mobile, isNew);
    }

    public async Task<SignedInUser> VerifyAsync(string? mobileInput, string? code, bool consent, CancellationToken ct)
    {
        var mobile = PhoneRules.NormaliseMobile(mobileInput)
                     ?? throw new BusinessRuleException(0, "Start again and enter your mobile number.");
        code = code?.Trim();
        if (code is null || code.Length != 6 || !code.All(char.IsAsciiDigit))
            throw new BusinessRuleException(BusinessRuleException.OtpWrong, "Enter the 6-digit code.");

        var user = await auth.VerifyOtpAsync(mobile, code, consent ? _options.ConsentVersion : null, ct);

        if (user.Role != UserRole.Admin && _options.AdminMobiles.Contains(mobile))
        {
            await admin.SetRoleAsync(user.UserId, UserRole.Admin, ct);
            // SetRole issues a new security stamp, so read it back for the cookie.
            var profile = await users.GetAsync(user.UserId, ct);
            return user with { Role = UserRole.Admin, SecurityStamp = profile?.SecurityStamp ?? user.SecurityStamp };
        }
        return user;
    }
}
