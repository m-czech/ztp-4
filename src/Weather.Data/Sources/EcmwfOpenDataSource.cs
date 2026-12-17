using System.Text;
using System.Text.Json;
using Weather.Data.Caching;
using Weather.Data.Download;
using Weather.Domain;

namespace Weather.Data.Sources;

/// <summary>Pole w nazewnictwie MARS/ECMWF: param + levtype (+ levelist dla poziomów ciśnienia).</summary>
public sealed record EcmwfParameter(string Param, string LevelType, string? Level, UnitConversion Conversion);

/// <summary>Strumień danych otwartych ECMWF: oper/fc (HRES) lub enfo/ef (ENS).</summary>
public sealed record EcmwfDataset(
    DatasetInfo Info, string Stream, string Type, IReadOnlyDictionary<string, EcmwfParameter> Parameters);

/// <summary>
/// ECMWF IFS przez https://data.ecmwf.int/forecasts/. Każdy plik .grib2 ma plik .index (JSON w liniach)
/// z przesunięciem i długością komunikatów – pobieramy tylko potrzebny fragment nagłówkiem Range.
/// </summary>
public sealed class EcmwfOpenDataSource(
    EcmwfDataset dataset, string baseUrl, IGribDownloader downloader, CoalescingCache cache) : IForecastSource
{
    private const string FileTemplate = "/{date}/{cycle}z/ifs/0p25/{stream}/{date}{cycle}0000-{step}h-{stream}-{type}";

    public DatasetInfo Info => dataset.Info;

    public Uri GetRunCompletionMarker(DateTime run) => FileUrl(run, Info.Steps.Last, ".index");

    public async Task<GribRequest> CreateRequestAsync(FieldKey key, CancellationToken cancellationToken)
    {
        if (!dataset.Parameters.TryGetValue(key.VariableId, out var parameter))
        {
            throw new ForecastDataNotFoundException($"{Info.Name} nie udostępnia zmiennej '{key.VariableId}'.");
        }

        var index = await GetIndexAsync(key.Run, key.Step, cancellationToken);
        var entry = index.Find(parameter.Param, parameter.LevelType, parameter.Level,
                        Info.IsEnsemble ? key.Member : null)
                    ?? throw new ForecastDataNotFoundException(
                        $"{Info.Name}: brak pola {parameter.Param} (członek {key.Member}) w indeksie.");
        return new GribRequest(FileUrl(key.Run, key.Step, ".grib2"),
            new ByteRange(entry.Offset, entry.Length), parameter.Conversion);
    }

    private Task<EcmwfIndex> GetIndexAsync(DateTime run, int step, CancellationToken cancellationToken)
    {
        var url = FileUrl(run, step, ".index");
        return cache.GetOrCreateAsync(url,
            async () => EcmwfIndex.Parse(Encoding.UTF8.GetString(
                await downloader.DownloadAsync(url, null, CancellationToken.None))),
            index => index.Count * 128L,
            cancellationToken);
    }

    private Uri FileUrl(DateTime run, int step, string extension) =>
        new(baseUrl + UrlTemplate.Expand(FileTemplate, run, step, ("stream", dataset.Stream), ("type", dataset.Type))
            + extension);
}

/// <summary>Zawartość pliku .index danych otwartych ECMWF.</summary>
public sealed class EcmwfIndex
{
    private readonly IReadOnlyList<Entry> _entries;

    private EcmwfIndex(IReadOnlyList<Entry> entries) => _entries = entries;

    public int Count => _entries.Count;

    public static EcmwfIndex Parse(string text)
    {
        var entries = new List<Entry>();
        foreach (var line in text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            using var json = JsonDocument.Parse(line);
            var root = json.RootElement;
            string? Text(string name) => root.TryGetProperty(name, out var p) ? p.GetString() : null;

            int? number = Text("number") is { } n ? int.Parse(n) : Text("type") == "cf" ? 0 : null;
            entries.Add(new Entry(Text("param")!, Text("levtype")!, Text("levelist"), number,
                root.GetProperty("_offset").GetInt64(), root.GetProperty("_length").GetInt64()));
        }

        return new EcmwfIndex(entries);
    }

    public Entry? Find(string param, string levelType, string? level, int? number) =>
        _entries.FirstOrDefault(e =>
            e.Param == param && e.LevelType == levelType && e.Level == level && e.Number == number);

    public sealed record Entry(string Param, string LevelType, string? Level, int? Number, long Offset, long Length);
}
