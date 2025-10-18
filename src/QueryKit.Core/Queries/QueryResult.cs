namespace QueryKit.Core.Queries;

/// <summary>
/// Result wrapper for query executions containing data, status, and metadata.
/// </summary>
public sealed class QueryResult<T>
{
    /// <summary>
    /// The query data. Null if query hasn't succeeded yet.
    /// </summary>
    public T? Data { get; init; }

    /// <summary>
    /// Error that occurred during query execution, if any.
    /// </summary>
    public Exception? Error { get; init; }

    /// <summary>
    /// Whether the query is currently fetching data.
    /// </summary>
    public bool IsFetching { get; init; }

    /// <summary>
    /// Whether this is the initial load (no cached data exists).
    /// </summary>
    public bool IsLoading { get; init; }

    /// <summary>
    /// Whether the query completed successfully.
    /// </summary>
    public bool IsSuccess { get; init; }

    /// <summary>
    /// Whether the query failed with an error.
    /// </summary>
    public bool IsError { get; init; }

    /// <summary>
    /// Whether the cached data is stale and eligible for background refresh.
    /// </summary>
    public bool IsStale { get; init; }

    /// <summary>
    /// Whether the data came from cache.
    /// </summary>
    public bool FromCache { get; init; }

    /// <summary>
    /// Creates a loading result.
    /// </summary>
    public static QueryResult<T> Loading(T? existingData = default, bool isInitialLoad = true)
    {
        return new QueryResult<T>
        {
            Data = existingData,
            IsFetching = true,
            IsLoading = isInitialLoad,
            IsSuccess = existingData != null,
            FromCache = existingData != null
        };
    }

    /// <summary>
    /// Creates a success result.
    /// </summary>
    public static QueryResult<T> Success(T data, bool isStale = false, bool fromCache = false)
    {
        return new QueryResult<T>
        {
            Data = data,
            IsSuccess = true,
            IsStale = isStale,
            FromCache = fromCache
        };
    }

    /// <summary>
    /// Creates an error result.
    /// </summary>
    public static QueryResult<T> Failure(Exception error, T? existingData = default)
    {
        return new QueryResult<T>
        {
            Data = existingData,
            Error = error,
            IsError = true,
            IsSuccess = existingData != null
        };
    }
}
