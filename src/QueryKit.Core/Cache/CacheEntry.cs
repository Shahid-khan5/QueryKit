namespace QueryKit.Core.Cache;

/// <summary>
/// Represents a cached query result with metadata about freshness and expiration.
/// </summary>
internal sealed class CacheEntry<T>
{
    public T Data { get; set; }
    public DateTime CachedAt { get; set; }
    public DateTime LastAccessedAt { get; set; }
    public CacheOptions Options { get; set; }

    public CacheEntry(T data, CacheOptions options)
    {
        Data = data;
        CachedAt = DateTime.UtcNow;
        LastAccessedAt = DateTime.UtcNow;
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
    /// Updates the last accessed time to prevent garbage collection.
    /// </summary>
    public void Touch()
    {
        LastAccessedAt = DateTime.UtcNow;
    }
}
