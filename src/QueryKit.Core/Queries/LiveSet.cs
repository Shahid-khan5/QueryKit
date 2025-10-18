using System.ComponentModel;
using System.Linq.Expressions;
using System.Reactive.Linq;
using Microsoft.Extensions.Logging;
using QueryKit.Core.Cache;

namespace QueryKit.Core.Queries;

/// <summary>
/// Represents a queryable set that can be parameterized and made reactive.
/// </summary>
public interface ILiveSet<T, TParams>
{
    /// <summary>
    /// Configures the query with parameters from a lambda expression.
    /// This MUST be an Expression so we can extract property dependencies at compile time.
    /// Example: .WithParams(() => new { search = SearchText, page = Page })
    /// </summary>
    IParameterizedQuery<T> WithParams(Expression<Func<TParams>> paramsSelector);
}

/// <summary>
/// Represents a parameterized query that can be made reactive.
/// </summary>
public interface IParameterizedQuery<T>
{
    /// <summary>
    /// Creates a live query that automatically refetches when tracked properties change.
    /// </summary>
    ILiveQuery<T> AsLive(INotifyPropertyChanged viewModel);
}

/// <summary>
/// Implementation of ILiveSet with strong typing for parameters.
/// </summary>
public class LiveSet<T, TParams> : ILiveSet<T, TParams>
{
    private readonly Func<TParams, string> _keyBuilder;
    private readonly Func<TParams, Task<T>> _fetcher;
    private readonly CacheOptions? _cacheOptions;
    private readonly Func<T, TParams, T>? _transform;

    public LiveSet(
        Func<TParams, string> keyBuilder,
        Func<TParams, Task<T>> fetcher,
        CacheOptions? cacheOptions,
        Func<T, TParams, T>? transform)
    {
        _keyBuilder = keyBuilder;
        _fetcher = fetcher;
        _cacheOptions = cacheOptions;
        _transform = transform;
    }

    public IParameterizedQuery<T> WithParams(Expression<Func<TParams>> paramsSelector)
    {
        return new ParameterizedQuery<T, TParams>(
            paramsSelector,
            _keyBuilder,
            _fetcher,
            _cacheOptions,
            _transform
        );
    }
}

/// <summary>
/// Implementation of IParameterizedQuery with compile-time type safety.
/// </summary>
public class ParameterizedQuery<T, TParams> : IParameterizedQuery<T>
{
    private readonly Expression<Func<TParams>> _paramsExpression;
    private readonly Func<TParams> _paramsSelector;
    private readonly Func<TParams, string> _keyBuilder;
    private readonly Func<TParams, Task<T>> _fetcher;
    private readonly CacheOptions? _cacheOptions;
    private readonly Func<T, TParams, T>? _transform;
    private readonly HashSet<string> _propertyDependencies;

    public ParameterizedQuery(
        Expression<Func<TParams>> paramsExpression,
        Func<TParams, string> keyBuilder,
        Func<TParams, Task<T>> fetcher,
        CacheOptions? cacheOptions,
        Func<T, TParams, T>? transform)
    {
        _paramsExpression = paramsExpression;
        _paramsSelector = paramsExpression.Compile();
        _keyBuilder = keyBuilder;
        _fetcher = fetcher;
        _cacheOptions = cacheOptions;
        _transform = transform;
        
        // Extract property dependencies from the expression tree at construction time
        _propertyDependencies = ExtractPropertyDependencies(_paramsExpression);
    }

