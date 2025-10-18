using System.ComponentModel;

namespace QueryKit.Core.Queries;

/// <summary>
/// Represents a live query that automatically updates when dependencies change.
/// Implements INotifyPropertyChanged for MVVM data binding support.
/// </summary>
public interface ILiveQuery<T> : INotifyPropertyChanged, IDisposable
{
    /// <summary>
    /// The current query data. Null if query hasn't succeeded yet.
    /// </summary>
    T? Data { get; }

    /// <summary>
    /// Error that occurred during the last query execution, if any.
    /// </summary>
    Exception? Error { get; }

    /// <summary>
    /// Whether this is the initial load (no data exists yet).
    /// True only on first fetch when no cached data is available.
    /// </summary>
    bool IsLoading { get; }

    /// <summary>
    /// Whether the query is currently fetching data (including background refetches).
    /// </summary>
    bool IsFetching { get; }

    /// <summary>
    /// Whether the last query execution was successful.
    /// </summary>
    bool IsSuccess { get; }

    /// <summary>
    /// Whether the last query execution resulted in an error.
    /// </summary>
    bool IsError { get; }

    /// <summary>
    /// Whether the cached data is stale and eligible for background refresh.
    /// </summary>
    bool IsStale { get; }

    /// <summary>
    /// Manually triggers a refetch of the query data.
    /// </summary>
    Task RefetchAsync();

    /// <summary>
    /// Invalidates the cached data and triggers a refetch.
    /// </summary>
    Task InvalidateAsync();
}
