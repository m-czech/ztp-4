using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Weather.Domain;

namespace Weather.Data.Download;

/// <summary>Fragment pliku pobierany nagłówkiem HTTP Range.</summary>
public sealed record ByteRange(long Offset, long Length);

public interface IGribDownloader
{
    Task<byte[]> DownloadAsync(Uri url, ByteRange? range, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(Uri url, CancellationToken cancellationToken);
}

/// <summary>
/// Pobiera dane HTTP z ograniczeniem równoległości i zapisuje je na dysku.
/// Prognozy z danego startu modelu się nie zmieniają, więc plik raz pobrany jest zawsze aktualny.
/// </summary>
public sealed class CachingHttpDownloader(
    IHttpClientFactory httpClientFactory,
    IOptions<WeatherOptions> options,
    ILogger<CachingHttpDownloader> logger) : IGribDownloader, IDisposable
{
    public const string HttpClientName = "forecast-data";

    private readonly SemaphoreSlim _throttle = new(options.Value.MaxConcurrentDownloads);

    public async Task<byte[]> DownloadAsync(Uri url, ByteRange? range, CancellationToken cancellationToken)
    {
        string path = CachePath(url, range);
        if (File.Exists(path))
        {
            return await File.ReadAllBytesAsync(path, cancellationToken);
        }

        byte[] data = await FetchAsync(url, range, cancellationToken);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        await File.WriteAllBytesAsync(temporary, data, cancellationToken);
        File.Move(temporary, path, overwrite: true);
        return data;
    }

    public async Task<bool> ExistsAsync(Uri url, CancellationToken cancellationToken)
    {
        await _throttle.WaitAsync(cancellationToken);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Head, url);
            using var response = await httpClientFactory.CreateClient(HttpClientName)
                .SendAsync(request, cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException e)
        {
            logger.LogWarning("Sprawdzenie {Url} nie powiodło się: {Message}", url, e.Message);
            return false;
        }
        finally
        {
            _throttle.Release();
        }
    }

    private async Task<byte[]> FetchAsync(Uri url, ByteRange? range, CancellationToken cancellationToken)
    {
        await _throttle.WaitAsync(cancellationToken);
        try
        {
            logger.LogInformation("Pobieranie {Url} {Range}", url, range);
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            if (range is not null)
            {
                request.Headers.Range = new RangeHeaderValue(range.Offset, range.Offset + range.Length - 1);
            }

            using var response = await httpClientFactory.CreateClient(HttpClientName)
                .SendAsync(request, cancellationToken);
            if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden)
            {
                throw new ForecastDataNotFoundException($"Dostawca nie ma danych: {url} ({(int)response.StatusCode}).");
            }

            response.EnsureSuccessStatusCode();
            byte[] data = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            // NOMADS dla nieistniejącego pola zwraca 200 z pustą treścią albo stronę HTML.
            if (data.Length == 0 || response.Content.Headers.ContentType?.MediaType == "text/html")
            {
                throw new ForecastDataNotFoundException($"Dostawca nie zwrócił danych dla {url}.");
            }

            return data;
        }
        finally
        {
            _throttle.Release();
        }
    }

    private string CachePath(Uri url, ByteRange? range)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{url}|{range?.Offset}|{range?.Length}"));
        return Path.Combine(options.Value.CacheDirectory, Convert.ToHexStringLower(hash)[..32] + ".bin");
    }

    public void Dispose() => _throttle.Dispose();
}
