using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;

namespace CourtDiary.Web.Components.Account;

/// <summary>
/// Carries the mobile number from /signin to /signin/verify in a short-lived, encrypted, HttpOnly cookie,
/// so the number never appears in a URL or server log.
/// </summary>
public sealed record OtpState(string Mobile, bool IsNewUser, string? ReturnUrl)
{
    private const string CookieName = "cd_otp";
    private static ITimeLimitedDataProtector Protector(IDataProtectionProvider dp) =>
        dp.CreateProtector("CourtDiary.OtpState").ToTimeLimitedDataProtector();

    public void Write(HttpContext http, IDataProtectionProvider dp) =>
        http.Response.Cookies.Append(CookieName, Protector(dp).Protect(JsonSerializer.Serialize(this), TimeSpan.FromMinutes(15)),
            new CookieOptions { HttpOnly = true, Secure = http.Request.IsHttps, SameSite = SameSiteMode.Lax, Path = "/signin", MaxAge = TimeSpan.FromMinutes(15) });

    public static OtpState? Read(HttpContext http, IDataProtectionProvider dp)
    {
        if (!http.Request.Cookies.TryGetValue(CookieName, out var raw)) return null;
        try { return JsonSerializer.Deserialize<OtpState>(Protector(dp).Unprotect(raw)); }
        catch { return null; }
    }

    public static void Clear(HttpContext http) => http.Response.Cookies.Delete(CookieName, new CookieOptions { Path = "/signin" });

    /// <summary>Only local paths are allowed as a return URL (no open redirects).</summary>
    public static string SafeReturnUrl(string? url) =>
        !string.IsNullOrEmpty(url) && url.StartsWith('/') && !url.StartsWith("//") && !url.StartsWith("/\\") ? url : "/";
}
