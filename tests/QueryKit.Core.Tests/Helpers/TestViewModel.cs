using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace QueryKit.Core.Tests.Helpers;

/// <summary>
/// Test ViewModel for testing reactive queries with property changes.
/// </summary>
public class TestViewModel : INotifyPropertyChanged
{
    private string _searchText = "";
    private int _page = 1;
    private bool _isActive = true;
    private string _sortBy = "name";

    public event PropertyChangedEventHandler? PropertyChanged;

    public string SearchText
    {
        get => _searchText;
        set => SetProperty(ref _searchText, value);
    }

    public int Page
    {
        get => _page;
        set => SetProperty(ref _page, value);
    }

    public bool IsActive
    {
        get => _isActive;
        set => SetProperty(ref _isActive, value);
    }

    public string SortBy
    {
        get => _sortBy;
        set => SetProperty(ref _sortBy, value);
    }

    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

/// <summary>
/// Helper to track property change events.
/// </summary>
public class PropertyChangeTracker : IDisposable
{
    private readonly INotifyPropertyChanged _target;
    private readonly List<string> _changedProperties = new();

    public PropertyChangeTracker(INotifyPropertyChanged target)
    {
        _target = target;
        _target.PropertyChanged += OnPropertyChanged;
    }

    private void OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != null)
        {
            _changedProperties.Add(e.PropertyName);
        }
    }

    public IReadOnlyList<string> ChangedProperties => _changedProperties;

    public bool WasChanged(string propertyName) => _changedProperties.Contains(propertyName);

    public int ChangeCount(string propertyName) => _changedProperties.Count(p => p == propertyName);

    public void Reset() => _changedProperties.Clear();

    public void Dispose()
    {
        _target.PropertyChanged -= OnPropertyChanged;
    }
}
