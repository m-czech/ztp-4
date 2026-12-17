namespace Weather.Domain;

/// <summary>Zmienna meteorologiczna prezentowana użytkownikowi.</summary>
public abstract record Variable(string Id, string Name, string Unit)
{
    public abstract bool IsAvailableIn(DatasetInfo dataset);
}

/// <summary>Zmienna dostarczana bezpośrednio przez model (jedno pole GRIB).</summary>
public sealed record ModelVariable(string Id, string Name, string Unit) : Variable(Id, Name, Unit)
{
    public override bool IsAvailableIn(DatasetInfo dataset) => dataset.Variables.Contains(Id);
}

/// <summary>Zmienna wyliczana punkt po punkcie z innych zmiennych modelu (np. prędkość wiatru z U i V).</summary>
public sealed record DerivedVariable(
    string Id, string Name, string Unit, IReadOnlyList<string> Inputs, Func<float[], float> Formula)
    : Variable(Id, Name, Unit)
{
    public override bool IsAvailableIn(DatasetInfo dataset) => Inputs.All(dataset.Variables.Contains);

    public GridField Compute(IReadOnlyList<GridField> inputs) => GridField.Combine(inputs, Formula, Unit);
}

public static class VariableIds
{
    public const string Temperature2m = "t2m";
    public const string WindU10m = "u10";
    public const string WindV10m = "v10";
    public const string WindSpeed10m = "wind10";
    public const string MeanSeaLevelPressure = "msl";
    public const string Geopotential500 = "gh500";
    public const string Temperature850 = "t850";
    public const string TotalPrecipitation = "tp";
}

/// <summary>Katalog obsługiwanych zmiennych.</summary>
public sealed class VariableCatalog
{
    private readonly Dictionary<string, Variable> _byId;

    public VariableCatalog(IEnumerable<Variable> variables) =>
        _byId = variables.ToDictionary(v => v.Id, StringComparer.OrdinalIgnoreCase);

    public static VariableCatalog Default { get; } = new(
    [
        new ModelVariable(VariableIds.Temperature2m, "Temperatura 2 m", "°C"),
        new DerivedVariable(VariableIds.WindSpeed10m, "Prędkość wiatru 10 m", "m/s",
            [VariableIds.WindU10m, VariableIds.WindV10m], uv => MathF.Sqrt(uv[0] * uv[0] + uv[1] * uv[1])),
        new ModelVariable(VariableIds.WindU10m, "Wiatr 10 m – składowa U", "m/s"),
        new ModelVariable(VariableIds.WindV10m, "Wiatr 10 m – składowa V", "m/s"),
        new ModelVariable(VariableIds.MeanSeaLevelPressure, "Ciśnienie zredukowane do poziomu morza", "hPa"),
        new ModelVariable(VariableIds.TotalPrecipitation, "Opad całkowity od startu prognozy", "mm"),
        new ModelVariable(VariableIds.Temperature850, "Temperatura 850 hPa", "°C"),
        new ModelVariable(VariableIds.Geopotential500, "Wysokość geopotencjalna 500 hPa", "dam"),
    ]);

    public IReadOnlyCollection<Variable> All => _byId.Values;

    public Variable Get(string id) =>
        _byId.TryGetValue(id, out var variable)
            ? variable
            : throw new ForecastDataNotFoundException($"Nieznana zmienna '{id}'.");
}
