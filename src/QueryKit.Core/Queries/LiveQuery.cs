using System.ComponentModel;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Polly;
using Polly.Retry;
using QueryKit.Core.Cache;

namespace QueryKit.Core.Queries;

/// <summary>
/// Core implementation of ILiveQuery that manages query execution, caching, and reactivity.
/// </summary>
public sealed class LiveQuery<T> : ILiveQuery<T>
{
    private readonly Func<Task<T>> _fetcher;
    private readonly Func<string>? _cacheKeySelector;
    private string _cacheKey;
    private readonly object _cacheKeyLock = new(); // Protect cache key changes
    private readonly ICacheProvider _cache;
    private readonly CacheOptions _cacheOptions;
    private readonly RetryOptions _retryOptions;
    private readonly Func<T, T>? _transform;
    private readonly ILogger _logger;
    private readonly ResiliencePipeline _retryPipeline;

    private T? _data;
    private Exception? _error;
    private bool _isLoading;
    private bool _isFetching;
    private bool _isSuccess;
    private bool _isError;
    private bool _isStale;

    private CancellationTokenSource? _fetchCts;
    private CancellationTokenSource? _lifecycleCts; // For cancelling all operations on dispose
    private Task? _currentFetch;
    private readonly SemaphoreSlim _fetchLock = new(1, 1);
    private IDisposable? _invalidationSubscription; // Rx.NET subscription
    private readonly SynchronizationContext? _syncContext; // Capture UI thread context
    private Action? _additionalDispose; // For unsubscribing from ViewModel

    public event PropertyChangedEventHandler? PropertyChanged;

    public LiveQuery(
        string cacheKey,
        Func<Task<T>> fetcher,
        CacheOptions? cacheOptions = null,
        RetryOptions? retryOptions = null,
        Func<T, T>? transform = null,
        Func<string>? cacheKeySelector = null)
    {
        _cacheKey = cacheKey ?? throw new ArgumentNullException(nameof(cacheKey));
        _fetcher = fetcher ?? throw new ArgumentNullException(nameof(fetcher));
        _cacheKeySelector = cacheKeySelector;
        _cache = QueryKitConfiguration.Instance.CacheProvider;
        _cacheOptions = cacheOptions ?? QueryKitConfiguration.Instance.DefaultCacheOptions;
        _retryOptions = retryOptions ?? QueryKitConfiguration.Instance.DefaultRetryOptions;
        _transform = transform;
        _syncContext = SynchronizationContext.Current; // Capture for UI thread marshalling
        _logger = QueryKitConfiguration.Instance.LoggerFactory.CreateLogger<LiveQuery<T>>();
        _lifecycleCts = new CancellationTokenSource();

        // Build retry pipeline using Polly
        _retryPipeline = BuildRetryPipeline();

        // Subscribe to cache invalidation events
        SubscribeToInvalidation();

        // Try to load from cache immediately (synchronous)
        _ = TryLoadFromCacheAsync();
    }

    private ResiliencePipeline BuildRetryPipeline()
    {
        return new ResiliencePipelineBuilder()
            .AddRetry(new RetryStrategyOptions
            {
                MaxRetryAttempts = _retryOptions.MaxAttempts,
                Delay = _retryOptions.InitialDelay,
                BackoffType = _retryOptions.ExponentialBackoff 
                    ? DelayBackoffType.Exponential 
                    : DelayBackoffType.Constant,
                MaxDelay = _retryOptions.MaxDelay,
                OnRetry = args =>
                {
                    _logger.LogWarning(args.Outcome.Exception,
                        "Retry attempt {Attempt} after {Delay}ms",
                        args.AttemptNumber, args.RetryDelay.TotalMilliseconds);
                    return new ValueTask();
                }
            })
            .Build();
    }

