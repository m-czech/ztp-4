using System.Runtime.InteropServices;
using Weather.Data.Services;
using Weather.Domain;
using Weather.Eccodes;
using Weather.Rendering;

namespace Weather.Api.Endpoints;

/// <summary>Informacje o systemie, zbiorach, zmiennych, startach modeli i legendach.</summary>
public static class MetadataEndpoints
{
    public static RouteGroupBuilder MapMetadataEndpoints(this RouteGroupBuilder api)
    {
        var meta = api.MapGroup(string.Empty).WithTags("Metadane");
        meta.MapGet("/system", () =>
        {
            EccodesLibrary.TryGetVersion(out var version, out var error);
            return new SystemDto(error is null ? version : null, error, RuntimeInformation.FrameworkDescription,
                RuntimeInformation.OSDescription);
        }).WithSummary("Wersja ecCodes i środowiska uruchomieniowego");

        meta.MapGet("/variables", (ForecastService forecasts) =>
            forecasts.Variables.Select(VariableDto.From)).WithSummary("Obsługiwane zmienne");

        meta.MapGet("/variables/{variable}/legend", (string variable, string? product, ForecastService forecasts,
            ColorScaleCatalog scales) =>
        {
            var v = forecasts.GetVariable(variable);
            var kind = string.IsNullOrWhiteSpace(product) ? ValueKind.Physical : ForecastProduct.Parse(product).Kind;
            string unit = kind == ValueKind.Probability ? "%" : v.Unit;
            return new LegendDto(v.Id, product ?? "member", unit, scales.For(v.Id, kind).Stops);
        }).WithSummary("Skala kolorów zmiennej dla produktu");

        meta.MapGet("/datasets", (ForecastService forecasts) =>
            forecasts.Datasets.Select(d => DatasetDto.From(d, forecasts.Variables))).WithSummary("Zbiory prognoz");

        meta.MapGet("/datasets/{dataset}", (string dataset, ForecastService forecasts) =>
            DatasetDto.From(forecasts.GetDataset(dataset), forecasts.Variables)).WithSummary("Opis zbioru prognoz");

        meta.MapGet("/datasets/{dataset}/runs", async (string dataset, RunCatalog runs, CancellationToken ct) =>
        {
            var available = await runs.GetRunsAsync(dataset, ct);
            return new RunsDto(dataset, available.Select(RunCatalog.Format).ToList());
        }).WithSummary("Ostatnie kompletne starty modelu (yyyyMMddHH, od najnowszego)");

        return api;
    }
}
