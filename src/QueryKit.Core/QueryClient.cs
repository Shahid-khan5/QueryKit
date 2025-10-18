using System.Collections.Concurrent;
using System.ComponentModel;

namespace QueryKit.Core;

/// <summary>
/// Central coordinator for all queries in the application.
/// </summary>
/// <remarks>
/// The QueryClient manages query creation, deduplication, and cache invalidation.
/// It should typically be registered as a singleton in your DI container.
/// Updated to match TanStack Query v5 API.
/// </remarks>
public class QueryClient : IQueryClient
{
    private readonly ConcurrentDictionary<QueryKey, object> _activeQueries = new();
    private readonly IQueryCache _cache;
    private readonly QueryClientOptions _options;

    /// <summary>
    /// Initializes a new instance of the <see cref="QueryClient"/> class with default options.
    /// </summary>
    public QueryClient()
        : this(new QueryClientOptions())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="QueryClient"/> class.
    /// </summary>
    /// <param name="options">Configuration options for the client</param>
    /// <param name="cache">Optional custom cache implementation. If not provided, uses default <see cref="QueryCache"/></param>
    public QueryClient(QueryClientOptions options, IQueryCache? cache = null)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _cache = cache ?? new QueryCache();
    }

    /// <inheritdoc />
    public IQuery<T> CreateQuery<T>(
        QueryKey key,
        Func<CancellationToken, Task<T>> fetcher,
        QueryOptions? options = null)
    {
        if (key == null) throw new ArgumentNullException(nameof(key));
        if (fetcher == null) throw new ArgumentNullException(nameof(fetcher));

        // Thread-safe query deduplication using GetOrAdd
        return (IQuery<T>)_activeQueries.GetOrAdd(key, k =>
        {
            // Merge provided options with defaults
            var mergedOptions = MergeOptions(options);

            // Create new query
            return new Query<T>(k, fetcher, mergedOptions, _cache);
        });
    }

    /// <inheritdoc />
    public async Task<T> FetchQueryAsync<T>(
        QueryKey key,
        Func<CancellationToken, Task<T>> fetcher,
        QueryOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        if (key == null) throw new ArgumentNullException(nameof(key));
        if (fetcher == null) throw new ArgumentNullException(nameof(fetcher));

        // Check cache first
        var cached = _cache.GetQuery<T>(key);
        var mergedOptions = MergeOptions(options);

        // Return cached if fresh
        if (cached != null && !IsStale(cached.UpdatedAt, mergedOptions.StaleTime))
        {
            return cached.Data;
        }

        // Fetch fresh data
        var data = await fetcher(cancellationToken);

        // Update cache
        _cache.SetQuery(key, new CachedQuery<T>(data, DateTime.UtcNow));

        return data;
    }

    /// <inheritdoc />
    public async Task PrefetchQueryAsync<T>(
        QueryKey key,
        Func<CancellationToken, Task<T>> fetcher,
        QueryOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await FetchQueryAsync(key, fetcher, options, cancellationToken);
        }
        catch
        {
            // Prefetch swallows errors
        }
    }

    /// <inheritdoc />
    public async Task InvalidateQueriesAsync(
        QueryFilters filters,
        InvalidateOptions? options = null)
    {
        if (filters == null) throw new ArgumentNullException(nameof(filters));

        options ??= new InvalidateOptions();

        // Find all queries matching filters
        var matchingQueries = GetMatchingQueries(filters);

        // Cancel ongoing fetches if requested
        if (options.CancelRefetch)
        {
            await CancelQueriesAsync(filters, new CancelOptions { Silent = true });
        }

        // Invalidate cache for each
        foreach (var kvp in matchingQueries)
        {
            var key = kvp.Key;
            var queryObj = kvp.Value;

            _cache.InvalidateQuery(key);

            // Determine if we should refetch this query
            bool shouldRefetch = options.RefetchType switch
            {
                RefetchType.Active => IsActiveQuery(queryObj),
                RefetchType.Inactive => !IsActiveQuery(queryObj),
                RefetchType.All => true,
                RefetchType.None => false,
                _ => false
            };

            if (shouldRefetch)
            {
                try
                {
                    // Use internal interface to avoid reflection
                    if (queryObj is IQueryInternal queryInternal)
                    {
                        await queryInternal.RefetchInternalAsync(CancellationToken.None);
                    }
                }
                catch
                {
                    if (options.ThrowOnError)
                    {
                        throw;
                    }
                    // Swallow error if not throwing
                }
            }
        }
    }

    /// <inheritdoc />
    public async Task RefetchQueriesAsync(
        QueryFilters filters,
        RefetchOptions? options = null)
    {
        if (filters == null) throw new ArgumentNullException(nameof(filters));

        options ??= new RefetchOptions();

        // Find all queries matching filters
        var matchingQueries = GetMatchingQueries(filters);

        // Cancel ongoing fetches if requested
        if (options.CancelRefetch)
        {
            await CancelQueriesAsync(filters, new CancelOptions { Silent = true });
        }

        // Refetch each query
        foreach (var kvp in matchingQueries)
        {
            var queryObj = kvp.Value;

            try
            {
                // Use internal interface to avoid reflection
                if (queryObj is IQueryInternal queryInternal)
                {
                    await queryInternal.RefetchInternalAsync(CancellationToken.None);
                }
            }
            catch
            {
                if (options.ThrowOnError)
                {
                    throw;
                }
                // Swallow error if not throwing
            }
        }
    }

    /// <inheritdoc />
    public async Task CancelQueriesAsync(
        QueryFilters filters,
        CancelOptions? options = null)
    {
        if (filters == null) throw new ArgumentNullException(nameof(filters));

        // Find all queries matching filters
        var matchingQueries = GetMatchingQueries(filters);

        // Cancel each query
        foreach (var kvp in matchingQueries)
        {
            // Queries cancel themselves when Invalidate is called
            // For now, we'll use reflection to access internal cancellation
            // In a real implementation, we'd expose a Cancel method on IQuery
        }

        await Task.CompletedTask;
    }

    /// <inheritdoc />
    public void RemoveQueries(QueryFilters filters)
    {
        if (filters == null) throw new ArgumentNullException(nameof(filters));

        // Find all queries matching filters
        var matchingQueries = GetMatchingQueries(filters);

        // Remove from both cache and active queries
        foreach (var kvp in matchingQueries)
        {
            var key = kvp.Key;
            _cache.InvalidateQuery(key);
            _activeQueries.TryRemove(key, out _);
        }
    }

    /// <inheritdoc />
    public T? GetQueryData<T>(QueryKey key)
    {
        if (key == null) throw new ArgumentNullException(nameof(key));

        var cached = _cache.GetQuery<T>(key);
        return cached != null ? cached.Data : default;
    }

    /// <inheritdoc />
    public QueryState<T>? GetQueryState<T>(QueryKey key)
    {
        if (key == null) throw new ArgumentNullException(nameof(key));

        // Try to get from active queries first
        if (_activeQueries.TryGetValue(key, out var queryObj) && queryObj is IQuery<T> query)
        {
            return new QueryState<T>
            {
                Data = query.Data,
                Error = query.Error,
                DataUpdatedAt = query.DataUpdatedAt,
                ErrorUpdatedAt = query.IsError ? DateTime.UtcNow : null,
                Status = query.IsSuccess ? QueryStatus.Success :
                         query.IsError ? QueryStatus.Error :
                         QueryStatus.Pending,
                FetchStatus = query.IsFetching ? FetchStatus.Fetching : FetchStatus.Idle
            };
        }

        // Fall back to cache
        var cached = _cache.GetQuery<T>(key);
        if (cached != null)
        {
            return new QueryState<T>
            {
                Data = cached.Data,
                DataUpdatedAt = cached.UpdatedAt,
                Status = QueryStatus.Success,
                FetchStatus = FetchStatus.Idle
            };
        }

        return null;
    }

    /// <inheritdoc />
    public void SetQueryData<T>(QueryKey key, T data)
    {
        if (key == null) throw new ArgumentNullException(nameof(key));

        var timestamp = DateTime.UtcNow;
        _cache.SetQuery(key, new CachedQuery<T>(data, timestamp));

        // If there's an active query, update its data directly WITHOUT invalidating
        // This prevents refetch from overwriting optimistic updates
        if (_activeQueries.TryGetValue(key, out var queryObj) && queryObj is Query<T> query)
        {
            query.UpdateData(data, timestamp);
        }
    }

    /// <inheritdoc />
    public void SetQueryData<T>(QueryKey key, Func<T?, T?> updater)
    {
        if (key == null) throw new ArgumentNullException(nameof(key));
        if (updater == null) throw new ArgumentNullException(nameof(updater));

        var currentData = GetQueryData<T>(key);
        var updatedData = updater(currentData);

        // React Query v5 behavior: returning null when current is null prevents cache creation
        if (updatedData == null && currentData == null)
        {
            return;
        }

        SetQueryData(key, updatedData!);
    }

    /// <inheritdoc />
    public void Clear()
    {
        _cache.Clear();
        _activeQueries.Clear();
    }

    // ============================================================
    // PRIVATE HELPERS
    // ============================================================

    private List<KeyValuePair<QueryKey, object>> GetMatchingQueries(QueryFilters filters)
    {
        var matches = new List<KeyValuePair<QueryKey, object>>();

        foreach (var kvp in _activeQueries)
        {
            if (MatchesFilter(kvp.Key, kvp.Value, filters))
            {
                matches.Add(kvp);
            }
        }

        return matches;
    }

    private bool MatchesFilter(QueryKey key, object queryObj, QueryFilters filters)
    {
        // Check query key match
        if (filters.QueryKey != null)
        {
            if (filters.Exact)
            {
                // Exact match
                if (!key.Equals(filters.QueryKey))
                {
                    return false;
                }
            }
            else
            {
                // Prefix match using ToKeyString
                var filterKeyStr = filters.QueryKey.ToKeyString();
                var keyStr = key.ToKeyString();
                if (!keyStr.StartsWith(filterKeyStr))
                {
                    return false;
                }
            }
        }

        // Check type filter
        if (filters.Type != QueryType.All)
        {
            var isActive = IsActiveQuery(queryObj);
            if (filters.Type == QueryType.Active && !isActive)
            {
                return false;
            }
            if (filters.Type == QueryType.Inactive && isActive)
            {
                return false;
            }
        }

        // Check stale filter
        if (filters.Stale.HasValue)
        {
            // For simplicity, we'll check if data is stale based on default stale time
            // In a full implementation, we'd track this per query
        }

        // Check custom predicate
        if (filters.Predicate != null && !filters.Predicate(key))
        {
            return false;
        }

        return true;
    }

    private bool IsActiveQuery(object queryObj)
    {
        // A query is "active" if it has PropertyChanged subscribers
        // For simplicity in this version, assume all queries in _activeQueries are active
        // In a future version, we could track subscriber count more precisely
        return true;
    }

    private bool IsStale(DateTime updatedAt, TimeSpan staleTime)
    {
        var age = DateTime.UtcNow - updatedAt;
        return age > staleTime;
    }

    private QueryOptions MergeOptions(QueryOptions? provided)
    {
        if (provided == null)
        {
            // Return a copy of defaults to avoid mutation
            return new QueryOptions
            {
                StaleTime = _options.DefaultQueryOptions.StaleTime,
                GcTime = _options.DefaultQueryOptions.GcTime,
                Enabled = _options.DefaultQueryOptions.Enabled,
                RetryCount = _options.DefaultQueryOptions.RetryCount,
                RetryDelay = _options.DefaultQueryOptions.RetryDelay,
                ShouldRetry = _options.DefaultQueryOptions.ShouldRetry,
                RefetchOnInvalidate = _options.DefaultQueryOptions.RefetchOnInvalidate,
                KeepPreviousData = _options.DefaultQueryOptions.KeepPreviousData,
                OnSuccess = _options.DefaultQueryOptions.OnSuccess,
                OnError = _options.DefaultQueryOptions.OnError,
                OnStateChange = _options.DefaultQueryOptions.OnStateChange
            };
        }

        // Merge provided options with defaults (provided takes precedence)
        return provided;
    }
}
