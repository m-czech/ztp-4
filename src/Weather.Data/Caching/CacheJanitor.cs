using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Weather.Data.Caching;

/// <summary>Co godzinę usuwa z pamięci dyskowej pliki starsze niż <see cref="WeatherOptions.CacheRetentionHours"/>.</summary>
public sealed class CacheJanitor(IOptions<WeatherOptions> options, TimeProvider time, ILogger<CacheJanitor> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1), time);
        do
        {
            CleanUp();
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private void CleanUp()
    {
        var directory = new DirectoryInfo(options.Value.CacheDirectory);
        if (!directory.Exists)
        {
            return;
        }

        var limit = time.GetUtcNow().UtcDateTime.AddHours(-options.Value.CacheRetentionHours);
        int removed = 0;
        foreach (var file in directory.EnumerateFiles().Where(f => f.LastWriteTimeUtc < limit))
        {
            try
            {
                file.Delete();
                removed++;
            }
            catch (IOException e)
            {
                logger.LogWarning(e, "Nie udało się usunąć {File}", file.FullName);
            }
        }

        if (removed > 0)
        {
            logger.LogInformation("Usunięto {Count} starych plików z pamięci podręcznej", removed);
        }
    }
}
