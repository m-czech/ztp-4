using System.Globalization;

namespace Weather.Domain;

/// <summary>Rodzaj wartości – decyduje m.in. o skali kolorów.</summary>
public enum ValueKind
{
    /// <summary>Wielkość fizyczna w jednostce zmiennej.</summary>
    Physical,

    /// <summary>Miara rozrzutu w jednostce zmiennej.</summary>
    Dispersion,

    /// <summary>Prawdopodobieństwo w procentach.</summary>
    Probability,
}

/// <summary>Statystyka liczona w punkcie z wartości wszystkich członków wiązki.</summary>
public interface IEnsembleStatistic
{
    string Id { get; }

    string Name { get; }

    ValueKind Kind { get; }

    string ResultUnit(string memberUnit);

    /// <summary>Wartości są niepuste i nie zawierają NaN.</summary>
    float Compute(ReadOnlySpan<float> values);
}

/// <summary>Statystyka w jednostce zmiennej (średnia, min, max, rozrzut).</summary>
public abstract class PhysicalStatistic(string id, string name, ValueKind kind = ValueKind.Physical) : IEnsembleStatistic
{
    public string Id { get; } = id;

    public string Name { get; } = name;

    public ValueKind Kind { get; } = kind;

    public string ResultUnit(string memberUnit) => memberUnit;

    public abstract float Compute(ReadOnlySpan<float> values);
}

public sealed class EnsembleMean() : PhysicalStatistic("mean", "Średnia wiązki")
{
    public override float Compute(ReadOnlySpan<float> values)
    {
        double sum = 0;
        foreach (float v in values)
        {
            sum += v;
        }

        return (float)(sum / values.Length);
    }
}

/// <summary>Rozrzut wiązki – odchylenie standardowe członków od średniej.</summary>
public sealed class EnsembleSpread() : PhysicalStatistic("spread", "Rozrzut wiązki (odch. std.)", ValueKind.Dispersion)
{
    private static readonly EnsembleMean Mean = new();

    public override float Compute(ReadOnlySpan<float> values)
    {
        double mean = Mean.Compute(values), sum = 0;
        foreach (float v in values)
        {
            sum += (v - mean) * (v - mean);
        }

        return (float)Math.Sqrt(sum / values.Length);
    }
}

public sealed class EnsembleMinimum() : PhysicalStatistic("min", "Minimum wiązki")
{
    public override float Compute(ReadOnlySpan<float> values)
    {
        float min = values[0];
        foreach (float v in values)
        {
            min = Math.Min(min, v);
        }

        return min;
    }
}

public sealed class EnsembleMaximum() : PhysicalStatistic("max", "Maksimum wiązki")
{
    public override float Compute(ReadOnlySpan<float> values)
    {
        float max = values[0];
        foreach (float v in values)
        {
            max = Math.Max(max, v);
        }

        return max;
    }
}

/// <summary>Odsetek członków wiązki powyżej (lub poniżej) progu, w procentach.</summary>
public sealed class ThresholdProbability(double threshold, bool above) : IEnsembleStatistic
{
    public double Threshold { get; } = threshold;

    public bool Above { get; } = above;

    public string Id => $"prob-{(Above ? "above" : "below")}-{Threshold.ToString(CultureInfo.InvariantCulture)}";

    public string Name => $"Prawdopodobieństwo {(Above ? ">" : "<")} {Threshold.ToString(CultureInfo.InvariantCulture)}";

    public ValueKind Kind => ValueKind.Probability;

    public string ResultUnit(string memberUnit) => "%";

    public float Compute(ReadOnlySpan<float> values)
    {
        int hits = 0;
        foreach (float v in values)
        {
            if (Above ? v > Threshold : v < Threshold)
            {
                hits++;
            }
        }

        return 100f * hits / values.Length;
    }
}
