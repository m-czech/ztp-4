using Weather.Data.Caching;
using Weather.Data.Download;
using Weather.Data.Grib;
using Weather.Data.Sources;
using Weather.Domain;

namespace Weather.Data.Services;

/// <summary>
/// Dostarcza pola: wybiera źródło, pobiera i dekoduje GRIB, przelicza jednostki,
/// wylicza zmienne pochodne i składa wiązki. Wyniki trzyma w pamięci podręcznej.
/// </summary>
public sealed class ForecastFieldProvider(
    SourceRegistry sources,
    VariableCatalog variables,
    IGribDownloader downloader,
    IGribDecoder decoder,
    CoalescingCache cache) : IFieldProvider
{
    public Task<GridField> GetFieldAsync(FieldKey key, CancellationToken cancellationToken = default)
    {
        var source = sources.Get(key.DatasetId);
        var variable = variables.Get(key.VariableId);
        if (!variable.IsAvailableIn(source.Info))
        {
            throw new ForecastDataNotFoundException($"{source.Info.Name} nie udostępnia zmiennej '{variable.Name}'.");
        }

        source.Info.EnsureContains(key.Run, key.Step, key.Member);
        return cache.GetOrCreateAsync(key, () => LoadAsync(source, variable, key), f => f.SizeInBytes,
            cancellationToken);
    }

    public async Task<Ensemble> GetEnsembleAsync(FieldQuery query, CancellationToken cancellationToken = default)
    {
        var info = sources.Get(query.DatasetId).Info;
        if (!info.IsEnsemble)
        {
            throw new ArgumentException($"{info.Name} nie jest prognozą wiązkową.");
        }

        var fields = await Task.WhenAll(info.Members.Select(m => GetFieldAsync(query.ForMember(m), cancellationToken)));
        return new Ensemble(info.Members, fields);
    }

    private async Task<GridField> LoadAsync(IForecastSource source, Variable variable, FieldKey key)
    {
        if (variable is DerivedVariable derived)
        {
            var inputs = await Task.WhenAll(derived.Inputs.Select(id => GetFieldAsync(key.WithVariable(id))));
            return derived.Compute(inputs);
        }

        var request = await source.CreateRequestAsync(key, CancellationToken.None);
        byte[] data = await downloader.DownloadAsync(request.Url, request.Range, CancellationToken.None);
        var decoded = decoder.Decode(data).FirstOrDefault(f => request.Selector?.Invoke(f.Info) ?? true)
                      ?? throw new ForecastDataNotFoundException(
                          $"{source.Info.Name}: brak pola '{variable.Name}' dla kroku +{key.Step} h.");

        var values = Array.ConvertAll(decoded.Values, request.Conversion.Apply);
        return new GridField(decoded.Grid, values, variable.Unit);
    }
}
