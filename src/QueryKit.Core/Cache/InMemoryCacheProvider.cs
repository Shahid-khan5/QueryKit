using System.Collections.Concurrent;
using System.Reactive.Subjects;
using System.Reactive.Linq;

namespace QueryKit.Core.Cache;

/// <summary>
/// In-memory cache provider with automatic garbage collection.
/// Thread-safe and uses Rx.NET for invalidation events.
/// </summary>
public sealed class InMemoryCacheProvider : ICacheProvider, IDisposable
{
    private readonly ConcurrentDictionary<string, object> _cache = new();
    private readonly Subject<string> _invalidationSubject = new();
    private readonly Timer _gcTimer;
    private bool _disposed;

    public InMemoryCacheProvider()
    {
        // Run garbage collection every minute
        _gcTimer = new Timer(_ => CollectGarbage(), null, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));
    }

    public Task<CacheResult<T>?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        if (_cache.TryGetValue(key, out var obj) && obj is CacheEntry<T> entry)
        {
            if (entry.IsExpired)
            {
                _cache.TryRemove(key, out _);
                return Task.FromResult<CacheResult<T>?>(null);
            }

            // Update last access time (immutable update)
            var touchedEntry = entry.Touch();
            _cache.TryUpdate(key, touchedEntry, entry);

            var result = new CacheResult<T>(
                touchedEntry.Data,
                touchedEntry.IsStale,
                touchedEntry.CachedAt
            );

            return Task.FromResult<CacheResult<T>?>(result);
        }

        return Task.FromResult<CacheResult<T>?>(null);
    }

    public Task SetAsync<T>(string key, T data, CacheOptions options, CancellationToken cancellationToken = default)
    {
        var entry = new CacheEntry<T>(data, options);
        _cache[key] = entry;
        return Task.CompletedTask;
    }

    public Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        _cache.TryRemove(key, out _);
        _invalidationSubject.OnNext(key);
        return Task.CompletedTask;
    }

    public Task RemoveWhereAsync(Func<string, bool> predicate, CancellationToken cancellationToken = default)
    {
        var keysToRemove = _cache.Keys.Where(predicate).ToList();
        foreach (var key in keysToRemove)
        {
            _cache.TryRemove(key, out _);
            _invalidationSubject.OnNext(key);
        }
        return Task.CompletedTask;
    }

    public IDisposable OnInvalidated(string key, Action callback)
    {
        // Use Rx.NET for clean subscription management
        return _invalidationSubject
            .Where(k => k == key)
            .Subscribe(_ => callback());
    }

    public Task TouchAsync(string key, CancellationToken cancellationToken = default)
    {
        if (_cache.TryGetValue(key, out var obj))
        {
            // Type-agnostic touch - works with any CacheEntry<T>
            var entryType = obj.GetType();
            if (entryType.IsGenericType && entryType.GetGenericTypeDefinition() == typeof(CacheEntry<>))
            {
                var touchMethod = entryType.GetMethod(nameof(CacheEntry<object>.Touch));
                var touchedEntry = touchMethod?.Invoke(obj, null);
                if (touchedEntry != null)
                {
                    _cache.TryUpdate(key, touchedEntry, obj);
                }
            }
        }
        return Task.CompletedTask;
    }

    private void CollectGarbage()
    {
        if (_disposed) return;

        var expiredKeys = new List<string>();

        foreach (var kvp in _cache)
        {
            // Check if entry is expired using reflection (type-agnostic)
            var entryType = kvp.Value.GetType();
            if (entryType.IsGenericType && entryType.GetGenericTypeDefinition() == typeof(CacheEntry<>))
            {
                var isExpiredProperty = entryType.GetProperty(nameof(CacheEntry<object>.IsExpired));
                var isExpired = (bool)(isExpiredProperty?.GetValue(kvp.Value) ?? false);
                if (isExpired)
                {
                    expiredKeys.Add(kvp.Key);
                }
            }
        }

        foreach (var key in expiredKeys)
        {
            _cache.TryRemove(key, out _);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _gcTimer?.Dispose();
        _invalidationSubject?.Dispose();
        _cache.Clear();
    }
}
