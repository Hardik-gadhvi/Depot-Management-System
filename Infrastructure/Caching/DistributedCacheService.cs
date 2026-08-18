using System.Text.Json;
using Application.Interfaces;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Caching
{
    /// <summary>
    /// <see cref="ICacheService"/> over <see cref="IDistributedCache"/>, which is
    /// Redis when a connection string is configured and an in-process store when
    /// it is not. Callers see no difference.
    ///
    /// Every operation is failure-tolerant: if the cache is unreachable the
    /// request still succeeds by going to the database. A cache outage should
    /// slow the application down, not take it down.
    /// </summary>
    public class DistributedCacheService : ICacheService
    {
        private static readonly JsonSerializerOptions SerializerOptions =
            new(JsonSerializerDefaults.Web);

        private static readonly TimeSpan DefaultExpiry = TimeSpan.FromMinutes(15);

        private readonly IDistributedCache _cache;
        private readonly ILogger<DistributedCacheService> _logger;

        public DistributedCacheService(
            IDistributedCache cache,
            ILogger<DistributedCacheService> logger)
        {
            _cache = cache;
            _logger = logger;
        }

        public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
            where T : class
        {
            try
            {
                var payload = await _cache.GetStringAsync(key, cancellationToken);

                return payload is null
                    ? null
                    : JsonSerializer.Deserialize<T>(payload, SerializerOptions);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Includes a deserialisation failure after a DTO shape change —
                // treating it as a miss lets the entry be rewritten rather than
                // failing every request until the key expires.
                _logger.LogWarning(ex, "Cache read failed for {CacheKey}; falling through", key);
                return null;
            }
        }

        public async Task SetAsync<T>(
            string key,
            T value,
            TimeSpan? expiry = null,
            CancellationToken cancellationToken = default)
            where T : class
        {
            try
            {
                var options = new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = expiry ?? DefaultExpiry
                };

                await _cache.SetStringAsync(
                    key,
                    JsonSerializer.Serialize(value, SerializerOptions),
                    options,
                    cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Cache write failed for {CacheKey}", key);
            }
        }

        public async Task RemoveAsync(string key, CancellationToken cancellationToken = default)
        {
            try
            {
                await _cache.RemoveAsync(key, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // A failed eviction is the one case worth an error: it can leave
                // stale data visible until the entry expires on its own.
                _logger.LogError(ex, "Cache eviction failed for {CacheKey}", key);
            }
        }

        public async Task<T> GetOrCreateAsync<T>(
            string key,
            Func<CancellationToken, Task<T>> factory,
            TimeSpan? expiry = null,
            CancellationToken cancellationToken = default)
            where T : class
        {
            var cached = await GetAsync<T>(key, cancellationToken);

            if (cached is not null)
            {
                return cached;
            }

            var value = await factory(cancellationToken);

            if (value is not null)
            {
                await SetAsync(key, value, expiry, cancellationToken);
            }

            // A factory that returns null is a caller contract violation rather
            // than a cache concern; the annotation says so instead of silently
            // widening the return type for every consumer.
            return value!;
        }
    }
}
