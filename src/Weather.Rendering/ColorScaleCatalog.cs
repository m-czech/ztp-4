using Weather.Domain;

namespace Weather.Rendering;

/// <summary>Dobór skali kolorów do zmiennej i rodzaju wartości (wielkość fizyczna / rozrzut / prawdopodobieństwo).</summary>
public sealed class ColorScaleCatalog
{
    private static readonly ColorScale Temperature = new(
    [
        new(-40, "#2c0a5e"), new(-30, "#4a2ca8"), new(-20, "#2f5fd0"), new(-10, "#3fa0e0"), new(-5, "#9edcf2"),
        new(0, "#e8f5e9"), new(5, "#b6e36b"), new(10, "#f2e64a"), new(20, "#f7a334"), new(30, "#e0412b"),
        new(40, "#8b0d2e"),
    ]);

    private static readonly ColorScale Diverging = new(
        [new(-20, "#2166ac"), new(-5, "#92c5de"), new(0, "#f7f7f7"), new(5, "#f4a582"), new(20, "#b2182b")]);

    private static readonly ColorScale Probability = new(
    [
        new(0, "#ffffff00"), new(10, "#dbe9f6"), new(30, "#9ecae1"), new(50, "#4292c6"), new(70, "#2171b5"),
        new(90, "#6a51a3"), new(100, "#3f007d"),
    ]);

    private static readonly ColorScale Dispersion = new(
        [new(0, "#ffffff00"), new(1, "#fee391"), new(2, "#fe9929"), new(3, "#cc4c02"), new(4, "#662506")]);

    private static readonly Dictionary<string, (ColorScale Scale, double SpreadMax)> ByVariable = new()
    {
        [VariableIds.Temperature2m] = (Temperature, 5),
        [VariableIds.Temperature850] = (Temperature, 5),
        [VariableIds.WindU10m] = (Diverging, 5),
        [VariableIds.WindV10m] = (Diverging, 5),
        [VariableIds.WindSpeed10m] = (new ColorScale(
        [
            new(0, "#e8f4fb"), new(3, "#a6dcef"), new(6, "#5fc4a8"), new(10, "#f0e442"), new(15, "#f5a142"),
            new(20, "#e0412b"), new(30, "#8b1a6b"),
        ]), 5),
        [VariableIds.MeanSeaLevelPressure] = (new ColorScale(
        [
            new(960, "#4a1486"), new(980, "#1f78b4"), new(1000, "#a6cee3"), new(1013, "#f7f7f7"),
            new(1025, "#fdbf6f"), new(1040, "#e31a1c"),
        ]), 8),
        [VariableIds.Geopotential500] = (new ColorScale(
        [
            new(480, "#3f007d"), new(510, "#2c7fb8"), new(540, "#7fcdbb"), new(560, "#edf8b1"),
            new(580, "#fd8d3c"), new(600, "#b10026"),
        ]), 10),
        [VariableIds.TotalPrecipitation] = (new ColorScale(
        [
            new(0, "#ffffff00"), new(0.1, "#c6e9fb80"), new(1, "#6baed6"), new(5, "#2171b5"), new(10, "#41ab5d"),
            new(25, "#fec44f"), new(50, "#e31a1c"), new(100, "#7a0177"),
        ]), 10),
    };

    public ColorScale For(string variableId, ValueKind kind) => kind switch
    {
        ValueKind.Probability => Probability,
        ValueKind.Dispersion => Dispersion.Stretch(Lookup(variableId).SpreadMax),
        _ => Lookup(variableId).Scale,
    };

    private static (ColorScale Scale, double SpreadMax) Lookup(string variableId) =>
        ByVariable.TryGetValue(variableId, out var entry) ? entry : (Diverging, 5);
}
