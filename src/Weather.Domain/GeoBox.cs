using System.Globalization;

namespace Weather.Domain;

/// <summary>Prostokąt geograficzny w stopniach. East może przekraczać 180° (obszar przez antypołudnik).</summary>
public sealed record GeoBox
{
    public GeoBox(double west, double south, double east, double north)
    {
        if (south >= north || south < -90 || north > 90)
        {
            throw new ArgumentException($"Niepoprawny zakres szerokości: {south}..{north}.");
        }

        if (west >= east || east - west > 360)
        {
            throw new ArgumentException($"Niepoprawny zakres długości: {west}..{east}.");
        }

        (West, South, East, North) = (west, south, east, north);
    }

    public double West { get; }
    public double South { get; }
    public double East { get; }
    public double North { get; }

    /// <summary>Format "zachód,południe,wschód,północ", np. "14,49,24.2,55".</summary>
    public static GeoBox Parse(string text)
    {
        var parts = text.Split(',');
        if (parts.Length != 4 ||
            !parts.All(p => double.TryParse(p, NumberStyles.Float, CultureInfo.InvariantCulture, out _)))
        {
            throw new ArgumentException($"bbox musi mieć postać 'zachód,południe,wschód,północ', otrzymano '{text}'.");
        }

        var v = parts.Select(p => double.Parse(p, CultureInfo.InvariantCulture)).ToArray();
        return new GeoBox(v[0], v[1], v[2], v[3]);
    }
}
