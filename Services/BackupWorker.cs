namespace SariSariStore.Services;

/// <summary>
/// Runs in the background and makes sure today's backup exists: once at startup,
/// then a check every 30 minutes while the app stays open.
/// </summary>
public class BackupWorker(IServiceScopeFactory scopeFactory, ILogger<BackupWorker> logger) : BackgroundService
{
    private static readonly TimeSpan CheckEvery = TimeSpan.FromMinutes(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RunOnceAsync();
        using var timer = new PeriodicTimer(CheckEvery);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await RunOnceAsync();
        }
    }

    private async Task RunOnceAsync()
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var backups = scope.ServiceProvider.GetRequiredService<BackupService>();
            var created = await backups.EnsureDailyBackupAsync();
            if (created is not null)
            {
                logger.LogInformation("Daily backup created: {File}", Path.GetFileName(created));
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Daily backup failed.");
        }
    }
}
