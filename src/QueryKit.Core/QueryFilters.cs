namespace QueryKit.Core;

/// <summary>
/// Filters for selecting queries based on various criteria.
/// </summary>
/// <remarks>
/// Mirrors TanStack Query v5's QueryFilters for flexible query selection.
/// Filters are combined with AND logic.
/// </remarks>
/// <example>
/// <code>
/// // Match exact query key
/// var filters = new QueryFilters 
/// { 
///     QueryKey = new TodosQueryKey(), 
///     Exact = true 
/// };
/// 
/// // Match by prefix and type
/// var filters = new QueryFilters 
/// { 
///     QueryKey = new TodosQueryKey(), 
///     Type = QueryType.Active 
/// };
/// 
/// // Custom predicate
/// var filters = new QueryFilters 
/// { 
///     Predicate = key => key is TodosQueryKey { Search: "urgent" } 
/// };
/// </code>
/// </example>
public class QueryFilters
{
    /// <summary>
    /// Query key to match against.
    /// </summary>
    /// <remarks>
    /// By default, matches queries whose keys start with this key (prefix matching).
    /// Set <see cref="Exact"/> = true for exact matching only.
    /// </remarks>
    public QueryKey? QueryKey { get; set; }

    /// <summary>
    /// Whether to match the query key exactly (true) or by prefix (false).
    /// </summary>
    /// <remarks>
    /// Default is false (prefix matching).
    /// When true, only queries with the exact same key will match.
    /// </remarks>
    public bool Exact { get; set; } = false;

    /// <summary>
    /// Type of queries to include in the filter.
    /// </summary>
    /// <remarks>
    /// Default is <see cref="QueryType.All"/>.
    /// Active queries are those currently being observed (have subscribers).
    /// </remarks>
    public QueryType Type { get; set; } = QueryType.All;

    /// <summary>
    /// Whether to match only stale queries.
    /// </summary>
    /// <remarks>
    /// When true, only includes queries where the cached data is stale.
    /// When false or null, includes queries regardless of staleness.
    /// </remarks>
    public bool? Stale { get; set; }

    /// <summary>
    /// Custom predicate function for advanced filtering.
    /// </summary>
    /// <remarks>
    /// If provided, this predicate is applied in addition to other filters.
    /// Use this for complex filtering logic that can't be expressed with other properties.
    /// </remarks>
    public Func<QueryKey, bool>? Predicate { get; set; }

    /// <summary>
    /// Creates a filter that matches all queries.
    /// </summary>
    public static QueryFilters All() => new QueryFilters();

    /// <summary>
    /// Creates a filter for a specific query key with optional exact matching.
    /// </summary>
    public static QueryFilters ForKey(QueryKey key, bool exact = false) =>
        new QueryFilters { QueryKey = key, Exact = exact };
}

/// <summary>
/// Specifies which type of queries to filter.
/// </summary>
public enum QueryType
{
    /// <summary>
    /// Include all queries regardless of activity status.
    /// </summary>
    All,

    /// <summary>
    /// Include only active queries (those currently being observed).
    /// </summary>
    Active,

    /// <summary>
    /// Include only inactive queries (those not currently being observed).
    /// </summary>
    Inactive
}

/// <summary>
/// Specifies which queries should be refetched during invalidation.
/// </summary>
public enum RefetchType
{
    /// <summary>
    /// Refetch only active queries (default behavior).
    /// </summary>
    Active,

    /// <summary>
    /// Refetch only inactive queries.
    /// </summary>
    Inactive,

    /// <summary>
    /// Refetch all matching queries.
    /// </summary>
    All,

    /// <summary>
    /// Don't refetch any queries, only mark them as stale.
    /// </summary>
    None
}
