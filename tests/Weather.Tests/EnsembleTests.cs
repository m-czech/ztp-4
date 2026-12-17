using Weather.Domain;

namespace Weather.Tests;

public class EnsembleTests
{
    private static readonly LatLonGrid Grid = new(2, 1, 0, 0, 0, 1);

    private static Ensemble Create(params float[][] members) => new(
        Enumerable.Range(1, members.Length).ToArray(),
        members.Select(v => new GridField(Grid, v, "°C")).ToArray());

    [Fact]
    public void Statistics_are_computed_per_grid_point()
    {
        var ensemble = Create([1, 10], [2, 20], [3, float.NaN], [6, 30]);

        Assert.Equal([3f, 20f], ensemble.Reduce(new EnsembleMean()).Values.ToArray());
        Assert.Equal([1f, 10f], ensemble.Reduce(new EnsembleMinimum()).Values.ToArray());
        Assert.Equal([6f, 30f], ensemble.Reduce(new EnsembleMaximum()).Values.ToArray());
        Assert.Equal(MathF.Sqrt(3.5f), ensemble.Reduce(new EnsembleSpread())[0, 0], 5);
    }

    [Fact]
    public void Probability_counts_members_beyond_threshold()
    {
        var ensemble = Create([1, 10], [2, 20], [3, 30], [6, 40]);
        var above = ensemble.Reduce(new ThresholdProbability(2.5, above: true));
        var below = ensemble.Reduce(new ThresholdProbability(25, above: false));

        Assert.Equal("%", above.Unit);
        Assert.Equal(50f, above[0, 0]);
        Assert.Equal(100f, above[1, 0]);
        Assert.Equal(50f, below[1, 0]);
    }

    [Fact]
    public void Members_must_share_grid()
    {
        var other = new LatLonGrid(2, 1, 0, 0, 0, 2);
        Assert.Throws<ArgumentException>(() => new Ensemble([1, 2],
            [new GridField(Grid, [1, 2], "u"), new GridField(other, [1, 2], "u")]));
    }

    [Fact]
    public void Sample_returns_value_of_every_member()
    {
        var values = Create([1, 3], [5, 7]).Sample(0, 0.5);
        Assert.Equal([new MemberValue(1, 2), new MemberValue(2, 6)], values);
    }

    [Theory]
    [InlineData("member-7", "member-7", ValueKind.Physical)]
    [InlineData("mean", "mean", ValueKind.Physical)]
    [InlineData("SPREAD", "spread", ValueKind.Dispersion)]
    [InlineData("min", "min", ValueKind.Physical)]
    [InlineData("max", "max", ValueKind.Physical)]
    [InlineData("prob-above-25", "prob-above-25", ValueKind.Probability)]
    [InlineData("prob-below--2.5", "prob-below--2.5", ValueKind.Probability)]
    public void Products_are_parsed_from_text(string text, string id, ValueKind kind)
    {
        var product = ForecastProduct.Parse(text);
        Assert.Equal(id, product.Id);
        Assert.Equal(kind, product.Kind);
    }

    [Theory]
    [InlineData("median")]
    [InlineData("member-x")]
    [InlineData("prob-above-abc")]
    public void Unknown_products_are_rejected(string text) =>
        Assert.Throws<ArgumentException>(() => ForecastProduct.Parse(text));
}
