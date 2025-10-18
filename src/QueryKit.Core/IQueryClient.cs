namespace QueryKit.Core;

/// <summary>
/// Central coordinator for all queries in the application.
/// </summary>
/// <remarks>
/// The QueryClient is responsible for creating queries, managing cache,
/// and coordinating invalidation. Typically registered as a singleton in your DI container.
/// Updated to match TanStack Query v5 API surface.
/// </remarks>
/// <example>
/// <code>
/// // Register in DI
/// services.AddSingleton&lt;IQueryClient&gt;(sp => new QueryClient());
/// 
/// // Use in ViewModel
/// public class MyViewModel
/// {
///     private readonly IQueryClient _queryClient;
///     
///     public MyViewModel(IQueryClient queryClient)
///     {
///         _queryClient = queryClient;
///         
///         DataQuery = _queryClient.CreateQuery(
///             key: new MyQueryKey(),
///             fetcher: async ct => await FetchDataAsync(ct)
///         );
///     }
///     
///     public IQuery&lt;MyData&gt; DataQuery { get; }
/// }
/// </code>
/// </example>
public interface IQueryClient
{
    /// <summary>
    /// Creates a new query with the specified key and fetcher function.
    /// </summary>
    /// <typeparam name="T">The type of data returned by the query</typeparam>
    /// <param name="key">Unique identifier for this query</param>
    /// <param name="fetcher">Async function that fetches the data</param>
    /// <param name="options">Optional configuration for query behavior</param>
    /// <returns>An observable query that manages the data fetching lifecycle</returns>
    /// <remarks>
    /// If a query with the same key already exists, the existing query will be returned
    /// (query deduplication). This ensures that multiple components requesting the same
    /// data share a single query instance and cache entry.
    /// </remarks>
    /// <example>
    /// <code>
    /// var query = client.CreateQuery(
    ///     key: new TodosQueryKey(search: "urgent"),
    ///     fetcher: async ct => await api.GetTodosAsync("urgent", ct),
    ///     options: new QueryOptions 
    ///     { 
    ///         StaleTime = TimeSpan.FromMinutes(5),
    ///         RetryCount = 3
    ///     }
    /// );
    /// </code>
    /// </example>
    IQuery<T> CreateQuery<T>(
        QueryKey key,
        Func<CancellationToken, Task<T>> fetcher,
        QueryOptions? options = null);

    // ============================================================
    // FETCH OPERATIONS
    // ============================================================

