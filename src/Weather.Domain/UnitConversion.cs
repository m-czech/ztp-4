namespace Weather.Domain;

/// <summary>Liniowa zamiana jednostek: wynik = surowa·Scale + Offset.</summary>
public readonly record struct UnitConversion(double Scale, double Offset)
{
    public static readonly UnitConversion Identity = new(1, 0);
    public static readonly UnitConversion KelvinToCelsius = new(1, -273.15);
    public static readonly UnitConversion PascalToHectopascal = new(0.01, 0);
    public static readonly UnitConversion MetreToMillimetre = new(1000, 0);
    public static readonly UnitConversion MetreToDecametre = new(0.1, 0);

    public float Apply(double raw) => (float)(raw * Scale + Offset);
}