    public ILiveQuery<T> AsLive(INotifyPropertyChanged viewModel)
    {
        var logger = QueryKitConfiguration.Instance.LoggerFactory.CreateLogger<ParameterizedQuery<T, TParams>>();
        
        // Create the live query with a dynamic cache key selector
        var query = new LiveQuery<T>(
            cacheKey: _keyBuilder(_paramsSelector()),
            fetcher: async () =>
            {
                var currentParams = _paramsSelector();
                var data = await _fetcher(currentParams);
                return _transform != null ? _transform(data, currentParams) : data;
            },
            cacheOptions: _cacheOptions,
            cacheKeySelector: () => _keyBuilder(_paramsSelector())
        );

        logger.LogDebug("Tracking properties: {Properties}", string.Join(", ", _propertyDependencies));

        // Use Rx.NET for clean, memory-safe subscription management
        var propertyChanges = Observable
            .FromEventPattern<PropertyChangedEventHandler, PropertyChangedEventArgs>(
                h => viewModel.PropertyChanged += h,
                h => viewModel.PropertyChanged -= h)
            .Where(e => e.EventArgs.PropertyName != null && 
                       _propertyDependencies.Contains(e.EventArgs.PropertyName))
            .Select(e => e.EventArgs.PropertyName!)
            .Do(propName => logger.LogDebug("Property changed: {PropertyName}, triggering refetch", propName));

        // Subscribe and handle property changes
        var subscription = propertyChanges.Subscribe(
            async propName =>
            {
                try
                {
                    await query.UpdateCacheKeyAsync();
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Error updating cache key for property {PropertyName}", propName);
                }
            },
            ex => logger.LogError(ex, "Error in property change stream"));

        // Register cleanup - this ensures proper unsubscription
        query.SetAdditionalDispose(() =>
        {
            subscription.Dispose();
            logger.LogDebug("Unsubscribed from ViewModel property changes");
        });

        // Initial fetch with proper error handling
        _ = Task.Run(async () =>
        {
            try
            {
                await query.FetchAsync();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Initial fetch failed");
            }
        });

        return query;
    }

    /// <summary>
    /// Extracts property names from the expression tree.
    /// This is how we know which ViewModel properties to track!
    /// </summary>
    private static HashSet<string> ExtractPropertyDependencies(Expression<Func<TParams>> expression)
    {
        var properties = new HashSet<string>();
        ExtractPropertiesFromExpression(expression.Body, properties);
        return properties;
    }

    private static void ExtractPropertiesFromExpression(Expression expression, HashSet<string> properties)
    {
        switch (expression)
        {
            case MemberExpression memberExpr:
                // Only add properties that are accessed on a closure or constant
                // This filters out intermediate properties like TodoQueryParams.Search
                // and captures the actual ViewModel properties like MainViewModel.SearchText
                if (memberExpr.Expression is ConstantExpression ||
                    memberExpr.Expression is MemberExpression parentMember && 
                    parentMember.Expression is ConstantExpression)
                {
                    properties.Add(memberExpr.Member.Name);
                }
                
                // Recursively check the object being accessed
                if (memberExpr.Expression != null)
                {
                    ExtractPropertiesFromExpression(memberExpr.Expression, properties);
                }
                break;
                
            case NewExpression newExpr:
                // Anonymous type or object initializer like "new TodoQueryParams { Search = SearchText }"
                foreach (var arg in newExpr.Arguments)
                {
                    ExtractPropertiesFromExpression(arg, properties);
                }
                break;
                
            case MemberInitExpression memberInit:
                // Object initializer syntax
                ExtractPropertiesFromExpression(memberInit.NewExpression, properties);
                foreach (var binding in memberInit.Bindings)
                {
                    if (binding is MemberAssignment assignment)
                    {
                        ExtractPropertiesFromExpression(assignment.Expression, properties);
                    }
                }
                break;
                
            case UnaryExpression unaryExpr:
                // Convert expressions
                ExtractPropertiesFromExpression(unaryExpr.Operand, properties);
                break;
                
            case MethodCallExpression methodCall:
                // Method calls on properties
                foreach (var arg in methodCall.Arguments)
                {
                    ExtractPropertiesFromExpression(arg, properties);
                }
                if (methodCall.Object != null)
                {
                    ExtractPropertiesFromExpression(methodCall.Object, properties);
                }
                break;
        }
    }
}
