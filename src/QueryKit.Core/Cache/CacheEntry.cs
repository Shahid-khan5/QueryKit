namespace QueryKit.Core.Cache;

/// <summary>
/// Represents a cached query result with metadata about freshness and expiration.
/// Immutable to prevent race conditions in multi-threaded access.
/// </summary>
internal sealed class CacheEntry<T>
{
    public T Data { get; }
    public DateTime CachedAt { get; }
    public DateTime LastAccessedAt { get; }
    public CacheOptions Options { get; }

    public CacheEntry(T data, CacheOptions options)
        : this(data, DateTime.UtcNow, DateTime.UtcNow, options)
    {
    }

    private CacheEntry(T data, DateTime cachedAt, DateTime lastAccessedAt, CacheOptions options)
    {
        Data = data;
        CachedAt = cachedAt;
        LastAccessedAt = lastAccessedAt;
        Options = options;
    }

    /// <summary>
    /// Indicates if the cached data is stale and should be refreshed in the background.
    /// </summary>
    public bool IsStale => DateTime.UtcNow - CachedAt > Options.StaleTime;

    /// <summary>
    /// Indicates if the cache entry has expired and should be removed.
    /// </summary>
    public bool IsExpired => DateTime.UtcNow - LastAccessedAt > Options.CacheTime;

    /// <summary>
    /// Creates a new entry with updated last accessed time.
    /// </summary>
    public CacheEntry<T> Touch()
    {
        return new CacheEntry<T>(Data, CachedAt, DateTime.UtcNow, Options);
    }

    /// <summary>
    /// Creates a new entry with updated data.
    /// </summary>
    public CacheEntry<T> WithData(T newData)
    {
        return new CacheEntry<T>(newData, DateTime.UtcNow, DateTime.UtcNow, Options);
    }
}
