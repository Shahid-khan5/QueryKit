using System.ComponentModel;

namespace QueryKit.Core.Mutations;

/// <summary>
/// Represents a mutation operation that can modify data and trigger side effects.
/// Implements INotifyPropertyChanged for MVVM data binding support.
/// </summary>
public interface IMutation<TResult, TParams> : INotifyPropertyChanged
{
    /// <summary>
    /// The result data from the last successful mutation.
    /// </summary>
    TResult? Data { get; }

    /// <summary>
    /// Error that occurred during the last mutation execution, if any.
    /// </summary>
    Exception? Error { get; }

    /// <summary>
    /// The parameters used in the last mutation execution.
    /// </summary>
    TParams? Variables { get; }

    /// <summary>
    /// Whether the mutation is idle (not executing).
    /// </summary>
    bool IsIdle { get; }

    /// <summary>
    /// Whether the mutation is currently executing.
    /// </summary>
    bool IsLoading { get; }

    /// <summary>
    /// Whether the last mutation execution was successful.
    /// </summary>
    bool IsSuccess { get; }

    /// <summary>
    /// Whether the last mutation execution resulted in an error.
    /// </summary>
    bool IsError { get; }

    /// <summary>
    /// Whether the mutation can currently be executed.
    /// </summary>
    bool CanExecute { get; }

    /// <summary>
    /// Executes the mutation with the specified parameters.
    /// </summary>
    Task<MutationResult<TResult>> ExecuteAsync(TParams parameters);

    /// <summary>
    /// Resets the mutation state to idle.
    /// </summary>
    void Reset();
}
