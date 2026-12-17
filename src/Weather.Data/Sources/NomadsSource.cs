using Weather.Data.Grib;
using Weather.Domain;

namespace Weather.Data.Sources;

/// <summary>Pole w nazewnictwie NOMADS gribfilter, np. var_TMP + lev_2_m_above_ground.</summary>
public sealed record NomadsParameter(
    string Variable, string Level, UnitConversion Conversion, Func<GribMessageInfo, bool>? Selector = null);

/// <summary>Opis zbioru NCEP udostępnianego przez NOMADS gribfilter (GFS, GEFS).</summary>
public sealed record NomadsDataset(
    DatasetInfo Info,
    string FilterScript,
    string DirectoryTemplate,
    string FileTemplate,
    string CompletionMarkerTemplate,
    Func<int, string> MemberName,
    IReadOnlyDictionary<string, NomadsParameter> Parameters);

/// <summary>
/// GFS / GEFS przez https://nomads.ncep.noaa.gov/gribfilter.php – serwer wycina z pliku tylko żądane pole,
/// więc pobierane są pojedyncze komunikaty GRIB2 zamiast całych plików.
/// </summary>
public sealed class NomadsSource(NomadsDataset dataset, string baseUrl) : IForecastSource
{
    public DatasetInfo Info => dataset.Info;

    public Uri GetRunCompletionMarker(DateTime run) =>
        new(baseUrl + Expand(dataset.CompletionMarkerTemplate, run, Info.Steps.Last, Info.Members[^1]));

    public Task<GribRequest> CreateRequestAsync(FieldKey key, CancellationToken cancellationToken)
    {
        if (!dataset.Parameters.TryGetValue(key.VariableId, out var parameter))
        {
            throw new ForecastDataNotFoundException($"{Info.Name} nie udostępnia zmiennej '{key.VariableId}'.");
        }

        string directory = Expand(dataset.DirectoryTemplate, key.Run, key.Step, key.Member);
        string file = Expand(dataset.FileTemplate, key.Run, key.Step, key.Member);
        var url = new Uri(
            $"{baseUrl}/cgi-bin/{dataset.FilterScript}?dir={Uri.EscapeDataString(directory)}&file={file}" +
            $"&var_{parameter.Variable}=on&lev_{parameter.Level}=on");
        return Task.FromResult(new GribRequest(url, null, parameter.Conversion, parameter.Selector));
    }

    private string Expand(string template, DateTime run, int step, int member) =>
        UrlTemplate.Expand(template, run, step, ("member", dataset.MemberName(member)));
}
