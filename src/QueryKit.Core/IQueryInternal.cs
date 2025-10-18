namespace QueryKit.Core;

/// <summary>
/// Internal interface for QueryClient to interact with queries without reflection.
/// </summary>
internal interface IQueryInternal
{
    /// <summary>
    /// Triggers a refetch of the query data.
    /// </summary>
    Task RefetchInternalAsync(CancellationToken cancellationToken = default);
}
