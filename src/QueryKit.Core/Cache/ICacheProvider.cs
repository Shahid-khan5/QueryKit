namespace QueryKit.Core.Cache;

/// <summary>
/// Abstraction for cache providers (in-memory, Redis, distributed cache, etc.).
/// Implementations must be thread-safe.
/// </summary>
public interface ICacheProvider
{
    /// <summary>
    /// Gets cached data for the specified key.
    /// </summary>
    /// <returns>Cached data and metadata, or null if not found or expired.</returns>
    Task<CacheResult<T>?> GetAsync<T>(string key, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sets cached data for the specified key.
    /// </summary>
    Task SetAsync<T>(string key, T data, CacheOptions options, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes a specific cache entry.
    /// </summary>
    Task RemoveAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes all cache entries matching the predicate.
    /// </summary>
    Task RemoveWhereAsync(Func<string, bool> predicate, CancellationToken cancellationToken = default);

    /// <summary>
    /// Subscribes to cache invalidation events for a specific key.
    /// Returns an unsubscribe action.
    /// </summary>
    IDisposable OnInvalidated(string key, Action callback);

    /// <summary>
    /// Updates the last access time for a cache entry (for LRU eviction).
    /// </summary>
    Task TouchAsync(string key, CancellationToken cancellationToken = default);
}

/// <summary>
/// Result of a cache lookup containing data and metadata.
/// </summary>
public readonly struct CacheResult<T>
{
    public T Data { get; }
    public bool IsStale { get; }
    public DateTimeOffset CachedAt { get; }
    public DateTimeOffset? ExpiresAt { get; }

    public CacheResult(T data, bool isStale, DateTimeOffset cachedAt, DateTimeOffset? expiresAt = null)
    {
        Data = data;
        IsStale = isStale;
        CachedAt = cachedAt;
        ExpiresAt = expiresAt;
    }
}
