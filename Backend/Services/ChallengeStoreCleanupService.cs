namespace Backend.Services;

/// <summary>
/// Background hosted service that periodically sweeps expired entries from
/// <see cref="IPasskeyChallengeStore"/>. The sweep interval is 5 minutes.
/// </summary>
public class ChallengeStoreCleanupService : BackgroundService
{
    private static readonly TimeSpan SweepInterval = TimeSpan.FromMinutes(5);

    private readonly IPasskeyChallengeStore _store;
    private readonly ILogger<ChallengeStoreCleanupService> _logger;

    public ChallengeStoreCleanupService(
        IPasskeyChallengeStore store,
        ILogger<ChallengeStoreCleanupService> logger)
    {
        _store = store;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(SweepInterval, stoppingToken);

            try
            {
                _store.EvictExpired();
                _logger.LogDebug("Passkey challenge store sweep completed.");
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Passkey challenge store sweep encountered an error.");
            }
        }
    }
}
