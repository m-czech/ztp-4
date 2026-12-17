using Microsoft.AspNetCore.Mvc;
using Weather.Data.Services;
using Weather.Domain;
using Weather.Rendering;

namespace Weather.Api.Endpoints;

/// <summary>Parametry wspólne dla wszystkich operacji na polu.</summary>
public sealed record FieldRoute(
    [FromRoute] string Dataset,
    [FromRoute] string Run,
    [FromRoute] int Step,
    [FromRoute] string Variable,
    [FromQuery] string? Product);

/// <summary>Odczyt pól prognostycznych: wartości (JSON), punkt, obraz PNG w Mercatorze i kafelki mapy.</summary>
public static class FieldEndpoints
{
    private const int MaxPoints = 2_000_000;
    private const int TileSize = 256;

    public static RouteGroupBuilder MapFieldEndpoints(this RouteGroupBuilder api)
    {
        var field = api.MapGroup("/datasets/{dataset}/runs/{run}/steps/{step:int}/{variable}")
            .WithTags("Pola prognostyczne");

        field.MapGet("/", GetFieldAsync)
            .WithSummary("Wartości pola na siatce lat/lon (opcjonalnie wycinek bbox i co n-ty punkt)");
        field.MapGet("/point", GetPointAsync)
            .WithSummary("Wartość w punkcie; dla wiązki także wartości wszystkich członków");
        field.MapGet("/map.png", GetMapAsync)
            .WithSummary("Obraz PNG w odwzorowaniu Mercatora (webmerc = EPSG:3857, merc = elipsoida WGS84)");
        field.MapGet("/tiles/{z:int}/{x:int}/{y:int}.png", GetTileAsync)
            .WithSummary("Kafelek XYZ 256×256 (Web Mercator) do nakładki na mapę OSM");
        return api;
    }

    private static async Task<FieldDto> GetFieldAsync([AsParameters] FieldRoute route, string? bbox, int? stride,
        ForecastService forecasts, HttpContext http, CancellationToken ct)
    {
        var (query, product, field) = await LoadAsync(route, forecasts, http, ct);
        int every = stride ?? 1;
        if (bbox is not null || every > 1)
        {
            var box = bbox is null ? WholeGrid(field.Grid) : GeoBox.Parse(bbox);
            var target = field.Grid.Covering(box, every);
            if (target.Size > MaxPoints)
            {
                throw new ArgumentException($"Wynik miałby {target.Size} punktów (limit {MaxPoints}); zwiększ stride.");
            }

            field = field.Resample(target);
        }

        return new FieldDto(FieldHeaderDto.From(query, product, field.Unit), GridDto.From(field.Grid),
            SummaryDto.From(field.Summarize()), Array.ConvertAll(field.Values.ToArray(), Json.Number));
    }

    private static async Task<PointDto> GetPointAsync([AsParameters] FieldRoute route, double lat, double lon,
        ForecastService forecasts, HttpContext http, CancellationToken ct)
    {
        var (query, product) = await ResolveAsync(route, forecasts, http, ct);
        var point = await forecasts.GetPointAsync(query, product, lat, lon, ct);
        string unit = product.Kind == ValueKind.Probability ? "%" : forecasts.GetVariable(query.VariableId).Unit;
        return PointDto.From(FieldHeaderDto.From(query, product, unit), lat, lon, point);
    }

    private static async Task<IResult> GetMapAsync([AsParameters] FieldRoute route, string? bbox, int? width,
        string? projection, double? graticule, ForecastService forecasts, ColorScaleCatalog scales,
        FieldRenderer renderer, HttpContext http, CancellationToken ct)
    {
        var (query, product, field) = await LoadAsync(route, forecasts, http, ct);
        var proj = projection?.ToLowerInvariant() switch
        {
            null or "webmerc" => MercatorProjection.WebMercator,
            "merc" => MercatorProjection.Wgs84,
            _ => throw new ArgumentException("projection: dozwolone 'webmerc' lub 'merc'."),
        };
        var extent = ProjectedExtent.FromGeoBox(bbox is null ? new GeoBox(-180, -80, 180, 80) : GeoBox.Parse(bbox), proj);
        int w = width ?? 1024;
        var png = renderer.RenderPng(field, scales.For(query.VariableId, product.Kind), proj, extent,
            new RenderOptions(w, extent.HeightFor(w), graticule ?? 0));
        return Results.File(png, "image/png");
    }

    private static async Task<IResult> GetTileAsync([AsParameters] FieldRoute route, int z, int x, int y,
        ForecastService forecasts, ColorScaleCatalog scales, FieldRenderer renderer, HttpContext http,
        CancellationToken ct)
    {
        var extent = ProjectedExtent.FromTile(z, x, y);
        var (query, product, field) = await LoadAsync(route, forecasts, http, ct);
        var png = renderer.RenderPng(field, scales.For(query.VariableId, product.Kind), MercatorProjection.WebMercator,
            extent, new RenderOptions(TileSize, TileSize));
        return Results.File(png, "image/png");
    }

    private static async Task<(FieldQuery, ForecastProduct, GridField)> LoadAsync(FieldRoute route,
        ForecastService forecasts, HttpContext http, CancellationToken ct)
    {
        var (query, product) = await ResolveAsync(route, forecasts, http, ct);
        return (query, product, await forecasts.GetFieldAsync(query, product, ct));
    }

    private static async Task<(FieldQuery, ForecastProduct)> ResolveAsync(FieldRoute route, ForecastService forecasts,
        HttpContext http, CancellationToken ct)
    {
        var query = await forecasts.ResolveQueryAsync(route.Dataset, route.Run, route.Step, route.Variable, ct);
        var product = forecasts.ParseProduct(query.DatasetId, route.Product);
        SetCaching(http, route.Run);
        return (query, product);
    }

    /// <summary>Dane konkretnego startu modelu są niezmienne; "latest" zmienia się co kilka godzin.</summary>
    private static void SetCaching(HttpContext http, string run) =>
        http.Response.Headers.CacheControl = string.Equals(run, RunCatalog.Latest, StringComparison.OrdinalIgnoreCase)
            ? "public, max-age=300"
            : "public, max-age=86400, immutable";

    private static GeoBox WholeGrid(LatLonGrid grid)
    {
        double south = Math.Min(grid.Lat0, grid.Latitude(grid.Nj - 1));
        double north = Math.Max(grid.Lat0, grid.Latitude(grid.Nj - 1));
        return new GeoBox(grid.Lon0, south, grid.Longitude(grid.Ni - 1), north);
    }
}
