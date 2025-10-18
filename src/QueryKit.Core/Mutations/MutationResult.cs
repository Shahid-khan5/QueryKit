namespace QueryKit.Core.Mutations;

/// <summary>
/// Result wrapper for mutation executions.
/// </summary>
public sealed class MutationResult<T>
{
    /// <summary>
    /// The mutation result data.
    /// </summary>
    public T? Data { get; init; }

    /// <summary>
    /// Error that occurred during mutation execution, if any.
    /// </summary>
    public Exception? Error { get; init; }

    /// <summary>
    /// Whether the mutation was successful.
    /// </summary>
    public bool IsSuccess { get; init; }

    /// <summary>
    /// Whether the mutation failed with an error.
    /// </summary>
    public bool IsError { get; init; }

    /// <summary>
    /// Creates a success result.
    /// </summary>
    public static MutationResult<T> Success(T data)
    {
        return new MutationResult<T>
        {
            Data = data,
            IsSuccess = true
        };
    }

    /// <summary>
    /// Creates an error result.
    /// </summary>
    public static MutationResult<T> Failure(Exception error)
    {
        return new MutationResult<T>
        {
            Error = error,
            IsError = true
        };
    }
}
