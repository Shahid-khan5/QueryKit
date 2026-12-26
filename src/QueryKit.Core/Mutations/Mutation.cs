using System.ComponentModel;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using QueryKit.Core.Cache;

namespace QueryKit.Core.Mutations;

/// <summary>
/// Core implementation of IMutation that handles execution, optimistic updates, and rollback.
/// </summary>
public sealed class Mutation<TResult, TParams> : IMutation<TResult, TParams>, IDisposable
{
    private readonly Func<TParams, Task<TResult>> _mutationFn;
    private readonly Func<TParams, TResult>? _optimisticFn;
    private readonly Action<TResult, TParams>? _onSuccess;
    private readonly Action<Exception, TParams>? _onError;
    private readonly Action<TResult, TParams>? _onSettled;
    private readonly string[]? _invalidates;
    private readonly ICacheProvider _cache;
    private readonly ILogger _logger;

    private TResult? _data;
    private Exception? _error;
    private TParams? _variables;
    private bool _isIdle = true;
    private bool _isLoading;
    private bool _isSuccess;
    private bool _isError;

    private readonly SemaphoreSlim _executionLock = new(1, 1);
    private readonly List<Action> _rollbackActions = new();
    private CancellationTokenSource? _lifecycleCts;
    private bool _disposed;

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
        _cache = QueryKitConfiguration.Instance.CacheProvider;
        _logger = QueryKitConfiguration.Instance.LoggerFactory.CreateLogger<Mutation<TResult, TParams>>();
        _lifecycleCts = new CancellationTokenSource();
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
        if (_disposed)
        {
            _logger.LogWarning("ExecuteAsync called on disposed mutation");
            throw new ObjectDisposedException(nameof(Mutation<TResult, TParams>));
        }

        await _executionLock.WaitAsync(_lifecycleCts?.Token ?? default);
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
            _logger.LogInformation("Executing mutation with parameters: {Parameters}", parameters);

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
                    if (key.EndsWith("*") || key.EndsWith(":"))
                    {
                        var prefix = key.TrimEnd('*', ':');
                        _logger.LogDebug("Invalidating cache with prefix: {Prefix}", prefix);
                        await _cache.RemoveWhereAsync(
                            k => k.StartsWith(prefix, StringComparison.Ordinal),
                            _lifecycleCts?.Token ?? default);
                    }
                    else
                    {
                        _logger.LogDebug("Invalidating cache key: {Key}", key);
                        await _cache.RemoveAsync(key, _lifecycleCts?.Token ?? default);
                    }
                }
            }

            // Trigger settled callback
            _onSettled?.Invoke(result, parameters);

            _logger.LogInformation("Mutation completed successfully");
            return MutationResult<TResult>.Success(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Mutation failed");

            // Rollback optimistic updates
            foreach (var rollback in _rollbackActions)
            {
                try
                {
                    rollback();
                }
                catch (Exception rollbackEx)
                {
                    _logger.LogWarning(rollbackEx, "Rollback action failed");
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

            // Trigger settled callback
            _onSettled?.Invoke(default!, parameters);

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

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _logger.LogDebug("Disposing mutation");

        // Cancel any pending operations
        _lifecycleCts?.Cancel();
        _lifecycleCts?.Dispose();

        // Dispose locks
        _executionLock?.Dispose();

        // Clear callbacks
        _rollbackActions.Clear();
    }
}
