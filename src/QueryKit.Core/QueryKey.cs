namespace QueryKit.Core;

/// <summary>
/// Base class for query keys that uniquely identify cached data.
/// </summary>
/// <remarks>
/// Query keys are used to identify and manage cached queries. Implement this as a record
/// type to get structural equality for free. All parameters that affect the query result
/// should be included in the key.
/// </remarks>
/// <example>
/// <code>
/// public record TodosQueryKey(
///     string? Search = null,
///     TodoSortOption SortBy = TodoSortOption.CreatedDate,
///     bool Descending = true
/// ) : QueryKey
/// {
///     public override string ToKeyString() =>
///         $"todos:search={Search},sort={SortBy},desc={Descending}";
/// }
/// </code>
/// </example>
public abstract record QueryKey
{
    /// <summary>
    /// Converts the query key to a string representation for logging and debugging.
    /// </summary>
    /// <returns>A string representation of the query key</returns>
    public virtual string ToKeyString() => ToString() ?? string.Empty;
}