    private void SubscribeToInvalidation()
    {
        _invalidationSubscription?.Dispose();
        
        _logger.LogDebug("Subscribing to cache invalidation for key: {CacheKey}", _cacheKey);
        
        // Use ICacheProvider's subscription (now using Rx.NET internally)
        _invalidationSubscription = _cache.OnInvalidated(_cacheKey, () =>
        {
            _logger.LogDebug("Cache invalidated for key: {CacheKey}", _cacheKey);
            
            // Marshal to UI thread if needed, then fetch
            if (_syncContext != null)
            {
                _syncContext.Post(_ =>
                {
                    _ = InvalidateAndFetchAsync();
                }, null);
            }
            else
            {
                // No sync context, fetch on thread pool
                _ = Task.Run(async () =>
                {
                    try
                    {
                        await InvalidateAndFetchAsync();
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Invalidation fetch failed for key: {CacheKey}", _cacheKey);
                        Error = ex;
                        IsError = true;
                    }
                }, _lifecycleCts?.Token ?? default);
            }
        });
    }
    
    /// <summary>
    /// Helper method to invalidate and fetch in one operation.
    /// </summary>
    private async Task InvalidateAndFetchAsync()
    {
        IsStale = true;
        await FetchAsync(force: true);
    }

    public T? Data
    {
        get => _data;
        private set => SetProperty(ref _data, value);
    }

    public Exception? Error
    {
        get => _error;
        private set => SetProperty(ref _error, value);
    }

    public bool IsLoading
    {
        get => _isLoading;
        private set => SetProperty(ref _isLoading, value);
    }

