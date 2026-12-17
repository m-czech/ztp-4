using System.Globalization;
using Microsoft.Extensions.Options;
using Weather.Data.Caching;
using Weather.Data.Download;
using Weather.Data.Sources;
using Weather.Domain;

namespace Weather.Data.Services;

/// <summary>Wyszukuje ostatnie kompletne starty modeli (sprawdzając obecność pliku ostatniego kroku).</summary>
public sealed class RunCatalog(
    SourceRegistry sources,
    IGribDownloader downloader,
    CoalescingCache cache,
    IOptions<WeatherOptions> options,
    TimeProvider time)
{
    public const string Latest = "latest";
    public const string RunFormat = "yyyyMMddHH";
    private const int LookBackHours = 72;

    public Task<IReadOnlyList<DateTime>> GetRunsAsync(string datasetId, CancellationToken cancellationToken)
    {
        var source = sources.Get(datasetId);
        return cache.GetOrCreateAsync(("runs", source.Info.Id), () => ProbeAsync(source),
            runs => 64L * runs.Count, cancellationToken, TimeSpan.FromMinutes(10));
    }

    /// <summary>Zamienia "latest" lub "yyyyMMddHH" na czas startu modelu (UTC).</summary>
    public async Task<DateTime> ResolveAsync(string datasetId, string run, CancellationToken cancellationToken)
    {
        if (string.Equals(run, Latest, StringComparison.OrdinalIgnoreCase))
        {
            var runs = await GetRunsAsync(datasetId, cancellationToken);
            return runs.Count > 0
                ? runs[0]
                : throw new ForecastDataNotFoundException($"Brak kompletnego startu modelu '{datasetId}'.");
        }

        return DateTime.TryParseExact(run, RunFormat, CultureInfo.InvariantCulture,
            DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var parsed)
            ? parsed
            : throw new ArgumentException($"Start modelu musi mieć postać {RunFormat} lub '{Latest}', otrzymano '{run}'.");
    }

    public static string Format(DateTime run) => run.ToString(RunFormat, CultureInfo.InvariantCulture);

    private async Task<IReadOnlyList<DateTime>> ProbeAsync(IForecastSource source)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var hour = new DateTime(now.Year, now.Month, now.Day, now.Hour, 0, 0, DateTimeKind.Utc);
        var candidates = Enumerable.Range(0, LookBackHours)
            .Select(h => hour.AddHours(-h))
            .Where(run => source.Info.CycleHours.Contains(run.Hour))
            .ToList();

        var available = await Task.WhenAll(candidates.Select(run =>
            downloader.ExistsAsync(source.GetRunCompletionMarker(run), CancellationToken.None)));
        return candidates.Where((_, k) => available[k]).Take(options.Value.RunsToList).ToList();
    }
}
