using Weather.Domain;

namespace Weather.Tests;

public class GridFieldTests
{
    /// <summary>Globalna siatka 90° jak w GFS: od 90°N w dół, długość 0..270°E.</summary>
    private static readonly LatLonGrid Global = new(4, 3, 90, 0, -90, 90);

    private static GridField Field(params float[] values) => new(Global, values, "u");

    [Fact]
    public void Grid_wraps_longitude_when_covering_360_degrees()
    {
        Assert.True(Global.WrapsLongitude);
        Assert.False(new LatLonGrid(4, 3, 90, 0, -90, 45).WrapsLongitude);
    }

    [Fact]
    public void Sample_hits_grid_points_exactly()
    {
        var field = Field(0, 1, 2, 3, 10, 11, 12, 13, 20, 21, 22, 23);
        Assert.Equal(11, field.Sample(0, 90));
        Assert.Equal(23, field.Sample(-90, 270));
        Assert.Equal(11, field.Sample(0, -270)); // -270° ≡ 90°E
    }

    [Fact]
    public void Sample_interpolates_bilinearly_and_across_antimeridian()
    {
        var field = Field(0, 1, 2, 3, 10, 11, 12, 13, 20, 21, 22, 23);
        Assert.Equal(10.5f, field.Sample(0, 45));
        Assert.Equal(15.5f, field.Sample(-45, 45));
        Assert.Equal(11.5f, field.Sample(0, 315)); // między 270°E (13) i 0°E (10)
    }

    [Fact]
    public void Sample_skips_missing_values()
    {
        var field = Field(0, 1, 2, 3, 10, float.NaN, 12, 13, 20, 21, 22, 23);
        Assert.Equal(10f, field.Sample(0, 45));
        Assert.True(float.IsNaN(field.Sample(0, 90))); // dokładnie w punkcie bez danych
    }

    [Fact]
    public void Regional_grid_returns_nan_outside()
    {
        var grid = new LatLonGrid(3, 2, 50, 10, -1, 1); // 10..12°E, 50..49°N
        var field = new GridField(grid, [1, 2, 3, 4, 5, 6], "u");
        Assert.Equal(3f, field.Sample(49.5, 10.5)); // (1+2+4+5)/4
        Assert.True(float.IsNaN(field.Sample(49.5, 13)));
        Assert.True(float.IsNaN(field.Sample(48, 11)));
    }

    [Fact]
    public void Covering_and_resample_produce_subset()
    {
        var grid = new LatLonGrid(360, 181, 90, 0, -1, 1);
        var values = Enumerable.Range(0, grid.Size).Select(k => (float)k).ToArray();
        var field = new GridField(grid, values, "u");

        var subset = field.Resample(grid.Covering(new GeoBox(-2, 49, 2, 51), stride: 2));

        Assert.Equal(3, subset.Grid.Ni);
        Assert.Equal(2, subset.Grid.Nj);
        Assert.Equal(field.Sample(51, 358), subset[0, 0]);
        Assert.Equal(field.Sample(49, 2), subset[2, 1]);
    }

    [Fact]
    public void Combine_applies_formula_pointwise()
    {
        var u = Field(3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        var v = Field(4, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        var wind = (DerivedVariable)VariableCatalog.Default.Get(VariableIds.WindSpeed10m);
        Assert.Equal(5f, wind.Compute([u, v])[0, 0]);
    }

    [Fact]
    public void Summary_ignores_missing_values()
    {
        var summary = Field(1, 2, 3, float.NaN, 5, 6, 7, 8, 9, 10, 11, 12).Summarize();
        Assert.Equal(1, summary.Min);
        Assert.Equal(12, summary.Max);
        Assert.Equal(11, summary.ValidPoints);
    }

    [Fact]
    public void Step_schedule_expands_ranges()
    {
        var schedule = new StepSchedule((0, 6, 3), (12, 24, 12));
        Assert.Equal([0, 3, 6, 12, 24], schedule.Steps);
        Assert.Equal(24, schedule.Last);
        Assert.False(schedule.Contains(9));
    }
}
