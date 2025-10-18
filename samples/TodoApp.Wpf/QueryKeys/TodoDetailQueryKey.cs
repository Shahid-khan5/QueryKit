using QueryKit.Core;

namespace TodoApp.Wpf.QueryKeys;

/// <summary>
/// Query key for a single todo detail.
/// </summary>
public record TodoDetailQueryKey(int TodoId) : QueryKey
{
    public override string ToKeyString() => $"todo:{TodoId}";
}