    /// <summary>
    /// Fetches query data and returns it, throwing on error.
    /// </summary>
    /// <typeparam name="T">The type of data to fetch</typeparam>
    /// <param name="key">Unique identifier for this query</param>
    /// <param name="fetcher">Async function that fetches the data</param>
    /// <param name="options">Optional configuration for query behavior</param>
    /// <param name="cancellationToken">Token to cancel the fetch operation</param>
    /// <returns>The fetched data</returns>
    /// <remarks>
    /// Unlike CreateQuery, this method returns the data directly and throws on error.
    /// The data is still cached for future use.
    /// </remarks>
    /// <example>
    /// <code>
    /// try 
    /// {
    ///     var data = await client.FetchQueryAsync(
    ///         key: new TodosQueryKey(),
    ///         fetcher: async ct => await api.GetTodosAsync(ct)
    ///     );
    /// }
    /// catch (Exception ex)
    /// {
    ///     // Handle error
    /// }
    /// </code>
    /// </example>
    Task<T> FetchQueryAsync<T>(
        QueryKey key,
        Func<CancellationToken, Task<T>> fetcher,
        QueryOptions? options = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Prefetches query data and caches it without returning the data or throwing errors.
    /// </summary>
    /// <typeparam name="T">The type of data to prefetch</typeparam>
    /// <param name="key">Unique identifier for this query</param>
    /// <param name="fetcher">Async function that fetches the data</param>
    /// <param name="options">Optional configuration for query behavior</param>
    /// <param name="cancellationToken">Token to cancel the prefetch operation</param>
    /// <returns>A task representing the prefetch operation</returns>
    /// <remarks>
    /// Useful for preloading data before navigation or user interaction.
    /// Errors during prefetch are swallowed and not thrown.
    /// </remarks>
    /// <example>
    /// <code>
    /// // Prefetch before navigation
    /// await client.PrefetchQueryAsync(
    ///     key: new TodoDetailQueryKey(id: 42),
    ///     fetcher: async ct => await api.GetTodoAsync(42, ct)
    /// );
    /// </code>
    /// </example>
    Task PrefetchQueryAsync<T>(
        QueryKey key,
        Func<CancellationToken, Task<T>> fetcher,
        QueryOptions? options = null,
        CancellationToken cancellationToken = default);

    // ============================================================
    // INVALIDATION & REFETCHING
    // ============================================================

    /// <summary>
    /// Invalidates queries matching the filters and optionally refetches them.
    /// </summary>
    /// <param name="filters">Filters to select which queries to invalidate</param>
    /// <param name="options">Options controlling invalidation behavior</param>
    /// <returns>A task representing the invalidation operation</returns>
    /// <remarks>
    /// Queries matching the filters will be marked as stale.
    /// If RefetchType is not None, matching queries will be refetched based on their activity status.
    /// </remarks>
    /// <example>
    /// <code>
    /// // Invalidate all todo queries
    /// await client.InvalidateQueriesAsync(
    ///     new QueryFilters { Predicate = key => key is TodosQueryKey }
    /// );
    /// 
    /// // Invalidate exact query
    /// await client.InvalidateQueriesAsync(
    ///     QueryFilters.ForKey(new TodosQueryKey(search: "urgent"), exact: true)
    /// );
    /// 
    /// // Invalidate without refetching
    /// await client.InvalidateQueriesAsync(
    ///     QueryFilters.All(),
    ///     new InvalidateOptions { RefetchType = RefetchType.None }
    /// );
    /// </code>
    /// </example>
    Task InvalidateQueriesAsync(
        QueryFilters filters,
        InvalidateOptions? options = null);

    /// <summary>
    /// Refetches queries matching the filters.
    /// </summary>
    /// <param name="filters">Filters to select which queries to refetch</param>
    /// <param name="options">Options controlling refetch behavior</param>
    /// <returns>A task representing the refetch operation</returns>
    /// <remarks>
    /// Unlike InvalidateQueries, this explicitly refetches without marking as stale first.
    /// </remarks>
    /// <example>
    /// <code>
    /// // Refetch all active queries
    /// await client.RefetchQueriesAsync(
    ///     new QueryFilters { Type = QueryType.Active }
    /// );
    /// </code>
    /// </example>
    Task RefetchQueriesAsync(
        QueryFilters filters,
        RefetchOptions? options = null);

    /// <summary>
    /// Cancels ongoing fetches for queries matching the filters.
    /// </summary>
    /// <param name="filters">Filters to select which queries to cancel</param>
    /// <param name="options">Options controlling cancellation behavior</param>
    /// <returns>A task representing the cancellation operation</returns>
    /// <remarks>
    /// Useful for preventing race conditions during optimistic updates.
    /// </remarks>
    /// <example>
    /// <code>
    /// // Cancel all todo queries before optimistic update
    /// await client.CancelQueriesAsync(
    ///     new QueryFilters { Predicate = key => key is TodosQueryKey }
    /// );
    /// </code>
    /// </example>
    Task CancelQueriesAsync(
        QueryFilters filters,
        CancelOptions? options = null);

    // ============================================================
    // CACHE MANAGEMENT
    // ============================================================

    /// <summary>
    /// Removes queries matching the filters from the cache.
    /// </summary>
    /// <param name="filters">Filters to select which queries to remove</param>
    /// <remarks>
    /// This completely removes the queries from memory.
    /// Unlike invalidation, removed queries will not refetch automatically.
    /// </remarks>
    /// <example>
    /// <code>
    /// // Remove inactive queries
    /// client.RemoveQueries(new QueryFilters { Type = QueryType.Inactive });
    /// </code>
    /// </example>
    void RemoveQueries(QueryFilters filters);

    /// <summary>
    /// Clears all cached queries and data.
    /// </summary>
    /// <remarks>
    /// This removes all queries from memory. Use with caution.
    /// </remarks>
    void Clear();

    // ============================================================
    // DATA ACCESS
    // ============================================================

    /// <summary>
    /// Gets the cached data for a specific query key without creating a query.
    /// </summary>
    /// <typeparam name="T">The type of cached data</typeparam>
    /// <param name="key">The query key</param>
    /// <returns>The cached data, or default if not found</returns>
    /// <example>
    /// <code>
    /// var todos = client.GetQueryData&lt;List&lt;Todo&gt;&gt;(new TodosQueryKey());
    /// </code>
    /// </example>
    T? GetQueryData<T>(QueryKey key);

    /// <summary>
    /// Gets the complete state of a specific query.
    /// </summary>
    /// <typeparam name="T">The type of data managed by the query</typeparam>
    /// <param name="key">The query key</param>
    /// <returns>The query state, or null if query doesn't exist</returns>
    /// <example>
    /// <code>
    /// var state = client.GetQueryState&lt;List&lt;Todo&gt;&gt;(new TodosQueryKey());
    /// if (state?.Status == QueryStatus.Success)
    /// {
    ///     Console.WriteLine($"Last updated: {state.DataUpdatedAt}");
    /// }
    /// </code>
    /// </example>
    QueryState<T>? GetQueryState<T>(QueryKey key);

    /// <summary>
    /// Manually sets cached data for a specific query key.
    /// </summary>
    /// <typeparam name="T">The type of data to cache</typeparam>
    /// <param name="key">The query key</param>
    /// <param name="data">The data to cache</param>
    /// <remarks>
    /// Useful for optimistic updates or manually populating the cache.
    /// </remarks>
    /// <example>
    /// <code>
    /// // Optimistic update
    /// client.SetQueryData(
    ///     new TodosQueryKey(),
    ///     todos => todos.Append(newTodo).ToList()
    /// );
    /// </code>
    /// </example>
    void SetQueryData<T>(QueryKey key, T data);

    /// <summary>
    /// Updates cached data for a specific query key using an updater function.
    /// </summary>
    /// <typeparam name="T">The type of data to update</typeparam>
    /// <param name="key">The query key</param>
    /// <param name="updater">Function that receives current data and returns updated data</param>
    /// <remarks>
    /// The updater receives the current cached data (or null if not present).
    /// Returning null from the updater will not create a cache entry if one doesn't exist.
    /// </remarks>
    /// <example>
    /// <code>
    /// client.SetQueryData(
    ///     new TodosQueryKey(),
    ///     oldTodos => oldTodos?.Where(t => !t.Done).ToList()
    /// );
    /// </code>
    /// </example>
    void SetQueryData<T>(QueryKey key, Func<T?, T?> updater);
}
