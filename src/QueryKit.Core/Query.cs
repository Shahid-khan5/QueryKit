using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace QueryKit.Core;

/// <summary>
/// Represents a cached query for async data fetching with automatic caching,
/// loading states, and error handling.
/// </summary>
/// <typeparam name="T">The type of data returned by the query</typeparam>
public class Query<T> : IQuery<T>, IQueryInternal, IDisposable
{
    private readonly QueryKey _key;
    private readonly Func<CancellationToken, Task<T>> _fetcher;
    private readonly QueryOptions _options;
    private readonly IQueryCache _cache;
    private readonly SynchronizationContext? _syncContext;
    private CancellationTokenSource? _fetchCts;
    private int _retryCount;
    private bool _disposed;

    // Backing fields
    private T? _data;
    private bool _isLoading;
    private bool _isFetching;
    private bool _isSuccess;
    private bool _isError;
    private Exception? _error;
    private DateTime? _dataUpdatedAt;

    /// <summary>
    /// Event raised when a property value changes.
    /// </summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// Creates a new query instance.
    /// </summary>
    /// <param name="key">Unique identifier for this query</param>
    /// <param name="fetcher">Function to fetch the data</param>
    /// <param name="options">Configuration options</param>
    /// <param name="cache">Cache storage</param>
    /// <exception cref="ArgumentNullException">Thrown when any required parameter is null</exception>
    public Query(
        QueryKey key,
        Func<CancellationToken, Task<T>> fetcher,
        QueryOptions options,
        IQueryCache cache)
    {
        _key = key ?? throw new ArgumentNullException(nameof(key));
        _fetcher = fetcher ?? throw new ArgumentNullException(nameof(fetcher));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));

        // Capture synchronization context for UI thread marshalling
        _syncContext = SynchronizationContext.Current;

        // Try to load from cache
        LoadFromCache();

        // Start initial fetch if needed (only if enabled)
        if (_options.Enabled && ShouldFetch())
        {
            _ = FetchAsync();
        }
    }

    /// <inheritdoc />
    public T? Data
    {
        get => _data;
        private set => SetProperty(ref _data, value);
    }

    /// <inheritdoc />
    public bool IsLoading
    {
        get => _isLoading;
        private set => SetProperty(ref _isLoading, value);
    }

    /// <inheritdoc />
    public bool IsFetching
    {
        get => _isFetching;
        private set => SetProperty(ref _isFetching, value);
    }

    /// <inheritdoc />
    public bool IsSuccess
    {
        get => _isSuccess;
        private set => SetProperty(ref _isSuccess, value);
    }

    /// <inheritdoc />
    public bool IsError
    {
        get => _isError;
        private set => SetProperty(ref _isError, value);
    }

    /// <inheritdoc />
    public Exception? Error
    {
        get => _error;
        private set => SetProperty(ref _error, value);
    }

    /// <inheritdoc />
    public DateTime? DataUpdatedAt
    {
        get => _dataUpdatedAt;
        private set => SetProperty(ref _dataUpdatedAt, value);
    }

    /// <inheritdoc />
    public QueryStatus Status =>
        IsSuccess ? QueryStatus.Success :
        IsError ? QueryStatus.Error :
        QueryStatus.Pending;

    /// <inheritdoc />
    public FetchStatus FetchStatus =>
        IsFetching ? FetchStatus.Fetching : FetchStatus.Idle;

    /// <inheritdoc />
    public async Task RefetchAsync(CancellationToken cancellationToken = default)
    {
        await FetchAsync(cancellationToken);
    }

    /// <inheritdoc />
    public void Invalidate()
    {
        _cache.InvalidateQuery(_key);
        if (_options.RefetchOnInvalidate && _options.Enabled)
        {
            _ = FetchAsync();
        }
    }

    /// <inheritdoc />
    public void Cancel()
    {
        if (_disposed) return;

        _fetchCts?.Cancel();

        // Don't change error state, just stop fetching
        SetProperty(ref _isFetching, false, nameof(IsFetching));
        SetProperty(ref _isLoading, false, nameof(IsLoading));
    }

    /// <summary>
    /// Updates the query data directly without triggering a refetch.
    /// Internal method used by QueryClient for optimistic updates.
    /// </summary>
    internal void UpdateData(T data, DateTime updatedAt)
    {
        Data = data;
        DataUpdatedAt = updatedAt;
        IsSuccess = true;
        IsError = false;
        Error = null;
    }

    /// <inheritdoc />
    Task IQueryInternal.RefetchInternalAsync(CancellationToken cancellationToken)
    {
        return RefetchAsync(cancellationToken);
    }

    private void LoadFromCache()
    {
        var cached = _cache.GetQuery<T>(_key);
        if (cached != null)
        {
            Data = cached.Data;
            DataUpdatedAt = cached.UpdatedAt;
            IsSuccess = true;
        }
    }

    private bool ShouldFetch()
    {
        if (!_options.Enabled)
            return false;

        if (Data == null)
            return true;

        if (_dataUpdatedAt == null)
            return true;

        var age = DateTime.UtcNow - _dataUpdatedAt.Value;
        return age > _options.StaleTime;
    }

    private async Task FetchAsync(CancellationToken externalCt = default)
    {
        if (_disposed) return;

        // Cancel and dispose any existing fetch
        if (_fetchCts != null)
        {
            _fetchCts.Cancel();
            _fetchCts.Dispose();
        }
        _fetchCts = new CancellationTokenSource();

        // Combine cancellation tokens
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(
            externalCt, _fetchCts.Token);

        // Store previous data for KeepPreviousData
        var previousData = Data;

        IsFetching = true;
        IsLoading = Data == null;

        // Only clear data if NOT keeping previous data
        if (!_options.KeepPreviousData)
        {
            IsError = false;
            Error = null;
        }

        try
        {
            var result = await _fetcher(linkedCts.Token).ConfigureAwait(false);

            Data = result;
            DataUpdatedAt = DateTime.UtcNow;
            IsSuccess = true;
            IsError = false;
            Error = null;
            _retryCount = 0;

            // Update cache
            _cache.SetQuery(_key, new CachedQuery<T>(result, DateTime.UtcNow));

            // Success callback (invoke on captured context to avoid crashes)
            InvokeCallback(() => _options.OnSuccess?.Invoke(result!));
            InvokeCallback(() => _options.OnStateChange?.Invoke());
        }
        catch (OperationCanceledException)
        {
            // Intentional cancellation - don't update error state
            throw;
        }
        catch (Exception ex)
        {
            IsError = true;
            Error = ex;

            // Error callback (invoke on captured context)
            InvokeCallback(() => _options.OnError?.Invoke(ex));
            InvokeCallback(() => _options.OnStateChange?.Invoke());

            // Retry logic
            if (ShouldRetry(ex))
            {
                try
                {
                    var delay = _options.RetryDelay?.Invoke(_retryCount)
                        ?? TimeSpan.FromSeconds(Math.Pow(2, _retryCount));

                    await Task.Delay(delay, linkedCts.Token).ConfigureAwait(false);
                    _retryCount++;
                    await FetchAsync(externalCt).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    // Cancellation during retry delay - don't throw, just exit
                }
            }
        }
        finally
        {
            IsFetching = false;
            IsLoading = false;
        }
    }

    private bool ShouldRetry(Exception ex)
    {
        if (_retryCount >= _options.RetryCount)
            return false;

        if (_options.ShouldRetry != null)
            return _options.ShouldRetry(_retryCount, ex);

        // Default: retry on network errors
        return ex is HttpRequestException or TimeoutException;
    }

    /// <summary>
    /// Sets a property value and raises PropertyChanged on the UI thread.
    /// </summary>
    private void SetProperty<TValue>(ref TValue field, TValue value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<TValue>.Default.Equals(field, value))
            return;

        field = value;

        // Marshal PropertyChanged to UI thread if needed
        if (_syncContext != null && SynchronizationContext.Current != _syncContext)
        {
            _syncContext.Post(_ => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName)), null);
        }
        else
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    /// <summary>
    /// Invokes a callback on the captured synchronization context.
    /// </summary>
    private void InvokeCallback(Action callback)
    {
        if (_syncContext != null && SynchronizationContext.Current != _syncContext)
        {
            _syncContext.Post(_ => callback(), null);
        }
        else
        {
            callback();
        }
    }

    /// <summary>
    /// Disposes the query and cancels any ongoing operations.
    /// </summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _fetchCts?.Cancel();
        _fetchCts?.Dispose();
        _fetchCts = null;
    }
}
