# QueryKit

A powerful data-fetching and caching library for .NET applications, inspired by TanStack React Query. QueryKit provides declarative APIs for managing server state across MAUI, WPF, and WinForms applications.

## Features

- 🚀 **Declarative Data Fetching**: Simple, composable API for async operations
- 💾 **Automatic Caching**: Smart caching with configurable staleness
- 🔄 **Background Updates**: Automatic refetching and cache invalidation
- 📱 **Platform Native**: Deep integration with MAUI, WPF, and WinForms
- 🎯 **Type Safe**: Full C# type safety with nullable reference types
- 📊 **Observable**: Built-in INotifyPropertyChanged for seamless data binding
- ⚡ **Performance**: Mobile-first design with aggressive optimizations
- 🔧 **Developer Experience**: Comprehensive IntelliSense and debugging tools

## Supported Platforms

- .NET 7.0, 8.0, 9.0, 10.0
- .NET Standard 2.0
- MAUI (iOS, Android, macOS Catalyst, Windows)
- WPF (.NET 7-10)
- WinForms (.NET 7-10)

## Quick Start

### Installation

```bash
# Core library
dotnet add package QueryKit.Core

# Platform-specific packages
dotnet add package QueryKit.Maui       # For MAUI apps
dotnet add package QueryKit.Wpf        # For WPF apps
dotnet add package QueryKit.WinForms   # For WinForms apps
```

### Basic Usage

```csharp
public partial class TodosViewModel : ObservableObject
{
    private readonly IQueryClient _queryClient;

    public TodosViewModel(IQueryClient queryClient)
    {
        _queryClient = queryClient;

        TodosQuery = _queryClient.CreateQuery(
            key: "todos",
            fetcher: async ct => await GetTodosAsync(ct)
        );
    }

    public IQuery<List<Todo>> TodosQuery { get; }

    [RelayCommand]
    private async Task Refresh() => await TodosQuery.RefetchAsync();
}
```

### XAML Data Binding

```xml
<CollectionView ItemsSource="{Binding TodosQuery.Data}">
    <CollectionView.EmptyView>
        <StackLayout IsVisible="{Binding TodosQuery.IsLoading}">
            <ActivityIndicator IsRunning="True" />
            <Label Text="Loading..." />
        </StackLayout>
    </CollectionView.EmptyView>
</CollectionView>
```

## Project Structure

```
QueryKit/
├── src/
│   ├── QueryKit.Core/           # Platform-agnostic core
│   ├── QueryKit.SourceGenerators/  # Roslyn source generators
│   ├── QueryKit.Maui/           # MAUI integration
│   ├── QueryKit.Wpf/            # WPF integration
│   ├── QueryKit.WinForms/       # WinForms integration
│   └── QueryKit.DevTools/       # Developer tools
├── samples/                     # Example applications
└── tests/                       # Unit and integration tests
```

## Core Concepts

### Query

A Query represents a cached, asynchronous request for data. It automatically:

- Fetches data when created
- Caches results with configurable staleness
- Provides observable properties for UI binding
- Handles loading, error, and success states

### Query Keys

Query keys uniquely identify cached data. Use record types for structural equality:

```csharp
public record TodosQueryKey(
    string? Search = null,
    TodoSortOption SortBy = TodoSortOption.CreatedDate,
    bool Descending = true
) : QueryKey;
```

### QueryClient

The central coordinator for all queries in your application. Typically registered as a singleton:

```csharp
// MAUI
services.AddQueryKit(options =>
{
    options.DefaultQueryOptions.StaleTime = TimeSpan.FromMinutes(3);
});
```

## Documentation

- [Getting Started Guide](docs/getting-started.md)
- [API Reference](docs/api-reference.md)
- [Migration from React Query](docs/migration-from-react-query.md)
- [Platform Guides](docs/platform-guides/)

## Contributing

Contributions are welcome! Please read our [Contributing Guide](CONTRIBUTING.md) for details.

## License

MIT License - see [LICENSE](LICENSE) for details.

## Acknowledgments

Inspired by [TanStack React Query](https://tanstack.com/query) - bringing the best of React state management to .NET.
