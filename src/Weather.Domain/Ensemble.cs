namespace Weather.Domain;

/// <summary>Prognoza wiązkowa jednego pola: zestaw członków na wspólnej siatce.</summary>
public sealed class Ensemble
{
    private readonly IReadOnlyList<GridField> _fields;

    public Ensemble(IReadOnlyList<int> members, IReadOnlyList<GridField> fields)
    {
        if (fields.Count == 0 || members.Count != fields.Count)
        {
            throw new ArgumentException("Wiązka wymaga co najmniej jednego członka i numeru dla każdego pola.");
        }

        if (fields.Any(f => !f.Grid.Equals(fields[0].Grid)))
        {
            throw new ArgumentException("Członkowie wiązki mają różne siatki.");
        }

        Members = members;
        _fields = fields;
    }

    public IReadOnlyList<int> Members { get; }

    public LatLonGrid Grid => _fields[0].Grid;

    public string Unit => _fields[0].Unit;

    public GridField Member(int number)
    {
        int index = Members.ToList().IndexOf(number);
        return index >= 0 ? _fields[index] : throw new ArgumentException($"Brak członka wiązki {number}.");
    }

    /// <summary>Liczy statystykę w każdym punkcie siatki (pomijając brakujące wartości).</summary>
    public GridField Reduce(IEnsembleStatistic statistic)
    {
        var grid = Grid;
        var result = new float[grid.Size];
        Parallel.For(0, grid.Nj, () => new float[_fields.Count], (j, _, buffer) =>
        {
            for (int i = 0; i < grid.Ni; i++)
            {
                int index = grid.IndexOf(i, j);
                int count = 0;
                foreach (var field in _fields)
                {
                    float v = field.Values[index];
                    if (!float.IsNaN(v))
                    {
                        buffer[count++] = v;
                    }
                }

                result[index] = count == 0 ? float.NaN : statistic.Compute(buffer.AsSpan(0, count));
            }

            return buffer;
        }, _ => { });

        return new GridField(grid, result, statistic.ResultUnit(Unit));
    }

    public IReadOnlyList<MemberValue> Sample(double lat, double lon) =>
        Members.Zip(_fields, (member, field) => new MemberValue(member, field.Sample(lat, lon))).ToList();
}

public readonly record struct MemberValue(int Member, float Value);
