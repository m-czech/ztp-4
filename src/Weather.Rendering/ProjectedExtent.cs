using Weather.Domain;

namespace Weather.Rendering;

/// <summary>Prostokąt we współrzędnych odwzorowania (metry).</summary>
public sealed record ProjectedExtent(double MinX, double MinY, double MaxX, double MaxY)
{
    public double Width => MaxX - MinX;

    public double Height => MaxY - MinY;

    public static ProjectedExtent FromGeoBox(GeoBox box, IMapProjection projection)
    {
        var (minX, minY) = projection.Forward(box.West, box.South);
        var (maxX, maxY) = projection.Forward(box.East, box.North);
        return new ProjectedExtent(minX, minY, maxX, maxY);
    }

    /// <summary>Kafelek XYZ (schemat OSM/Google) w Web Mercatorze.</summary>
    public static ProjectedExtent FromTile(int z, int x, int y)
    {
        int tiles = 1 << z;
        if (z is < 0 or > 22 || x < 0 || y < 0 || x >= tiles || y >= tiles)
        {
            throw new ArgumentException($"Niepoprawny kafelek {z}/{x}/{y}.");
        }

        double half = MercatorProjection.WebMercator.HalfWorldWidth;
        double size = 2 * half / tiles;
        return new ProjectedExtent(-half + x * size, half - (y + 1) * size, -half + (x + 1) * size, half - y * size);
    }

    /// <summary>Wysokość obrazu zachowująca proporcje odwzorowania przy danej szerokości.</summary>
    public int HeightFor(int width) => Math.Max(1, (int)Math.Round(width * Height / Width));
}
