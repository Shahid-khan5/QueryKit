using System.ComponentModel;

namespace QueryKit.Core;

/// <summary>
/// Represents a query for async data fetching with automatic caching,
/// loading states, and error handling.
/// </summary>
/// <typeparam name="T">The type of data returned by the query</typeparam>
public interface IQuery<T> : INotifyPropertyChanged
{
    /// <summary>
    /// The cached data returned by the query.
    /// </summary>
    /// <remarks>
    /// This will be null if the query has not yet successfully fetched data,
    /// or if the data type is nullable.
    /// </remarks>
    T? Data { get; }

    /// <summary>
    /// Indicates whether the query is performing its initial load.
    /// </summary>
    /// <remarks>
    /// This is true only when the query is fetching for the first time and has no cached data.
    /// For background refetches with existing data, use <see cref="IsFetching"/> instead.
    /// </remarks>
    bool IsLoading { get; }

    /// <summary>
    /// Indicates whether the query is currently fetching data.
    /// </summary>
    /// <remarks>
    /// This is true for any fetch operation, including initial loads and background refetches.
    /// To determine if this is an initial load, use <see cref="IsLoading"/>.
    /// </remarks>
    bool IsFetching { get; }

    /// <summary>
    /// Indicates whether the query has successfully fetched data.
    /// </summary>
    bool IsSuccess { get; }

    /// <summary>
    /// Indicates whether the query has encountered an error.
    /// </summary>
    bool IsError { get; }

    /// <summary>
    /// The error that occurred during fetching, if any.
    /// </summary>
    /// <remarks>
    /// This is only set when <see cref="IsError"/> is true.
    /// </remarks>
    Exception? Error { get; }

    /// <summary>
    /// The timestamp when the data was last successfully updated.
    /// </summary>
    DateTime? DataUpdatedAt { get; }

    /// <summary>
    /// The overall status of the query.
    /// </summary>
    /// <remarks>
    /// Provides a simpler way to check query state than using multiple boolean flags.
    /// </remarks>
    QueryStatus Status { get; }

    /// <summary>
    /// The current fetch activity status of the query.
    /// </summary>
    FetchStatus FetchStatus { get; }

    /// <summary>
    /// Manually triggers a refetch of the query data.
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>A task representing the refetch operation</returns>
    Task RefetchAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Cancels any ongoing fetch operation.
    /// </summary>
    /// <remarks>
    /// This immediately stops the fetch and updates IsFetching/IsLoading to false.
    /// Does not change error state or cached data.
    /// Useful when navigating away from a page or when user cancels an operation.
    /// </remarks>
    void Cancel();

    /// <summary>
    /// Invalidates the cached data for this query.
    /// </summary>
    /// <remarks>
    /// If <see cref="QueryOptions.RefetchOnInvalidate"/> is true, this will also trigger a refetch.
    /// </remarks>
    void Invalidate();
}