    public bool IsFetching
    {
        get => _isFetching;
        private set => SetProperty(ref _isFetching, value);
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

    public bool IsStale
    {
        get => _isStale;
        private set => SetProperty(ref _isStale, value);
    }

    public async Task RefetchAsync()
    {
        await FetchAsync(force: true);
    }

    public async Task InvalidateAsync()
    {
        string currentKey;
        lock (_cacheKeyLock)
        {
            currentKey = _cacheKey;
        }
        
        _logger.LogDebug("InvalidateAsync called for key: {CacheKey}", currentKey);
        await _cache.RemoveAsync(currentKey, _lifecycleCts?.Token ?? default);
        IsStale = true;
        await FetchAsync(force: true);
    }

    /// <summary>
    /// Updates the cache key and refetches data.
    /// This is called when query parameters change.
    /// </summary>
    internal async Task UpdateCacheKeyAsync()
    {
        if (_cacheKeySelector == null)
            return;

        var newKey = _cacheKeySelector();
        bool keyChanged;
        
        lock (_cacheKeyLock)
        {
            _logger.LogDebug("UpdateCacheKey: old='{OldKey}', new='{NewKey}'", _cacheKey, newKey);
            keyChanged = newKey != _cacheKey;
            
            if (keyChanged)
            {
                _cacheKey = newKey;
                _logger.LogInformation("Cache key changed! Re-subscribing and fetching...");
            }
        }
        
        if (keyChanged)
        {
            // Re-subscribe to invalidation events with new key
            SubscribeToInvalidation();
            
            // Try to load from cache with new key
            await TryLoadFromCacheAsync();
            
            // If not in cache or stale, fetch
            if (!IsSuccess || IsStale)
            {
                _logger.LogDebug("Fetching with new key: {CacheKey}", newKey);
                await FetchAsync(force: false);
            }
        }
    }

    /// <summary>
    /// Internal fetch method that handles caching, retries, and state management.
    /// </summary>
    public async Task FetchAsync(bool force = false)
    {
        // Check if disposed
        if (_lifecycleCts?.IsCancellationRequested == true)
        {
            _logger.LogWarning("Fetch called on disposed query");
            return;
        }

        // Get current cache key safely
        string currentKey;
        lock (_cacheKeyLock)
        {
            currentKey = _cacheKey;
        }
        
        // Check cache first
        if (!force)
        {
            var cached = await _cache.GetAsync<T>(currentKey, _lifecycleCts?.Token ?? default);
            if (cached.HasValue)
            {
                var result = cached.Value;
                Data = _transform != null ? _transform(result.Data) : result.Data;
                IsStale = result.IsStale;
                IsSuccess = true;
                IsError = false;
                Error = null;

                // If data is fresh, we're done
                if (!result.IsStale)
                {
                    _logger.LogDebug("Cache hit (fresh) for key: {CacheKey}", currentKey);
                    return;
                }

                _logger.LogDebug("Cache hit (stale) for key: {CacheKey}, refetching", currentKey);
                // Data is stale, refetch in background
            }
        }

        // Prevent concurrent fetches - use proper lock pattern
        bool lockAcquired = false;
        try
        {
            lockAcquired = await _fetchLock.WaitAsync(0, _lifecycleCts?.Token ?? default);
            if (!lockAcquired)
            {
                // Another fetch is running, wait for it
                _logger.LogDebug("Concurrent fetch detected, waiting...");
                await _fetchLock.WaitAsync(_lifecycleCts?.Token ?? default);
                lockAcquired = true;
            }

            // Double-check pattern: verify no fetch is running
            if (_currentFetch != null && !_currentFetch.IsCompleted)
            {
                var existingFetch = _currentFetch;
                _logger.LogDebug("Joining existing fetch operation");
                await existingFetch;
                return;
            }
            
            _currentFetch = FetchWithRetryAsync();
            await _currentFetch;
        }
        finally
        {
            if (lockAcquired)
            {
                _fetchLock.Release();
            }
        }
    }

    private async Task FetchWithRetryAsync()
    {
        // Cancel any previous fetch
        _fetchCts?.Cancel();
        _fetchCts = CancellationTokenSource.CreateLinkedTokenSource(_lifecycleCts?.Token ?? default);

        // Get current cache key safely
        string currentKey;
        lock (_cacheKeyLock)
        {
            currentKey = _cacheKey;
        }

        var isInitialLoad = Data == null;
        IsLoading = isInitialLoad;
        IsFetching = true;
        Error = null;
        IsError = false;

        try
        {
            _logger.LogInformation("Fetching data for key: {CacheKey}", currentKey);

            // Use Polly for retry logic
            var result = await _retryPipeline.ExecuteAsync(
                async ct => await _fetcher(),
                _fetchCts.Token);

            var transformedResult = _transform != null ? _transform(result) : result;

            // Update cache
            await _cache.SetAsync(currentKey, result, _cacheOptions, _fetchCts.Token);

            // Update state
            Data = transformedResult;
            IsSuccess = true;
            IsError = false;
            IsStale = false;
            Error = null;

            _logger.LogInformation("Successfully fetched data for key: {CacheKey}", currentKey);
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("Fetch cancelled for key: {CacheKey}", currentKey);
            // Expected - request was cancelled
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Fetch failed after all retries for key: {CacheKey}", currentKey);
            
            // All retries exhausted
            Error = ex;
            IsError = true;
            IsSuccess = Data != null; // Success if we have cached data
        }
        finally
        {
            IsLoading = false;
            IsFetching = false;
        }
    }

    private async Task TryLoadFromCacheAsync()
    {
        string currentKey;
        lock (_cacheKeyLock)
        {
            currentKey = _cacheKey;
        }
        
        try
        {
            var cached = await _cache.GetAsync<T>(currentKey, _lifecycleCts?.Token ?? default);
            if (cached.HasValue)
            {
                var result = cached.Value;
                Data = _transform != null ? _transform(result.Data) : result.Data;
                IsStale = result.IsStale;
                IsSuccess = true;
                _logger.LogDebug("Loaded from cache: {CacheKey}, IsStale: {IsStale}", currentKey, result.IsStale);
            }
            else
            {
                // No cache hit - reset state
                IsSuccess = false;
                IsStale = false;
                _logger.LogDebug("Cache miss for key: {CacheKey}", currentKey);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading from cache for key: {CacheKey}", currentKey);
        }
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
        _logger.LogDebug("Disposing LiveQuery for key: {CacheKey}", _cacheKey);

        // Cancel all pending operations first
        _lifecycleCts?.Cancel();

        // Unsubscribe from ViewModel
        _additionalDispose?.Invoke();
        
        // Unsubscribe from cache invalidation
        _invalidationSubscription?.Dispose();
        
        // Cancel and dispose fetch operations
        _fetchCts?.Cancel();
        _fetchCts?.Dispose();
        
        // Dispose lifecycle cancellation
        _lifecycleCts?.Dispose();
        
        // Dispose locks
        _fetchLock?.Dispose();
        
        _logger.LogDebug("Disposed LiveQuery for key: {CacheKey}", _cacheKey);
    }

    /// <summary>
    /// Sets an additional dispose action (used for unsubscribing from ViewModel).
    /// </summary>
    internal void SetAdditionalDispose(Action disposeAction)
    {
        _additionalDispose = disposeAction;
    }
}
