namespace QueryKit.Core;

/// <summary>
/// Low-level cache storage for query data.
/// </summary>
/// <remarks>
/// This interface provides thread-safe access to cached query results.
/// Implementations should use concurrent data structures for thread safety.
/// </remarks>
public interface IQueryCache
{
    /// <summary>
    /// Gets a cached query result by key.
    /// </summary>
    /// <typeparam name="T">The type of cached data</typeparam>
    /// <param name="key">The query key</param>
    /// <returns>The cached query data, or null if not found</returns>
    CachedQuery<T>? GetQuery<T>(QueryKey key);

    /// <summary>
    /// Stores a query result in the cache.
    /// </summary>
    /// <typeparam name="T">The type of data to cache</typeparam>
    /// <param name="key">The query key</param>
    /// <param name="value">The cached query data</param>
    void SetQuery<T>(QueryKey key, CachedQuery<T> value);

    /// <summary>
    /// Invalidates (removes) a specific query from the cache.
    /// </summary>
    /// <param name="key">The query key to invalidate</param>
    /// <returns>True if the query was found and removed, false otherwise</returns>
    bool InvalidateQuery(QueryKey key);

    /// <summary>
    /// Invalidates all queries matching the predicate.
    /// </summary>
    /// <param name="predicate">Function to test each query key</param>
    /// <returns>The number of queries invalidated</returns>
    int InvalidateQueries(Func<QueryKey, bool> predicate);

    /// <summary>
    /// Clears all cached queries.
    /// </summary>
    void Clear();

    /// <summary>
    /// Evicts stale queries based on cache time settings.
    /// </summary>
    /// <returns>The number of queries evicted</returns>
    int EvictStaleQueries();
}
