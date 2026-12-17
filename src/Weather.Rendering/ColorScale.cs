using System.Globalization;

namespace Weather.Rendering;

public readonly record struct Rgba(byte R, byte G, byte B, byte A)
{
    public static readonly Rgba Transparent = new(0, 0, 0, 0);

    /// <summary>"#rrggbb" lub "#rrggbbaa".</summary>
    public static Rgba Parse(string hex)
    {
        var s = hex.TrimStart('#');
        byte Channel(int k) => byte.Parse(s.AsSpan(2 * k, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return s.Length switch
        {
            6 => new Rgba(Channel(0), Channel(1), Channel(2), 255),
            8 => new Rgba(Channel(0), Channel(1), Channel(2), Channel(3)),
            _ => throw new FormatException($"Niepoprawny kolor '{hex}'."),
        };
    }

    public static Rgba Lerp(Rgba from, Rgba to, double t) => new(
        (byte)Math.Round(from.R + (to.R - from.R) * t),
        (byte)Math.Round(from.G + (to.G - from.G) * t),
        (byte)Math.Round(from.B + (to.B - from.B) * t),
        (byte)Math.Round(from.A + (to.A - from.A) * t));
}

public sealed record ColorStop(double Value, string Color);

/// <summary>Skala kolorów z liniową interpolacją między progami; poza zakresem – kolor skrajny.</summary>
public sealed class ColorScale
{
    private readonly double[] _values;
    private readonly Rgba[] _colors;

    public ColorScale(IReadOnlyList<ColorStop> stops)
    {
        if (stops.Count < 2 || stops.Zip(stops.Skip(1)).Any(p => p.First.Value >= p.Second.Value))
        {
            throw new ArgumentException("Skala wymaga co najmniej dwóch rosnących progów.");
        }

        Stops = stops;
        _values = stops.Select(s => s.Value).ToArray();
        _colors = stops.Select(s => Rgba.Parse(s.Color)).ToArray();
    }

    public IReadOnlyList<ColorStop> Stops { get; }

    public Rgba Map(float value)
    {
        if (float.IsNaN(value))
        {
            return Rgba.Transparent;
        }

        if (value <= _values[0])
        {
            return _colors[0];
        }

        for (int k = 1; k < _values.Length; k++)
        {
            if (value <= _values[k])
            {
                double t = (value - _values[k - 1]) / (_values[k] - _values[k - 1]);
                return Rgba.Lerp(_colors[k - 1], _colors[k], t);
            }
        }

        return _colors[^1];
    }

    /// <summary>Ta sama paleta rozciągnięta liniowo na zakres 0..max.</summary>
    public ColorScale Stretch(double max)
    {
        double first = _values[0], span = _values[^1] - first;
        return new ColorScale(Stops.Select(s => s with { Value = (s.Value - first) / span * max }).ToList());
    }
}
