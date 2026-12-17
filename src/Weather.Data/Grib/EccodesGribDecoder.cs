using Weather.Domain;
using Weather.Eccodes;

namespace Weather.Data.Grib;

/// <summary>Metadane komunikatu GRIB potrzebne do wyboru właściwego pola.</summary>
public sealed record GribMessageInfo(string ShortName, long Level, long StartStep, long EndStep, long Number);

/// <summary>Zdekodowane pole w jednostkach z pliku; brakujące wartości (bitmapa) jako NaN.</summary>
public sealed record DecodedField(GribMessageInfo Info, LatLonGrid Grid, double[] Values);

public interface IGribDecoder
{
    IReadOnlyList<DecodedField> Decode(byte[] data);
}

/// <summary>Dekoder GRIB1/GRIB2 oparty na ecCodes (siatki regular_ll).</summary>
public sealed class EccodesGribDecoder : IGribDecoder
{
    // Domyślny kontekst ecCodes nie musi być bezpieczny wątkowo (zależy od opcji kompilacji).
    private static readonly Lock NativeLock = new();

    public IReadOnlyList<DecodedField> Decode(byte[] data)
    {
        lock (NativeLock)
        {
            var fields = new List<DecodedField>();
            foreach (var message in GribReader.ReadAll(data))
            {
                using (message)
                {
                    fields.Add(DecodeMessage(message));
                }
            }

            return fields;
        }
    }

    private static DecodedField DecodeMessage(GribMessage message)
    {
        string gridType = message.GetString("gridType");
        if (gridType != "regular_ll")
        {
            throw new NotSupportedException($"Nieobsługiwany typ siatki GRIB: {gridType}.");
        }

        if (message.GetLong("iScansNegatively") != 0 || message.GetLong("jPointsAreConsecutive") != 0)
        {
            throw new NotSupportedException("Nieobsługiwany tryb skanowania siatki GRIB.");
        }

        int ni = (int)message.GetLong("Ni"), nj = (int)message.GetLong("Nj");
        double lat0 = message.GetDouble("latitudeOfFirstGridPointInDegrees");
        double lat1 = message.GetDouble("latitudeOfLastGridPointInDegrees");
        double lon0 = message.GetDouble("longitudeOfFirstGridPointInDegrees");
        double lon1 = message.GetDouble("longitudeOfLastGridPointInDegrees");
        // Kroki liczone z pierwszego/ostatniego punktu są dokładniejsze niż zaokrąglone przyrosty z nagłówka.
        double dLon = ni > 1 ? LatLonGrid.Wrap360(lon1 - lon0) / (ni - 1) : 1;
        double dLat = nj > 1 ? (lat1 - lat0) / (nj - 1) : 0;
        var grid = new LatLonGrid(ni, nj, lat0, lon0, dLat, dLon);

        double[] values = message.GetDoubleArray("values");
        if (message.GetLong("bitmapPresent") != 0)
        {
            double missing = message.GetDouble("missingValue");
            for (int k = 0; k < values.Length; k++)
            {
                if (values[k] == missing)
                {
                    values[k] = double.NaN;
                }
            }
        }

        var info = new GribMessageInfo(
            message.GetString("shortName"),
            LongOrZero(message, "level"),
            LongOrZero(message, "startStep"),
            LongOrZero(message, "endStep"),
            LongOrZero(message, "number"));
        return new DecodedField(info, grid, values);
    }

    private static long LongOrZero(GribMessage message, string key) =>
        message.IsDefined(key) ? message.GetLong(key) : 0;
}
