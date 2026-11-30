using CourtDiary.Core.Abstractions;

namespace CourtDiary.Web.BackgroundJobs;

// Base class for the background jobs. Runs the job on a timer and tries 3 times if it fails.
// When the app runs on more than one server, only the server that gets the SQL lock does the work.
public abstract class ScheduledJob : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger _log;

    protected ScheduledJob(IServiceScopeFactory scopes, ILogger log)
    {
        _scopes = scopes;
        _log = log;
    }

    protected abstract string Name { get; }
    protected abstract TimeSpan Interval { get; }
    protected virtual TimeSpan FirstRunDelay => TimeSpan.FromSeconds(15);

    protected abstract Task RunAsync(IServiceProvider services, CancellationToken ct);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(FirstRunDelay, stoppingToken);

            using var timer = new PeriodicTimer(Interval);
            do
            {
                await RunWithRetryAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The app is shutting down.
        }
    }

    private async Task RunWithRetryAsync(CancellationToken ct)
    {
        for (int attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                using var scope = _scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<IMaintenanceRepository>();

                bool ran = await db.RunExclusiveAsync(Name, t => RunAsync(scope.ServiceProvider, t), ct);
                if (!ran)
                    _log.LogDebug("{Job} skipped, another server is running it", Name);
                return;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                if (attempt == 3)
                {
                    _log.LogError(ex, "{Job} failed 3 times", Name);
                    return;
                }
                _log.LogWarning(ex, "{Job} failed on attempt {Attempt}, trying again", Name, attempt);
                await Task.Delay(TimeSpan.FromSeconds(5 * attempt), ct);
            }
        }
    }
}
