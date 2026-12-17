namespace Weather.Data;

/// <summary>Konfiguracja (sekcja "Weather" w appsettings.json / zmienne Weather__*).</summary>
public sealed class WeatherOptions
{
    public const string Section = "Weather";

    /// <summary>Katalog podręcznej pamięci dyskowej pobranych plików GRIB.</summary>
    public string CacheDirectory { get; set; } = Path.Combine(Path.GetTempPath(), "pogoda-cache");

    /// <summary>Po ilu godzinach pliki z pamięci dyskowej są usuwane.</summary>
    public int CacheRetentionHours { get; set; } = 48;

    /// <summary>Limit pamięci RAM na zdekodowane pola.</summary>
    public int MemoryCacheMegabytes { get; set; } = 1024;

    /// <summary>Maksymalna liczba równoległych pobrań (NOMADS blokuje zbyt agresywnych klientów).</summary>
    public int MaxConcurrentDownloads { get; set; } = 4;

    /// <summary>Ile ostatnich dostępnych startów modelu pokazywać.</summary>
    public int RunsToList { get; set; } = 4;

    /// <summary>Ścieżka do libeccodes.so / eccodes.dll; puste = wyszukiwanie standardowe.</summary>
    public string? EccodesLibraryPath { get; set; }

    public string NomadsBaseUrl { get; set; } = "https://nomads.ncep.noaa.gov";

    public string EcmwfBaseUrl { get; set; } = "https://data.ecmwf.int/forecasts";
}
