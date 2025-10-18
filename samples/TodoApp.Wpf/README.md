# QueryKit WPF Demo - Todo List Application

## Overview

This demo showcases **QueryKit**'s capabilities in a real-world WPF application with MVVM pattern.

## Features Demonstrated

### ✅ **Core QueryKit Features**

- **Automatic Caching** - Todos are cached for 2 minutes (configurable via `StaleTime`)
- **Loading States** - `IsLoading`, `IsFetching`, `IsSuccess`, `IsError`
- **Error Handling** - Automatic retry with exponential backoff (3 retries)
- **Query Deduplication** - Same query keys share cache
- **Thread-Safe Updates** - UI updates marshalled to UI thread automatically

### 🔍 **Search with Debouncing**

- Type in the search box - queries debounce at 300ms
- Each search query gets its own cache entry
- `KeepPreviousData` shows old results while fetching new ones (no flashing!)

### ⚡ **Optimistic Updates**

- **Add Todo** - Appears instantly, then confirmed with server
- **Toggle Complete** - Checkbox updates immediately
- **Delete Todo** - Removes from UI right away
- Automatic rollback on error!

### 🎨 **UI States**

- **Pending/Loading** - Yellow banner with loading message
- **Success** - Shows todo list
- **Error** - Red banner with error message + retry button
- **Fetching** - Footer shows "Fetching..." while background refresh happens

### 📊 **Query Status Footer**

- Real-time query status indicator
- Last updated timestamp
- Shows difference between `IsLoading` vs `IsFetching`

## How to Run

```bash
cd samples/TodoApp.Wpf
dotnet run
```

## Code Walkthrough

### QueryKeys

```csharp
// Different search queries = different cache entries
new TodosQueryKey(SearchQuery: "urgent")  // Cache key: "todos:search=urgent"
new TodosQueryKey(SearchQuery: null)      // Cache key: "todos:search=all"
```

### Query Creation

```csharp
TodosQuery = _queryClient.CreateQuery(
    new TodosQueryKey(searchQuery),
    async ct => await _todoService.GetTodosAsync(searchQuery, ct),
    new QueryOptions
    {
        StaleTime = TimeSpan.FromMinutes(2),
        KeepPreviousData = true  // 👈 Prevents UI flash during refetch
    }
);
```

### Optimistic Updates

```csharp
// 1. Update UI immediately
_queryClient.SetQueryData(key, optimisticData);

// 2. Call API
await _todoService.CreateTodoAsync(newTodo);

// 3. Invalidate to get real data
await _queryClient.InvalidateQueriesAsync(...);

// 4. If error: rollback happens automatically
```

### XAML Data Binding

```xml
<!-- Bind directly to query properties -->
<ItemsControl ItemsSource="{Binding TodosQuery.Data}"/>

<!-- Show loading state -->
<Border Visibility="{Binding TodosQuery.IsLoading, Converter=...}">
    <TextBlock Text="Loading..."/>
</Border>

<!-- Show error -->
<Border Visibility="{Binding TodosQuery.IsError, Converter=...}">
    <TextBlock Text="{Binding TodosQuery.Error.Message}"/>
</Border>
```

## Try These Scenarios

1. **Search Debouncing**

   - Type quickly in search box
   - Notice only one API call after you stop typing

2. **Cache Behavior**

   - Search for "Learn"
   - Clear search → see instant load (from cache!)
   - Wait 2 minutes → refetch happens automatically

3. **Optimistic Updates**

   - Add a todo → appears instantly
   - Toggle completion → instant UI update
   - Delete a todo → removes immediately

4. **Error Handling**

   - Service has 5% random error rate
   - Refresh until you hit an error
   - Notice automatic retry (watch network delay)
   - Click "Try Again" to refetch

5. **Background Refetch**
   - Let data load
   - Click "Refresh" button
   - Notice: old data stays visible while fetching (see footer shows "Fetching...")

## Architecture

```
App.xaml.cs
├── DI Setup
│   ├── QueryClient (Singleton)
│   ├── MockTodoService (Singleton)
│   └── TodosViewModel (Transient)
│
ViewModels/
├── TodosViewModel.cs
│   ├── Search with debouncing
│   ├── CRUD operations
│   └── Optimistic updates
│
Services/
├── ITodoService
└── MockTodoService (simulates network delay + errors)

QueryKeys/
├── TodosQueryKey (includes search parameter)
└── TodoDetailQueryKey (for future detail view)
```

## Key Learnings

### 1. **Query Keys Matter**

Include all parameters that affect the result:

```csharp
✅ new TodosQueryKey(SearchQuery: "test")
❌ new TodosQueryKey()  // Missing search = wrong cache!
```

### 2. **SetQueryData vs Invalidate**

- `SetQueryData` → Update cache directly (optimistic updates)
- `Invalidate` → Mark stale + refetch

### 3. **KeepPreviousData**

Essential for search/pagination - prevents UI flashing:

```csharp
new QueryOptions { KeepPreviousData = true }
```

### 4. **Thread Safety is Automatic**

QueryKit marshals all property changes to UI thread - no Dispatcher.Invoke needed!

## Next Steps

- Add WPF-specific DI extensions (like MAUI's `AddQueryKit()`)
- Implement mutation tracking
- Add query devtools window
- Infinite scroll / pagination example

---

**QueryKit makes data fetching in WPF/MAUI feel like magic! 🎉**
