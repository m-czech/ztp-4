using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Weather.Data.Caching;

/// <summary>
/// Pamięć podręczna RAM z limitem rozmiaru, która scala równoczesne żądania tego samego klucza
/// (np. kilkanaście kafelków mapy proszących jednocześnie o to samo pole) w jedno wyliczenie.
/// </summary>
public sealed class CoalescingCache : IDisposable
{
    private readonly MemoryCache _cache;
    private readonly ConcurrentDictionary<object, Lazy<Task<object>>> _inFlight = new();

    public CoalescingCache(IOptions<WeatherOptions> options) =>
        _cache = new MemoryCache(new MemoryCacheOptions
        {
            SizeLimit = (long)options.Value.MemoryCacheMegabytes * 1024 * 1024,
        });

    /// <param name="factory">Wykonywane bez tokenu anulowania wywołującego – wynik jest współdzielony.</param>
    public async Task<T> GetOrCreateAsync<T>(object key, Func<Task<T>> factory, Func<T, long> size,
        CancellationToken cancellationToken, TimeSpan? lifetime = null)
        where T : class
    {
        if (_cache.TryGetValue(key, out T? cached))
        {
            return cached!;
        }

        var pending = _inFlight.GetOrAdd(key, k => new Lazy<Task<object>>(async () =>
        {
            try
            {
                T value = await factory();
                _cache.Set(key, value, new MemoryCacheEntryOptions
                {
                    Size = Math.Max(1, size(value)),
                    AbsoluteExpirationRelativeToNow = lifetime,
                    SlidingExpiration = lifetime is null ? TimeSpan.FromHours(6) : null,
                });
                return value;
            }
            finally
            {
                _inFlight.TryRemove(key, out _);
            }
        }));

        return (T)await pending.Value.WaitAsync(cancellationToken);
    }

    public void Dispose() => _cache.Dispose();
}
