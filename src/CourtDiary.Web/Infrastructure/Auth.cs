using System.Security.Claims;
using CourtDiary.Web.Models;
using CourtDiary.Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;

namespace CourtDiary.Web.Infrastructure;

public static class CdClaims
{
    public const string Stamp = "cd:stamp";
    public const string AdminRole = "Admin";
    public const string AdminPolicy = "Admin";

    public static ClaimsPrincipal Create(SignedInUser user)
    {
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new Claim(ClaimTypes.MobilePhone, user.MobileNumber),
            new Claim(ClaimTypes.Name, string.IsNullOrWhiteSpace(user.FullName) ? "Advocate" : user.FullName),
            new Claim(ClaimTypes.Role, user.Role == UserRole.Admin ? AdminRole : "Advocate"),
            new Claim(Stamp, user.SecurityStamp.ToString())
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        return new ClaimsPrincipal(identity);
    }

    // The user id always comes from the sign-in cookie, never from the URL or a form.
    public static Guid UserId(this ClaimsPrincipal user)
    {
        var value = user.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var id) ? id : Guid.Empty;
    }
}

// Checks the signed-in user again every 30 minutes while the app is open.
// If the account was deleted or "Sign out everywhere" was used, the session ends.
public class RevalidatingAuthStateProvider : RevalidatingServerAuthenticationStateProvider
{
    private readonly IServiceScopeFactory _scopes;

    public RevalidatingAuthStateProvider(ILoggerFactory loggerFactory, IServiceScopeFactory scopes)
        : base(loggerFactory)
    {
        _scopes = scopes;
    }

    protected override TimeSpan RevalidationInterval => TimeSpan.FromMinutes(30);

    protected override async Task<bool> ValidateAuthenticationStateAsync(AuthenticationState state, CancellationToken ct)
    {
        var userId = state.User.UserId();
        if (userId == Guid.Empty)
            return false;

        using var scope = _scopes.CreateScope();
        var profiles = scope.ServiceProvider.GetRequiredService<ProfileService>();
        var profile = await profiles.GetAsync(userId, ct);

        return profile != null && profile.SecurityStamp.ToString() == state.User.FindFirstValue(CdClaims.Stamp);
    }
}

// The same check for normal page requests (sign-in, print and other static pages), at most every 30 minutes.
public class StampValidatingCookieEvents : CookieAuthenticationEvents
{
    private const string CheckedAt = "cd:checked";
    private readonly ProfileService _profiles;

    public StampValidatingCookieEvents(ProfileService profiles)
    {
        _profiles = profiles;
    }

    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        var items = context.Properties.Items;
        if (items.TryGetValue(CheckedAt, out var lastCheck) && long.TryParse(lastCheck, out var ticks))
        {
            var checkedAt = new DateTimeOffset(ticks, TimeSpan.Zero);
            if (DateTimeOffset.UtcNow - checkedAt < TimeSpan.FromMinutes(30))
                return;
        }

        var userId = context.Principal?.UserId() ?? Guid.Empty;
        UserProfile? profile = null;
        if (userId != Guid.Empty)
            profile = await _profiles.GetAsync(userId, context.HttpContext.RequestAborted);

        if (profile == null || profile.SecurityStamp.ToString() != context.Principal!.FindFirstValue(CdClaims.Stamp))
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return;
        }

        items[CheckedAt] = DateTimeOffset.UtcNow.UtcTicks.ToString();
        context.ShouldRenew = true;
    }
}
