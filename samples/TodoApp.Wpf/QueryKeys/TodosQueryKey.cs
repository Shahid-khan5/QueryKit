using QueryKit.Core;

namespace TodoApp.Wpf.QueryKeys;

/// <summary>
/// Query key for the todos list.
/// Includes search query as part of the key for proper caching.
/// </summary>
public record TodosQueryKey(string? SearchQuery = null) : QueryKey
{
    public override string ToKeyString() =>
        $"todos:search={SearchQuery ?? "all"}";
}
