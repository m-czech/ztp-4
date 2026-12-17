using System.Globalization;
using Weather.Data.Download;
using Weather.Data.Grib;
using Weather.Domain;

namespace Weather.Data.Sources;

/// <summary>
/// Źródło jednego zbioru prognoz. Zna wyłącznie adresy i nazwy parametrów u dostawcy –
/// pobieraniem, dekodowaniem i cache zajmuje się <see cref="Services.ForecastFieldProvider"/>.
/// </summary>
public interface IForecastSource
{
    DatasetInfo Info { get; }

    /// <summary>Adres pliku, którego obecność oznacza, że start modelu jest kompletny (ostatni krok).</summary>
    Uri GetRunCompletionMarker(DateTime run);

    Task<GribRequest> CreateRequestAsync(FieldKey key, CancellationToken cancellationToken);
}

/// <summary>Co pobrać, jak przeliczyć jednostki i (opcjonalnie) który komunikat wybrać z pobranego pliku.</summary>
public sealed record GribRequest(
    Uri Url,
    ByteRange? Range,
    UnitConversion Conversion,
    Func<GribMessageInfo, bool>? Selector = null);

/// <summary>Rozwija szablony adresów: {date}, {cycle}, {step}, {step3} oraz dodatkowe znaczniki.</summary>
internal static class UrlTemplate
{
    public static string Expand(string template, DateTime run, int step, params (string Token, string Value)[] extra)
    {
        var result = template
            .Replace("{date}", run.ToString("yyyyMMdd", CultureInfo.InvariantCulture))
            .Replace("{cycle}", run.ToString("HH", CultureInfo.InvariantCulture))
            .Replace("{step3}", step.ToString("000", CultureInfo.InvariantCulture))
            .Replace("{step}", step.ToString(CultureInfo.InvariantCulture));
        return extra.Aggregate(result, (text, e) => text.Replace($"{{{e.Token}}}", e.Value));
    }
}

/// <summary>Rejestr źródeł po identyfikatorze zbioru.</summary>
public sealed class SourceRegistry(IEnumerable<IForecastSource> sources)
{
    private readonly Dictionary<string, IForecastSource> _byId =
        sources.ToDictionary(s => s.Info.Id, StringComparer.OrdinalIgnoreCase);

    public IReadOnlyCollection<IForecastSource> All => _byId.Values;

    public IForecastSource Get(string datasetId) =>
        _byId.TryGetValue(datasetId, out var source)
            ? source
            : throw new ForecastDataNotFoundException($"Nieznany zbiór prognoz '{datasetId}'.");
}
