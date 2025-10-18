namespace QueryKit.Core;

/// <summary>
/// Represents cached query data with metadata.
/// </summary>
/// <typeparam name="T">The type of cached data</typeparam>
public class CachedQuery<T>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CachedQuery{T}"/> class.
    /// </summary>
    /// <param name="data">The cached data</param>
    /// <param name="updatedAt">The timestamp when the data was last updated</param>
    public CachedQuery(T data, DateTime updatedAt)
    {
        Data = data;
        UpdatedAt = updatedAt;
    }

    /// <summary>
    /// The cached data.
    /// </summary>
    public T Data { get; }

    /// <summary>
    /// The timestamp when the data was last updated.
    /// </summary>
    public DateTime UpdatedAt { get; }
}
