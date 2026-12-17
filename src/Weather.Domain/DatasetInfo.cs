namespace Weather.Domain;

/// <summary>
/// Opis zbioru prognoz jednego modelu: deterministycznego (jeden członek) lub wiązkowego (wielu członków).
/// </summary>
public sealed record DatasetInfo(
    string Id,
    string Name,
    string Model,
    string Provider,
    double ResolutionDegrees,
    IReadOnlyList<int> CycleHours,
    StepSchedule Steps,
    IReadOnlyList<int> Members,
    IReadOnlySet<string> Variables)
{
    public bool IsEnsemble => Members.Count > 1;

    public int DefaultMember => Members[0];

    /// <summary>Sprawdza, czy zbiór zawiera wskazany start, krok i członka wiązki.</summary>
    public void EnsureContains(DateTime run, int step, int member)
    {
        if (run.Minute != 0 || run.Second != 0 || !CycleHours.Contains(run.Hour))
        {
            throw new ArgumentException(
                $"{Name}: start {run:yyyy-MM-dd HH:mm} nie jest terminem modelu ({string.Join(", ", CycleHours)} UTC).");
        }

        if (!Steps.Contains(step))
        {
            throw new ArgumentException($"{Name}: krok +{step} h nie jest dostępny.");
        }

        if (!Members.Contains(member))
        {
            throw new ArgumentException($"{Name}: brak członka wiązki {member}.");
        }
    }
}

/// <summary>Kroki prognozy (w godzinach) opisane przedziałami o stałym odstępie.</summary>
public sealed class StepSchedule
{
    private readonly HashSet<int> _steps;

    public StepSchedule(params (int From, int To, int Every)[] ranges)
    {
        Steps = ranges
            .SelectMany(r => Enumerable.Range(0, (r.To - r.From) / r.Every + 1).Select(k => r.From + k * r.Every))
            .Distinct()
            .Order()
            .ToArray();
        _steps = [.. Steps];
    }

    public IReadOnlyList<int> Steps { get; }

    public int Last => Steps[^1];

    public bool Contains(int step) => _steps.Contains(step);
}
