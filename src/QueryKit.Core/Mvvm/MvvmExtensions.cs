using System.ComponentModel;
using System.Linq.Expressions;
using QueryKit.Core.Queries;

namespace QueryKit.Core.Mvvm;

/// <summary>
/// Extension methods for integrating queries with MVVM ViewModels.
/// </summary>
public static class MvvmExtensions
{
    /// <summary>
    /// Creates a live query that automatically refetches when specified properties change.
    /// </summary>
    public static ILiveQuery<T> AsLive<T>(
        this LiveQuery<T> query,
        INotifyPropertyChanged viewModel,
        params string[] propertyNames)
    {
        if (propertyNames.Length > 0)
        {
            viewModel.PropertyChanged += async (s, e) =>
            {
                if (propertyNames.Contains(e.PropertyName))
                {
                    await query.InvalidateAsync();
                }
            };
        }

        // Initial fetch
        _ = query.FetchAsync();

        return query;
    }

    /// <summary>
    /// Extracts property names from a lambda expression.
    /// Example: vm => new { vm.SearchText, vm.Page }
    /// </summary>
    public static string[] ExtractPropertyNames<TViewModel>(Expression<Func<TViewModel, object>> expression)
    {
        var properties = new List<string>();

        if (expression.Body is NewExpression newExpr)
        {
            foreach (var arg in newExpr.Arguments)
            {
                if (arg is MemberExpression memberExpr)
                {
                    properties.Add(memberExpr.Member.Name);
                }
            }
        }
        else if (expression.Body is MemberExpression memberExpr)
        {
            properties.Add(memberExpr.Member.Name);
        }

        return properties.ToArray();
    }
}
