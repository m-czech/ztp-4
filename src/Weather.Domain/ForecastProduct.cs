using System.Globalization;

namespace Weather.Domain;

/// <summary>
/// Produkt prognostyczny: pojedynczy członek (prognoza deterministyczna / członek wiązki)
/// albo statystyka wiązki. Identyfikator tekstowy (<see cref="Id"/>) jest używany w URL-ach API.
/// </summary>
public abstract record ForecastProduct
{
    public abstract string Id { get; }

    public abstract string Name { get; }

    public abstract ValueKind Kind { get; }

    public abstract Task<GridField> ResolveAsync(IFieldProvider fields, FieldQuery query, CancellationToken ct);

    /// <summary>
    /// Formaty: member-N, mean, spread, min, max, prob-above-X, prob-below-X.
    /// </summary>
    public static ForecastProduct Parse(string text)
    {
        var parts = text.Trim().ToLowerInvariant().Split('-', 3);
        return parts switch
        {
            ["member", var n] when int.TryParse(n, out int member) => new MemberProduct(member),
            ["mean"] => new StatisticProduct(new EnsembleMean()),
            ["spread"] => new StatisticProduct(new EnsembleSpread()),
            ["min"] => new StatisticProduct(new EnsembleMinimum()),
            ["max"] => new StatisticProduct(new EnsembleMaximum()),
            ["prob", "above" or "below", var t] when TryParseThreshold(t, out double threshold) =>
                new StatisticProduct(new ThresholdProbability(threshold, parts[1] == "above")),
            _ => throw new ArgumentException(
                $"Nieznany produkt '{text}'. Dozwolone: member-N, mean, spread, min, max, prob-above-X, prob-below-X."),
        };
    }

    private static bool TryParseThreshold(string text, out double value) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
}

/// <summary>Pole jednego członka wiązki (dla modelu deterministycznego – jedyny członek).</summary>
public sealed record MemberProduct(int Member) : ForecastProduct
{
    public override string Id => $"member-{Member}";

    public override string Name => $"Członek {Member}";

    public override ValueKind Kind => ValueKind.Physical;

    public override Task<GridField> ResolveAsync(IFieldProvider fields, FieldQuery query, CancellationToken ct) =>
        fields.GetFieldAsync(query.ForMember(Member), ct);
}

/// <summary>Statystyka liczona ze wszystkich członków wiązki.</summary>
public sealed record StatisticProduct(IEnsembleStatistic Statistic) : ForecastProduct
{
    public override string Id => Statistic.Id;

    public override string Name => Statistic.Name;

    public override ValueKind Kind => Statistic.Kind;

    public override async Task<GridField> ResolveAsync(IFieldProvider fields, FieldQuery query, CancellationToken ct) =>
        (await fields.GetEnsembleAsync(query, ct)).Reduce(Statistic);
}
