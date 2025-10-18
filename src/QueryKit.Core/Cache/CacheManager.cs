using System.Collections.Concurrent;

namespace QueryKit.Core.Cache;

/// <summary>
/// Singleton cache manager that stores and manages query results across the application.
/// Thread-safe and supports automatic garbage collection of expired entries.
/// </summary>
/// <remarks>
/// DEPRECATED: Use ICacheProvider implementations instead (InMemoryCacheProvider, RedisCacheProvider, etc.).
/// This class is kept for backward compatibility and will be removed in a future version.
/// Configure your cache provider using QueryKitConfiguration.
/// </remarks>
[Obsolete("Use ICacheProvider implementations via QueryKitConfiguration instead. This will be removed in v2.0.")]
public sealed class CacheManager
{
    private static readonly Lazy<CacheManager> _instance = new(() => new CacheManager());
    private readonly ConcurrentDictionary<string, object> _cache = new();
    private readonly ConcurrentDictionary<string, List<WeakReference<Action>>> _invalidationCallbacks = new();
    private readonly Timer _gcTimer;

    private CacheManager()
    {
        // Run garbage collection every minute
        _gcTimer = new Timer(_ => CollectGarbage(), null, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));
    }

    /// <summary>
    /// Gets the singleton instance of the cache manager.
    /// </summary>
    [Obsolete("Use QueryKitConfiguration.Instance.CacheProvider instead.")]
    public static CacheManager Instance => _instance.Value;

    /// <summary>
    /// Gets cached data for the specified key.
    /// </summary>
    /// <returns>Cached data and whether it's stale, or null if not found or expired.</returns>
    public (T? Data, bool IsStale)? Get<T>(string key)
    {
        if (_cache.TryGetValue(key, out var obj) && obj is CacheEntry<T> entry)
        {
            if (entry.IsExpired)
            {
                _cache.TryRemove(key, out _);
                return null;
            }

            // Update with touched entry (immutable update)
            var touchedEntry = entry.Touch();
            _cache.TryUpdate(key, touchedEntry, entry);
            
            return (touchedEntry.Data, touchedEntry.IsStale);
        }

        return null;
    }

    /// <summary>
    /// Sets cached data for the specified key.
    /// </summary>
    public void Set<T>(string key, T data, CacheOptions options)
    {
        var entry = new CacheEntry<T>(data, options);
        _cache[key] = entry;
    }

    /// <summary>
    /// Updates an existing cache entry using an updater function.
    /// </summary>
    /// <returns>True if the entry was found and updated, false otherwise.</returns>
    public bool Update<T>(string key, Func<T, T> updater)
    {
        while (true)
        {
            if (!_cache.TryGetValue(key, out var obj) || obj is not CacheEntry<T> entry)
                return false;

            var newData = updater(entry.Data);
            var newEntry = entry.WithData(newData);
            
            // Atomic compare-and-swap to prevent race conditions
            if (_cache.TryUpdate(key, newEntry, entry))
                return true;
            
            // Another thread modified it, retry
        }
    }

    /// <summary>
    /// Invalidates (removes) a specific cache entry.
    /// </summary>
    public void Invalidate(string key)
    {
        _cache.TryRemove(key, out _);
        NotifyInvalidation(key);
    }

    /// <summary>
    /// Invalidates all cache entries matching the predicate.
    /// </summary>
    public void InvalidateWhere(Func<string, bool> predicate)
    {
        var keysToRemove = _cache.Keys.Where(predicate).ToList();
        foreach (var key in keysToRemove)
        {
            _cache.TryRemove(key, out _);
            NotifyInvalidation(key);
        }
    }

    /// <summary>
    /// Invalidates all cache entries with keys starting with the specified prefix.
    /// </summary>
    public void InvalidatePrefix(string prefix)
    {
        var keysToRemove = _cache.Keys.Where(key => key.StartsWith(prefix, StringComparison.Ordinal)).ToList();
        System.Diagnostics.Debug.WriteLine($"[CacheManager] InvalidatePrefix: {prefix} - Found {keysToRemove.Count} keys to invalidate");
        foreach (var key in keysToRemove)
        {
            System.Diagnostics.Debug.WriteLine($"[CacheManager] Invalidating key: {key}");
            _cache.TryRemove(key, out _);
            NotifyInvalidation(key);
        }
    }

    /// <summary>
    /// Clears all cached data.
    /// </summary>
    public void Clear()
    {
        var keys = _cache.Keys.ToList();
        _cache.Clear();
        foreach (var key in keys)
        {
            NotifyInvalidation(key);
        }
    }

    /// <summary>
    /// Subscribes to invalidation events for a specific cache key.
    /// </summary>
    /// <returns>Action to unsubscribe from the event.</returns>
    public Action OnInvalidated(string key, Action callback)
    {
        var callbacks = _invalidationCallbacks.GetOrAdd(key, _ => new List<WeakReference<Action>>());
        var weakRef = new WeakReference<Action>(callback);
        
        lock (callbacks)
        {
            callbacks.Add(weakRef);
        }

        // Return unsubscribe action
        return () =>
        {
            lock (callbacks)
            {
                callbacks.Remove(weakRef);
            }
        };
    }

    /// <summary>
    /// Removes expired cache entries to free up memory.
    /// </summary>
    private void CollectGarbage()
    {
        var expiredKeys = new List<string>();

        foreach (var kvp in _cache)
        {
            if (kvp.Value is CacheEntry<object> entry && entry.IsExpired)
            {
                expiredKeys.Add(kvp.Key);
            }
        }

        foreach (var key in expiredKeys)
        {
            _cache.TryRemove(key, out _);
        }

        // Clean up dead weak references
        foreach (var kvp in _invalidationCallbacks.ToList())
        {
            var callbacks = kvp.Value;
            lock (callbacks)
            {
                callbacks.RemoveAll(wr => !wr.TryGetTarget(out _));
                if (callbacks.Count == 0)
                {
                    _invalidationCallbacks.TryRemove(kvp.Key, out _);
                }
            }
        }
    }

    /// <summary>
    /// Notifies all subscribers that a cache key has been invalidated.
    /// </summary>
    private void NotifyInvalidation(string key)
    {
        if (_invalidationCallbacks.TryGetValue(key, out var callbacks))
        {
            System.Diagnostics.Debug.WriteLine($"[CacheManager] NotifyInvalidation: {key} - Found {callbacks.Count} callbacks");
            lock (callbacks)
            {
                foreach (var weakRef in callbacks.ToList())
                {
                    if (weakRef.TryGetTarget(out var callback))
                    {
                        System.Diagnostics.Debug.WriteLine($"[CacheManager] Invoking callback for key: {key}");
                        callback();
                    }
                }
            }
        }
        else
        {
            System.Diagnostics.Debug.WriteLine($"[CacheManager] NotifyInvalidation: {key} - No callbacks registered");
        }
    }
}
