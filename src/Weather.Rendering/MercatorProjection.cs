namespace Weather.Rendering;

/// <summary>Odwzorowanie kartograficzne: (λ, φ) w stopniach ↔ (x, y) w metrach.</summary>
public interface IMapProjection
{
    (double X, double Y) Forward(double lon, double lat);

    (double Lon, double Lat) Inverse(double x, double y);
}

/// <summary>
/// Odwzorowanie Mercatora wg PROJ (https://proj.org/en/stable/operations/projections/merc.html):
/// <code>
/// x = k0·a·(λ − λ0)
/// y = k0·a·ln( tan(π/4 + φ/2) · ((1 − e·sinφ)/(1 + e·sinφ))^(e/2) )
/// k0 = cos(φts) / √(1 − e²·sin²φts)
/// </code>
/// Dla e = 0 jest to wariant sferyczny – „Web Mercator” (EPSG:3857) używany przez OpenStreetMap.
/// </summary>
public sealed class MercatorProjection : IMapProjection
{
    /// <summary>Szerokość, powyżej której y dąży do nieskończoności – obcinamy.</summary>
    public const double MaxLatitude = 89.5;

    private const double Deg = Math.PI / 180;
    private readonly double _a;
    private readonly double _e;
    private readonly double _k0;
    private readonly double _lon0;

    public MercatorProjection(double semiMajorAxis, double eccentricity = 0, double latitudeOfTrueScale = 0,
        double centralMeridian = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(semiMajorAxis);
        if (eccentricity is < 0 or >= 1)
        {
            throw new ArgumentOutOfRangeException(nameof(eccentricity));
        }

        _a = semiMajorAxis;
        _e = eccentricity;
        _lon0 = centralMeridian;
        double sinTs = Math.Sin(latitudeOfTrueScale * Deg);
        _k0 = Math.Cos(latitudeOfTrueScale * Deg) / Math.Sqrt(1 - _e * _e * sinTs * sinTs);
    }

    /// <summary>EPSG:3857 – sfera o promieniu półosi WGS84 (kafelki OSM/Leaflet).</summary>
    public static MercatorProjection WebMercator { get; } = new(6378137.0);

    /// <summary>+proj=merc +ellps=WGS84 – wariant elipsoidalny.</summary>
    public static MercatorProjection Wgs84 { get; } = FromEllipsoid(6378137.0, 298.257223563);

    /// <summary>Połowa szerokości mapy świata w metrach (x dla λ = λ0 ± 180°).</summary>
    public double HalfWorldWidth => Math.PI * _a * _k0;

    public static MercatorProjection FromEllipsoid(double semiMajorAxis, double inverseFlattening,
        double latitudeOfTrueScale = 0)
    {
        double f = 1 / inverseFlattening;
        return new MercatorProjection(semiMajorAxis, Math.Sqrt(f * (2 - f)), latitudeOfTrueScale);
    }

    public (double X, double Y) Forward(double lon, double lat)
    {
        double phi = Math.Clamp(lat, -MaxLatitude, MaxLatitude) * Deg;
        double esin = _e * Math.Sin(phi);
        double y = _k0 * _a * Math.Log(Math.Tan(Math.PI / 4 + phi / 2) * Math.Pow((1 - esin) / (1 + esin), _e / 2));
        return (_k0 * _a * (lon - _lon0) * Deg, y);
    }

    public (double Lon, double Lat) Inverse(double x, double y)
    {
        double t = Math.Exp(-y / (_a * _k0));
        double phi = Math.PI / 2 - 2 * Math.Atan(t);
        for (int iteration = 0; _e > 0 && iteration < 15; iteration++)
        {
            double esin = _e * Math.Sin(phi);
            double next = Math.PI / 2 - 2 * Math.Atan(t * Math.Pow((1 - esin) / (1 + esin), _e / 2));
            bool converged = Math.Abs(next - phi) < 1e-12;
            phi = next;
            if (converged)
            {
                break;
            }
        }

        return (x / (_a * _k0) / Deg + _lon0, phi / Deg);
    }
}
