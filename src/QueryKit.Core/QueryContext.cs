using QueryKit.Core.Cache;
using QueryKit.Core.Mutations;
using QueryKit.Core.Queries;
using System.Linq.Expressions;

namespace QueryKit.Core;

/// <summary>
/// Base class for defining application-wide queries and mutations.
/// Similar to Entity Framework's DbContext.
/// </summary>
public abstract class QueryContext
{
    protected ICacheProvider Cache { get; }

    protected QueryContext()
    {
        Cache = QueryKitConfiguration.Instance.CacheProvider;
    }

    /// <summary>
    /// Defines a queryable data set with caching and reactivity support.
    /// </summary>
    protected ILiveSet<T, TParams> Set<T, TParams>(
        Func<TParams, string> key,
        Func<TParams, Task<T>> fetch,
        CacheOptions? cache = null,
        Func<T, TParams, T>? transform = null)
    {
        return new LiveSet<T, TParams>(key, fetch, cache, transform);
    }

    /// <summary>
    /// Defines a mutation operation.
    /// </summary>
    protected Mutation<TResult, TParams> Mutation<TResult, TParams>(
        Func<TParams, Task<TResult>> execute,
        Func<TParams, TResult>? optimistic = null,
        Action<TResult, TParams>? onSuccess = null,
        Action<Exception, TParams>? onError = null,
        Action<TResult, TParams>? onSettled = null,
        string[]? invalidates = null)
    {
        return new Mutation<TResult, TParams>(
            mutationFn: execute,
            optimisticFn: optimistic,
            onSuccess: onSuccess,
            onError: onError,
            onSettled: onSettled,
            invalidates: invalidates
        );
    }

    /// <summary>
    /// Invalidates all queries with keys matching the predicate.
    /// </summary>
    protected async Task InvalidateQueriesAsync(Func<string, bool> predicate, CancellationToken cancellationToken = default)
    {
        await Cache.RemoveWhereAsync(predicate, cancellationToken);
    }

    /// <summary>
    /// Invalidates all queries with keys starting with the specified prefix.
    /// </summary>
    protected async Task InvalidatePrefixAsync(string prefix, CancellationToken cancellationToken = default)
    {
        await Cache.RemoveWhereAsync(key => key.StartsWith(prefix, StringComparison.Ordinal), cancellationToken);
    }
    
    /// <summary>
    /// Synchronous version for backward compatibility. Prefer async version.
    /// </summary>
    protected void InvalidatePrefix(string prefix)
    {
        _ = Cache.RemoveWhereAsync(key => key.StartsWith(prefix, StringComparison.Ordinal), default);
    }
}

/// <summary>
/// Builder for configuring and creating query sets.
/// </summary>
public sealed class QuerySetBuilder<T>
{
    private readonly Func<Task<T>> _fetch;
    private readonly CacheOptions? _cacheOptions;
    private readonly RetryOptions? _retryOptions;
    private Func<object, string>? _keyBuilder;
    private Func<T, T>? _transform;

    internal QuerySetBuilder(
        Func<Task<T>> fetch,
        CacheOptions? cacheOptions,
        RetryOptions? retryOptions)
    {
        _fetch = fetch;
        _cacheOptions = cacheOptions;
        _retryOptions = retryOptions;
    }

    /// <summary>
    /// Specifies the cache key builder function.
    /// </summary>
    public QuerySetBuilder<T> WithKey(Func<object, string> keyBuilder)
    {
        _keyBuilder = keyBuilder;
        return this;
    }

    /// <summary>
    /// Specifies a transformation function to apply to fetched data.
    /// </summary>
    public QuerySetBuilder<T> WithTransform(Func<T, T> transform)
    {
        _transform = transform;
        return this;
    }

    /// <summary>
    /// Creates a parameterized query builder.
    /// </summary>
    public ParameterizedQueryBuilder<T, TParams> WithParams<TParams>(Func<TParams> paramsSelector)
    {
        return new ParameterizedQueryBuilder<T, TParams>(
            paramsSelector,
            _fetch,
            _keyBuilder,
            _transform,
            _cacheOptions,
            _retryOptions
        );
    }

    /// <summary>
    /// Creates a live query without parameters.
    /// </summary>
    public LiveQuery<T> AsLive(string cacheKey)
    {
        return new LiveQuery<T>(
            cacheKey: cacheKey,
            fetcher: _fetch,
            cacheOptions: _cacheOptions,
            retryOptions: _retryOptions,
            transform: _transform
        );
    }
}

/// <summary>
/// Builder for parameterized queries with automatic reactivity.
/// </summary>
public sealed class ParameterizedQueryBuilder<T, TParams>
{
    private readonly Func<TParams> _paramsSelector;
    private readonly Func<Task<T>> _fetch;
    private readonly Func<object, string>? _keyBuilder;
    private readonly Func<T, T>? _transform;
    private readonly CacheOptions? _cacheOptions;
    private readonly RetryOptions? _retryOptions;

    internal ParameterizedQueryBuilder(
        Func<TParams> paramsSelector,
        Func<Task<T>> fetch,
        Func<object, string>? keyBuilder,
        Func<T, T>? transform,
        CacheOptions? cacheOptions,
        RetryOptions? retryOptions)
    {
        _paramsSelector = paramsSelector;
        _fetch = fetch;
        _keyBuilder = keyBuilder;
        _transform = transform;
        _cacheOptions = cacheOptions;
        _retryOptions = retryOptions;
    }

    /// <summary>
    /// Creates a live query that automatically updates when tracked properties change.
    /// </summary>
    public LiveQuery<T> AsLive(System.ComponentModel.INotifyPropertyChanged viewModel)
    {
        // Generate cache key from parameters
        var parameters = _paramsSelector();
        var cacheKey = _keyBuilder?.Invoke(parameters!) ?? GenerateDefaultKey(parameters);

        var query = new LiveQuery<T>(
            cacheKey: cacheKey,
            fetcher: _fetch,
            cacheOptions: _cacheOptions,
            retryOptions: _retryOptions,
            transform: _transform
        );

        // Subscribe to property changes
        viewModel.PropertyChanged += async (s, e) =>
        {
            // Re-evaluate parameters
            var newParams = _paramsSelector();
            var newKey = _keyBuilder?.Invoke(newParams!) ?? GenerateDefaultKey(newParams);

            // If key changed, invalidate and refetch
            if (newKey != cacheKey)
            {
                await query.InvalidateAsync();
            }
        };

        // Initial fetch
        _ = query.FetchAsync();

        return query;
    }

    private static string GenerateDefaultKey(TParams? parameters)
    {
        if (parameters == null)
        {
            return "query";
        }

        var props = typeof(TParams).GetProperties();
        var keyParts = props.Select(p => $"{p.Name}={p.GetValue(parameters)}");
        return string.Join(":", keyParts);
    }
}
