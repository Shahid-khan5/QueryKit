namespace QueryKit.Core;

/// <summary>
/// Represents the complete state of a query at a point in time.
/// </summary>
/// <typeparam name="T">The type of data managed by the query</typeparam>
/// <remarks>
/// Mirrors TanStack Query v5's query state structure for consistency.
/// </remarks>
public class QueryState<T>
{
    /// <summary>
    /// The cached data returned by the query.
    /// </summary>
    public T? Data { get; set; }

    /// <summary>
    /// The error that occurred during fetching, if any.
    /// </summary>
    public Exception? Error { get; set; }

    /// <summary>
    /// The timestamp when data was last successfully updated.
    /// </summary>
    public DateTime? DataUpdatedAt { get; set; }

    /// <summary>
    /// The timestamp when an error last occurred.
    /// </summary>
    public DateTime? ErrorUpdatedAt { get; set; }

    /// <summary>
    /// The overall status of the query.
    /// </summary>
    public QueryStatus Status { get; set; }

    /// <summary>
    /// The current fetch status of the query.
    /// </summary>
    public FetchStatus FetchStatus { get; set; }

    /// <summary>
    /// Creates a new query state instance.
    /// </summary>
    public QueryState()
    {
        Status = QueryStatus.Pending;
        FetchStatus = FetchStatus.Idle;
    }
}

/// <summary>
/// Represents the overall status of a query.
/// </summary>
public enum QueryStatus
{
    /// <summary>
    /// Query has no data yet and is not in an error state.
    /// </summary>
    Pending,

    /// <summary>
    /// Query has encountered an error.
    /// </summary>
    Error,

    /// <summary>
    /// Query has successfully fetched data.
    /// </summary>
    Success
}

/// <summary>
/// Represents the fetch activity status of a query.
/// </summary>
public enum FetchStatus
{
    /// <summary>
    /// Query is currently fetching data.
    /// </summary>
    Fetching,

    /// <summary>
    /// Query fetch is paused (e.g., due to no network connection).
    /// </summary>
    Paused,

    /// <summary>
    /// Query is not currently fetching.
    /// </summary>
    Idle
}
