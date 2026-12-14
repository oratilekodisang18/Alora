namespace Alora.Data;

// A background job that runs while the app is running. Every few hours it tops up the demo agent's data
// (see SeedData.RefreshAsync). It only runs where a demo password is configured, so it does nothing
// in a setup without demo accounts.
public class DemoDataKeeper : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly IConfiguration _config;
    private readonly ILogger<DemoDataKeeper> _log;

    public DemoDataKeeper(IServiceScopeFactory scopes, IConfiguration config, ILogger<DemoDataKeeper> log)
    {
        _scopes = scopes;
        _config = config;
        _log = log;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (string.IsNullOrWhiteSpace(_config["Seed:DemoPassword"])) return;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // A background job has no web request, so it makes its own "scope" to get a database connection.
                using var scope = _scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                await SeedData.RefreshAsync(db, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _log.LogWarning(ex, "Demo data refresh failed. It will try again later.");
            }

            try { await Task.Delay(TimeSpan.FromHours(3), stoppingToken); }
            catch (OperationCanceledException) { }
        }
    }
}
