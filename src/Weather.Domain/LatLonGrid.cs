namespace Weather.Domain;

/// <summary>
/// Regularna siatka szerokość/długość geograficzna (GRIB gridType = regular_ll).
/// Punkty zapisane wierszami: wiersz j ma szerokość Lat0 + j·DLat, kolumna i długość Lon0 + i·DLon.
/// </summary>
public sealed record LatLonGrid
{
    private const double Tolerance = 1e-6;

    public LatLonGrid(int ni, int nj, double lat0, double lon0, double dLat, double dLon)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(ni, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(nj, 1);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(dLon);
        if (nj > 1 && dLat == 0)
        {
            throw new ArgumentException("Krok szerokości nie może być zerowy.", nameof(dLat));
        }

        Ni = ni;
        Nj = nj;
        Lat0 = lat0;
        Lon0 = lon0;
        DLat = dLat;
        DLon = dLon;
    }

    public int Ni { get; }
    public int Nj { get; }
    public double Lat0 { get; }
    public double Lon0 { get; }
    public double DLat { get; }
    public double DLon { get; }

    public int Size => Ni * Nj;

    /// <summary>Czy siatka obiega całą kulę ziemską w długości (ostatnia kolumna sąsiaduje z pierwszą).</summary>
    public bool WrapsLongitude => Math.Abs(Ni * DLon - 360.0) < DLon / 2;

    public double Latitude(int j) => Lat0 + j * DLat;

    public double Longitude(int i) => Lon0 + i * DLon;

    public int IndexOf(int i, int j) => j * Ni + i;

    /// <summary>Ułamkowe indeksy (i, j) punktu albo null, gdy punkt leży poza siatką.</summary>
    public (double I, double J)? Locate(double lat, double lon)
    {
        double j = DLat == 0 ? 0 : (lat - Lat0) / DLat;
        if (j < -Tolerance || j > Nj - 1 + Tolerance)
        {
            return null;
        }

        double i = (Wrap360(lon - Lon0 + Tolerance * DLon) - Tolerance * DLon) / DLon;
        if (!WrapsLongitude && i > Ni - 1 + Tolerance)
        {
            return null;
        }

        return (Math.Clamp(i, 0, WrapsLongitude ? Ni : Ni - 1), Math.Clamp(j, 0, Nj - 1));
    }

    /// <summary>Siatka (północ → południe) pokrywająca prostokąt z krokiem tej siatki pomnożonym przez stride.</summary>
    public LatLonGrid Covering(GeoBox box, int stride)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(stride, 1);
        double dLat = Math.Abs(DLat == 0 ? DLon : DLat) * stride;
        double dLon = DLon * stride;
        int nj = (int)Math.Floor((box.North - box.South) / dLat + Tolerance) + 1;
        int ni = (int)Math.Floor((box.East - box.West) / dLon + Tolerance) + 1;
        return new LatLonGrid(ni, nj, box.North, box.West, -dLat, dLon);
    }

    public static double Wrap360(double degrees)
    {
        double r = degrees % 360.0;
        return r < 0 ? r + 360.0 : r;
    }
}
