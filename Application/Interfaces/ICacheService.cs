namespace Application.Interfaces
{
    /// <summary>
    /// Cache abstraction over whatever store is configured.
    ///
    /// Deliberately small. Only read-heavy reference data goes through here —
    /// divisions, depots, roles, part categories. Transactional data is never
    /// cached: a stale stock balance or purchase-request status is worse than a
    /// slow one.
    /// </summary>
    public interface ICacheService
    {
        Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
            where T : class;

        Task SetAsync<T>(
            string key,
            T value,
            TimeSpan? expiry = null,
            CancellationToken cancellationToken = default)
            where T : class;

        Task RemoveAsync(string key, CancellationToken cancellationToken = default);

        /// <summary>
        /// Returns the cached value, or runs the factory and caches the result.
        ///
        /// A factory returning null is not cached — otherwise a transient failure
        /// would be remembered for the whole expiry window.
        /// </summary>
        Task<T> GetOrCreateAsync<T>(
            string key,
            Func<CancellationToken, Task<T>> factory,
            TimeSpan? expiry = null,
            CancellationToken cancellationToken = default)
            where T : class;
    }

    /// <summary>
    /// Cache keys in one place so a writer and a reader cannot disagree about
    /// the string — the classic cause of a cache that never invalidates.
    /// </summary>
    public static class CacheKeys
    {
        public const string Divisions = "reference:divisions";
        public const string Depots = "reference:depots";
        public const string Roles = "reference:roles";
        public const string PartCategoryTree = "reference:part-category-tree";

        /// <summary>Reference data changes rarely; an hour is a reasonable ceiling.</summary>
        public static readonly TimeSpan ReferenceDataExpiry = TimeSpan.FromHours(1);
    }
}
