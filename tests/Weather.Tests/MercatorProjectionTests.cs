using Weather.Domain;
using Weather.Rendering;

namespace Weather.Tests;

/// <summary>Wartości referencyjne policzone programem PROJ (`proj +proj=merc ...`, obraz ghcr.io/osgeo/proj).</summary>
public class MercatorProjectionTests
{
    [Theory]
    [InlineData(12, 55, 1335833.8895, 7326837.7150)]
    [InlineData(-120.5, -33.25, -13413998.6406, -3905107.9218)]
    [InlineData(179.9, 84, 20026376.3937, 18764656.2314)]
    public void Ellipsoidal_matches_proj(double lon, double lat, double x, double y)
    {
        var (px, py) = MercatorProjection.Wgs84.Forward(lon, lat);
        Assert.Equal(x, px, 3);
        Assert.Equal(y, py, 3);
    }

    [Theory]
    [InlineData(12, 55, 1335833.8895, 7361866.1131)]
    [InlineData(-120.5, -33.25, -13413998.6406, -3928534.4904)]
    [InlineData(179.9, 84, 20026376.3937, 18807214.0967)]
    public void Spherical_web_mercator_matches_proj(double lon, double lat, double x, double y)
    {
        var (px, py) = MercatorProjection.WebMercator.Forward(lon, lat);
        Assert.Equal(x, px, 3);
        Assert.Equal(y, py, 3);
    }

    [Fact]
    public void Latitude_of_true_scale_matches_proj()
    {
        // proj +proj=merc +lat_ts=56.5 +ellps=GRS80
        var grs80 = MercatorProjection.FromEllipsoid(6378137, 298.257222101, latitudeOfTrueScale: 56.5);
        var (x, y) = grs80.Forward(12, 55);
        Assert.Equal(739018.2165, x, 3);
        Assert.Equal(4053398.0930, y, 3);
    }

    [Theory]
    [InlineData(19.94, 50.06)]
    [InlineData(-75, -60)]
    [InlineData(150, 80)]
    public void Inverse_is_round_trip(double lon, double lat)
    {
        foreach (var projection in new[] { MercatorProjection.WebMercator, MercatorProjection.Wgs84 })
        {
            var (x, y) = projection.Forward(lon, lat);
            var (lon2, lat2) = projection.Inverse(x, y);
            Assert.Equal(lon, lon2, 9);
            Assert.Equal(lat, lat2, 9);
        }
    }

    [Fact]
    public void Tile_zero_covers_whole_web_mercator_world()
    {
        var extent = ProjectedExtent.FromTile(0, 0, 0);
        Assert.Equal(-20037508.342789244, extent.MinX, 6);
        Assert.Equal(20037508.342789244, extent.MaxY, 6);
        var (_, lat) = MercatorProjection.WebMercator.Inverse(0, extent.MaxY);
        Assert.Equal(85.0511287798, lat, 8);
    }

    [Fact]
    public void Extent_from_geobox_keeps_aspect_ratio()
    {
        var extent = ProjectedExtent.FromGeoBox(new GeoBox(-180, -85.0511287798, 180, 85.0511287798),
            MercatorProjection.WebMercator);
        Assert.Equal(512, extent.HeightFor(512));
    }
}
