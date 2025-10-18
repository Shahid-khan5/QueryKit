using System.ComponentModel;
using System.Runtime.CompilerServices;
using QueryKit.Core.Cache;

namespace QueryKit.Core.Mutations;

/// <summary>
/// Core implementation of IMutation that handles execution, optimistic updates, and rollback.
/// </summary>
public sealed class Mutation<TResult, TParams> : IMutation<TResult, TParams>
{
    private readonly Func<TParams, Task<TResult>> _mutationFn;
    private readonly Func<TParams, TResult>? _optimisticFn;
    private readonly Action<TResult, TParams>? _onSuccess;
    private readonly Action<Exception, TParams>? _onError;
    private readonly Action<TResult, TParams>? _onSettled;
    private readonly string[]? _invalidates;
    private readonly CacheManager _cache;

    private TResult? _data;
    private Exception? _error;
    private TParams? _variables;
    private bool _isIdle = true;
    private bool _isLoading;
    private bool _isSuccess;
    private bool _isError;

    private readonly SemaphoreSlim _executionLock = new(1, 1);
    private readonly List<Action> _rollbackActions = new();

    public event PropertyChangedEventHandler? PropertyChanged;

    public Mutation(
        Func<TParams, Task<TResult>> mutationFn,
        Func<TParams, TResult>? optimisticFn = null,
        Action<TResult, TParams>? onSuccess = null,
        Action<Exception, TParams>? onError = null,
        Action<TResult, TParams>? onSettled = null,
        string[]? invalidates = null)
    {
        _mutationFn = mutationFn ?? throw new ArgumentNullException(nameof(mutationFn));
        _optimisticFn = optimisticFn;
        _onSuccess = onSuccess;
        _onError = onError;
        _onSettled = onSettled;
        _invalidates = invalidates;
        _cache = CacheManager.Instance;
    }

    public TResult? Data
    {
        get => _data;
        private set => SetProperty(ref _data, value);
    }

    public Exception? Error
    {
        get => _error;
        private set => SetProperty(ref _error, value);
    }

    public TParams? Variables
    {
        get => _variables;
        private set => SetProperty(ref _variables, value);
    }

    public bool IsIdle
    {
        get => _isIdle;
        private set => SetProperty(ref _isIdle, value);
    }

    public bool IsLoading
    {
        get => _isLoading;
        private set => SetProperty(ref _isLoading, value);
    }

    public bool IsSuccess
    {
        get => _isSuccess;
        private set => SetProperty(ref _isSuccess, value);
    }

    public bool IsError
    {
        get => _isError;
        private set => SetProperty(ref _isError, value);
    }

    public bool CanExecute => !IsLoading;

    public async Task<MutationResult<TResult>> ExecuteAsync(TParams parameters)
    {
        await _executionLock.WaitAsync();
        try
        {
            return await ExecuteInternalAsync(parameters);
        }
        finally
        {
            _executionLock.Release();
        }
    }

    public void Reset()
    {
        IsIdle = true;
        IsLoading = false;
        IsSuccess = false;
        IsError = false;
        Data = default;
        Error = null;
        Variables = default;
        _rollbackActions.Clear();
    }

    private async Task<MutationResult<TResult>> ExecuteInternalAsync(TParams parameters)
    {
        // Update state
        IsIdle = false;
        IsLoading = true;
        IsSuccess = false;
        IsError = false;
        Error = null;
        Variables = parameters;
        _rollbackActions.Clear();

        // Apply optimistic update
        if (_optimisticFn != null)
        {
            try
            {
                var optimisticResult = _optimisticFn(parameters);
                Data = optimisticResult;
            }
            catch
            {
                // Ignore optimistic update errors
            }
        }

        try
        {
            // Execute mutation
            var result = await _mutationFn(parameters);

            // Update state
            Data = result;
            IsSuccess = true;
            IsError = false;
            IsLoading = false;

            // Trigger success callback
            _onSuccess?.Invoke(result, parameters);

            // Invalidate related queries
            if (_invalidates != null)
            {
                foreach (var key in _invalidates)
                {
                    if (key.EndsWith("*"))
                    {
                        _cache.InvalidatePrefix(key.TrimEnd('*'));
                    }
                    else
                    {
                        _cache.Invalidate(key);
                    }
                }
            }

            // Trigger settled callback
            _onSettled?.Invoke(result, parameters);

            return MutationResult<TResult>.Success(result);
        }
        catch (Exception ex)
        {
            // Rollback optimistic updates
            foreach (var rollback in _rollbackActions)
            {
                try
                {
                    rollback();
                }
                catch
                {
                    // Ignore rollback errors
                }
            }

            // Update state
            Error = ex;
            IsError = true;
            IsSuccess = false;
            IsLoading = false;
            Data = default;

            // Trigger error callback
            _onError?.Invoke(ex, parameters);

            return MutationResult<TResult>.Failure(ex);
        }
    }

    /// <summary>
    /// Registers a rollback action to be executed if the mutation fails.
    /// </summary>
    internal void AddRollback(Action rollback)
    {
        _rollbackActions.Add(rollback);
    }

    private bool SetProperty<TValue>(ref TValue field, TValue value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<TValue>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
