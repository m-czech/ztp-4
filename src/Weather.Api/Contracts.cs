using Weather.Data.Services;
using Weather.Domain;
using Weather.Rendering;

namespace Weather.Api;

// Obiekty transferowe API. NaN (brak danych) jest zamieniany na null, bo JSON nie zna NaN.

public sealed record SystemDto(string? EccodesVersion, string? EccodesError, string Runtime, string OperatingSystem);

public sealed record VariableDto(string Id, string Name, string Unit, bool Derived)
{
    public static VariableDto From(Variable v) => new(v.Id, v.Name, v.Unit, v is DerivedVariable);
}

public sealed record DatasetDto(
    string Id, string Name, string Model, string Provider, double ResolutionDegrees, bool IsEnsemble,
    IReadOnlyList<int> Members, IReadOnlyList<int> CycleHours, IReadOnlyList<int> Steps, IReadOnlyList<string> Variables)
{
    public static DatasetDto From(DatasetInfo d, IEnumerable<Variable> variables) => new(
        d.Id, d.Name, d.Model, d.Provider, d.ResolutionDegrees, d.IsEnsemble, d.Members, d.CycleHours, d.Steps.Steps,
        variables.Where(v => v.IsAvailableIn(d)).Select(v => v.Id).ToList());
}

public sealed record RunsDto(string Dataset, IReadOnlyList<string> Runs);

public sealed record GridDto(int Ni, int Nj, double Lat0, double Lon0, double DLat, double DLon)
{
    public static GridDto From(LatLonGrid g) => new(g.Ni, g.Nj, g.Lat0, g.Lon0, g.DLat, g.DLon);
}

public sealed record SummaryDto(float? Min, float? Max, float? Mean, int ValidPoints)
{
    public static SummaryDto From(FieldSummary s) =>
        new(Json.Number(s.Min), Json.Number(s.Max), Json.Number(s.Mean), s.ValidPoints);
}

/// <summary>Wspólny opis pola: co, z którego startu, na kiedy.</summary>
public sealed record FieldHeaderDto(
    string Dataset, string Run, int Step, DateTime ValidTime, string Variable, string Product, string ProductName,
    string Unit)
{
    public static FieldHeaderDto From(FieldQuery q, ForecastProduct p, string unit) => new(
        q.DatasetId, RunCatalog.Format(q.Run), q.Step, q.ValidTime, q.VariableId, p.Id, p.Name, unit);
}

/// <summary>Wartości wierszami: punkt (i, j) ma indeks j·ni + i, szerokość lat0 + j·dLat, długość lon0 + i·dLon.</summary>
public sealed record FieldDto(FieldHeaderDto Field, GridDto Grid, SummaryDto Summary, float?[] Values);

public sealed record MemberValueDto(int Member, float? Value);

public sealed record EnsembleSummaryDto(float? Min, float? Mean, float? Max, float? Spread);

public sealed record PointDto(
    FieldHeaderDto Field, double Lat, double Lon, float? Value, IReadOnlyList<MemberValueDto> Members,
    EnsembleSummaryDto? Ensemble)
{
    public static PointDto From(FieldHeaderDto header, double lat, double lon, PointForecast point)
    {
        var valid = point.Members.Select(m => m.Value).Where(v => !float.IsNaN(v)).ToArray();
        var ensemble = point.Members.Count > 1 && valid.Length > 0
            ? new EnsembleSummaryDto(new EnsembleMinimum().Compute(valid), new EnsembleMean().Compute(valid),
                new EnsembleMaximum().Compute(valid), new EnsembleSpread().Compute(valid))
            : null;
        return new PointDto(header, lat, lon, Json.Number(point.Value),
            point.Members.Select(m => new MemberValueDto(m.Member, Json.Number(m.Value))).ToList(), ensemble);
    }
}

public sealed record LegendDto(string Variable, string Product, string Unit, IReadOnlyList<ColorStop> Stops);

internal static class Json
{
    public static float? Number(float value) => float.IsNaN(value) ? null : value;
}
