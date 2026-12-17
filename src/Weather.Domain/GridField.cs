namespace Weather.Domain;

/// <summary>Pole prognostyczne: wartości na siatce lat/lon w danej jednostce. Brak danych = NaN.</summary>
public sealed class GridField
{
    private readonly float[] _values;

    public GridField(LatLonGrid grid, float[] values, string unit)
    {
        if (values.Length != grid.Size)
        {
            throw new ArgumentException($"Liczba wartości ({values.Length}) nie odpowiada siatce ({grid.Size}).");
        }

        Grid = grid;
        Unit = unit;
        _values = values;
    }

    public LatLonGrid Grid { get; }

    public string Unit { get; }

    public ReadOnlySpan<float> Values => _values;

    public long SizeInBytes => (long)_values.Length * sizeof(float);

    public float this[int i, int j] => _values[Grid.IndexOf(i, j)];

    /// <summary>Interpolacja dwuliniowa; punkty bez danych są pomijane (wagi renormalizowane).</summary>
    public float Sample(double lat, double lon)
    {
        if (Grid.Locate(lat, lon) is not { } position)
        {
            return float.NaN;
        }

        int i0 = (int)position.I % Grid.Ni;
        int j0 = (int)position.J;
        double ti = position.I - Math.Floor(position.I);
        double tj = position.J - j0;
        int i1 = i0 + 1 < Grid.Ni ? i0 + 1 : Grid.WrapsLongitude ? 0 : i0;
        int j1 = Math.Min(j0 + 1, Grid.Nj - 1);

        double sum = 0, weight = 0;
        Accumulate(i0, j0, (1 - ti) * (1 - tj));
        Accumulate(i1, j0, ti * (1 - tj));
        Accumulate(i0, j1, (1 - ti) * tj);
        Accumulate(i1, j1, ti * tj);
        return weight > 0 ? (float)(sum / weight) : float.NaN;

        void Accumulate(int i, int j, double w)
        {
            float v = this[i, j];
            if (w > 0 && !float.IsNaN(v))
            {
                sum += v * w;
                weight += w;
            }
        }
    }

    public GridField Resample(LatLonGrid target)
    {
        var values = new float[target.Size];
        for (int j = 0; j < target.Nj; j++)
        {
            double lat = target.Latitude(j);
            for (int i = 0; i < target.Ni; i++)
            {
                values[target.IndexOf(i, j)] = Sample(lat, target.Longitude(i));
            }
        }

        return new GridField(target, values, Unit);
    }

    /// <summary>Łączy pola o tej samej siatce wzorem liczonym punkt po punkcie.</summary>
    public static GridField Combine(IReadOnlyList<GridField> fields, Func<float[], float> formula, string unit)
    {
        if (fields.Count == 0)
        {
            throw new ArgumentException("Brak pól do połączenia.", nameof(fields));
        }

        var grid = fields[0].Grid;
        if (fields.Any(f => !f.Grid.Equals(grid)))
        {
            throw new ArgumentException("Pola mają różne siatki.", nameof(fields));
        }

        var result = new float[grid.Size];
        var inputs = new float[fields.Count];
        for (int k = 0; k < result.Length; k++)
        {
            for (int f = 0; f < inputs.Length; f++)
            {
                inputs[f] = fields[f]._values[k];
            }

            result[k] = formula(inputs);
        }

        return new GridField(grid, result, unit);
    }

    public FieldSummary Summarize()
    {
        float min = float.PositiveInfinity, max = float.NegativeInfinity;
        double sum = 0;
        int count = 0;
        foreach (float v in _values)
        {
            if (float.IsNaN(v))
            {
                continue;
            }

            min = Math.Min(min, v);
            max = Math.Max(max, v);
            sum += v;
            count++;
        }

        return count == 0
            ? new FieldSummary(float.NaN, float.NaN, float.NaN, 0)
            : new FieldSummary(min, max, (float)(sum / count), count);
    }
}

public sealed record FieldSummary(float Min, float Max, float Mean, int ValidPoints);
