using CourtDiary.Core.Abstractions;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace CourtDiary.Web.Infrastructure;

// Used by /health.
public class DatabaseHealthCheck : IHealthCheck
{
    private readonly IMaintenanceRepository _db;

    public DatabaseHealthCheck(IMaintenanceRepository db)
    {
        _db = db;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        try
        {
            var ok = await _db.PingAsync(ct);
            return ok ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy("Unexpected reply");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Database unreachable", ex);
        }
    }
}
