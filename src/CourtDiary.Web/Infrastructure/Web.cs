using CourtDiary.Core.Abstractions;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace CourtDiary.Web.Infrastructure;

/// <summary>HSTS is added by UseHsts; these cover CSP, framing, sniffing and referrers.</summary>
public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    private const string Csp =
        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self'; " +
        "connect-src 'self'; worker-src 'self'; manifest-src 'self'; media-src 'self'; form-action 'self'; " +
        "frame-ancestors 'none'; base-uri 'self'; object-src 'none'";

    public Task InvokeAsync(HttpContext context)
    {
        var h = context.Response.Headers;
        h.ContentSecurityPolicy = Csp;
        h.XContentTypeOptions = "nosniff";
        h.XFrameOptions = "DENY";
        h["Referrer-Policy"] = "strict-origin-when-cross-origin";
        h["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
        return next(context);
    }
}

public sealed class DatabaseHealthCheck(IMaintenanceRepository db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        try { return await db.PingAsync(ct) ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy("Unexpected reply"); }
        catch (Exception ex) { return HealthCheckResult.Unhealthy("Database unreachable", ex); }
    }
}
