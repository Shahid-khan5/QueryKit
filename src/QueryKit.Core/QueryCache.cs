using System.Collections.Concurrent;

namespace QueryKit.Core;

/// <summary>
/// Thread-safe cache storage for query data.
/// </summary>
/// <remarks>
/// This class uses a <see cref="ConcurrentDictionary{TKey, TValue}"/> for thread-safe
/// concurrent access to cached query results.
/// </remarks>
public class QueryCache : IQueryCache
{
    private readonly ConcurrentDictionary<QueryKey, object> _cache = new();

    /// <inheritdoc />
    public CachedQuery<T>? GetQuery<T>(QueryKey key)
    {
        if (key == null) throw new ArgumentNullException(nameof(key));

        return _cache.TryGetValue(key, out var value)
            ? value as CachedQuery<T>
            : null;
    }

    /// <inheritdoc />
    public void SetQuery<T>(QueryKey key, CachedQuery<T> value)
    {
        if (key == null) throw new ArgumentNullException(nameof(key));
        if (value == null) throw new ArgumentNullException(nameof(value));

        _cache[key] = value;
    }

    /// <inheritdoc />
    public bool InvalidateQuery(QueryKey key)
    {
        if (key == null) throw new ArgumentNullException(nameof(key));

        return _cache.TryRemove(key, out _);
    }

    /// <inheritdoc />
    public int InvalidateQueries(Func<QueryKey, bool> predicate)
    {
        if (predicate == null) throw new ArgumentNullException(nameof(predicate));

        var keysToRemove = _cache.Keys.Where(predicate).ToList();
        var count = 0;

        foreach (var key in keysToRemove)
        {
            if (_cache.TryRemove(key, out _))
            {
                count++;
            }
        }

        return count;
    }

    /// <inheritdoc />
    public void Clear()
    {
        _cache.Clear();
    }

    /// <inheritdoc />
    public int EvictStaleQueries()
    {
        // TODO: Implement cache time-based eviction
        // This requires storing cache metadata (last access time, cache time)
        // For now, return 0 as this is a future enhancement
        return 0;
    }
}
