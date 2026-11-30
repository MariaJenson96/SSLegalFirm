using System.Security.Claims;
using CourtDiary.Core.Abstractions;
using CourtDiary.Core.Models;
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

    public static ClaimsPrincipal Create(SignedInUser u)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, u.UserId.ToString()),
            new(ClaimTypes.MobilePhone, u.MobileNumber),
            new(ClaimTypes.Name, string.IsNullOrWhiteSpace(u.FullName) ? "Advocate" : u.FullName),
            new(ClaimTypes.Role, u.Role == UserRole.Admin ? AdminRole : "Advocate"),
            new(Stamp, u.SecurityStamp.ToString())
        };
        return new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
    }

    /// <summary>UserId always comes from the auth cookie, never from the URL or a form.</summary>
    public static Guid UserId(this ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty;
}

/// <summary>
/// Re-checks the signed-in user every 30 minutes. A deleted account or "Sign out everywhere"
/// (new security stamp) ends open interactive sessions.
/// </summary>
public sealed class RevalidatingAuthStateProvider(ILoggerFactory loggerFactory, IServiceScopeFactory scopes)
    : RevalidatingServerAuthenticationStateProvider(loggerFactory)
{
    protected override TimeSpan RevalidationInterval => TimeSpan.FromMinutes(30);

    protected override async Task<bool> ValidateAuthenticationStateAsync(AuthenticationState state, CancellationToken ct)
    {
        var userId = state.User.UserId();
        if (userId == Guid.Empty) return false;
        await using var scope = scopes.CreateAsyncScope();
        var profile = await scope.ServiceProvider.GetRequiredService<IUserRepository>().GetAsync(userId, ct);
        return profile is not null && profile.SecurityStamp.ToString() == state.User.FindFirstValue(CdClaims.Stamp);
    }
}

/// <summary>Validates the cookie against the database on normal HTTP requests too (static pages), at most every 30 minutes.</summary>
public sealed class StampValidatingCookieEvents(IUserRepository users) : CookieAuthenticationEvents
{
    private const string CheckedAt = "cd:checked";

    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        var props = context.Properties;
        if (props.Items.TryGetValue(CheckedAt, out var s) && long.TryParse(s, out var ticks)
            && DateTimeOffset.UtcNow - new DateTimeOffset(ticks, TimeSpan.Zero) < TimeSpan.FromMinutes(30))
            return;

        var userId = context.Principal?.UserId() ?? Guid.Empty;
        var profile = userId == Guid.Empty ? null : await users.GetAsync(userId, context.HttpContext.RequestAborted);
        if (profile is null || profile.SecurityStamp.ToString() != context.Principal!.FindFirstValue(CdClaims.Stamp))
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return;
        }
        props.Items[CheckedAt] = DateTimeOffset.UtcNow.UtcTicks.ToString();
        context.ShouldRenew = true;
    }
}
