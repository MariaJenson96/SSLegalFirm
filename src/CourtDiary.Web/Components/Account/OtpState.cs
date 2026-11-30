using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;

namespace CourtDiary.Web.Components.Account;

// Remembers the mobile number between /signin and /signin/verify.
// It is kept in an encrypted cookie for 15 minutes, so the number is not in the URL.
public class OtpState
{
    private const string CookieName = "cd_otp";

    public string Mobile { get; set; } = "";
    public bool IsNewUser { get; set; }
    public string? ReturnUrl { get; set; }

    private static ITimeLimitedDataProtector Protector(IDataProtectionProvider dataProtection)
    {
        return dataProtection.CreateProtector("CourtDiary.OtpState").ToTimeLimitedDataProtector();
    }

    public void Write(HttpContext http, IDataProtectionProvider dataProtection)
    {
        var value = Protector(dataProtection).Protect(JsonSerializer.Serialize(this), TimeSpan.FromMinutes(15));
        http.Response.Cookies.Append(CookieName, value, new CookieOptions
        {
            HttpOnly = true,
            Secure = http.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Path = "/signin",
            MaxAge = TimeSpan.FromMinutes(15)
        });
    }

    public static OtpState? Read(HttpContext http, IDataProtectionProvider dataProtection)
    {
        if (!http.Request.Cookies.TryGetValue(CookieName, out var value))
            return null;

        try
        {
            var json = Protector(dataProtection).Unprotect(value);
            return JsonSerializer.Deserialize<OtpState>(json);
        }
        catch
        {
            return null;   // expired or changed
        }
    }

    public static void Clear(HttpContext http)
    {
        http.Response.Cookies.Delete(CookieName, new CookieOptions { Path = "/signin" });
    }

    // Only allow paths inside this site, so the link cannot send users to another website.
    public static string SafeReturnUrl(string? url)
    {
        if (string.IsNullOrEmpty(url))
            return "/";
        if (!url.StartsWith("/") || url.StartsWith("//") || url.StartsWith("/\\"))
            return "/";
        return url;
    }
}
