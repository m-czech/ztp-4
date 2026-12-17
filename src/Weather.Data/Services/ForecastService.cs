using Weather.Data.Caching;
using Weather.Data.Sources;
using Weather.Domain;

namespace Weather.Data.Services;

/// <summary>Wartość prognozy w punkcie wraz z wartościami poszczególnych członków wiązki.</summary>
public sealed record PointForecast(float Value, IReadOnlyList<MemberValue> Members);

/// <summary>Fasada warstwy aplikacji używana przez API: rozwiązywanie zapytań, produkty, punkty.</summary>
public sealed class ForecastService(
    IFieldProvider fields,
    SourceRegistry sources,
    VariableCatalog variables,
    RunCatalog runs,
    CoalescingCache cache)
{
    public IReadOnlyCollection<DatasetInfo> Datasets => sources.All.Select(s => s.Info).ToList();

    public IReadOnlyCollection<Variable> Variables => variables.All;

    public DatasetInfo GetDataset(string datasetId) => sources.Get(datasetId).Info;

    public Variable GetVariable(string variableId) => variables.Get(variableId);

    public async Task<FieldQuery> ResolveQueryAsync(string datasetId, string run, int step, string variableId,
        CancellationToken cancellationToken)
    {
        var dataset = GetDataset(datasetId);
        var variable = GetVariable(variableId);
        var runTime = await runs.ResolveAsync(dataset.Id, run, cancellationToken);
        dataset.EnsureContains(runTime, step, dataset.DefaultMember);
        return new FieldQuery(dataset.Id, runTime, step, variable.Id);
    }

    /// <summary>Produkt z tekstu (null = domyślny członek zbioru, czyli prognoza deterministyczna / kontrolna).</summary>
    public ForecastProduct ParseProduct(string datasetId, string? product) =>
        string.IsNullOrWhiteSpace(product)
            ? new MemberProduct(GetDataset(datasetId).DefaultMember)
            : ForecastProduct.Parse(product);

    public Task<GridField> GetFieldAsync(FieldQuery query, ForecastProduct product, CancellationToken cancellationToken) =>
        cache.GetOrCreateAsync((query, product.Id), () => product.ResolveAsync(fields, query, CancellationToken.None),
            f => f.SizeInBytes, cancellationToken);

    public async Task<PointForecast> GetPointAsync(FieldQuery query, ForecastProduct product, double lat, double lon,
        CancellationToken cancellationToken)
    {
        var dataset = GetDataset(query.DatasetId);
        float value = (await GetFieldAsync(query, product, cancellationToken)).Sample(lat, lon);
        var members = dataset.IsEnsemble
            ? (await fields.GetEnsembleAsync(query, cancellationToken)).Sample(lat, lon)
            : [new MemberValue(dataset.DefaultMember, value)];
        return new PointForecast(value, members);
    }
}
