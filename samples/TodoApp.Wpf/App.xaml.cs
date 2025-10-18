using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using QueryKit.Core;
using TodoApp.Wpf.Services;
using TodoApp.Wpf.ViewModels;

namespace TodoApp.Wpf;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    private readonly ServiceProvider _serviceProvider;

    public App()
    {
        var services = new ServiceCollection();
        ConfigureServices(services);
        _serviceProvider = services.BuildServiceProvider();
    }

    private void ConfigureServices(IServiceCollection services)
    {
        // QueryKit - Register as singleton
        services.AddSingleton<IQueryClient>(sp => new QueryClient(new QueryClientOptions
        {
            DefaultQueryOptions = new QueryOptions
            {
                StaleTime = TimeSpan.FromMinutes(5),
                RetryCount = 3,
                RetryDelay = attempt => TimeSpan.FromSeconds(Math.Pow(2, attempt))
            }
        }));

        // Services
        services.AddSingleton<ITodoService, MockTodoService>();

        // ViewModels
        services.AddTransient<TodosViewModel>();

        // Windows
        services.AddTransient<MainWindow>();
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var mainWindow = _serviceProvider.GetRequiredService<MainWindow>();
        mainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _serviceProvider.Dispose();
        base.OnExit(e);
    }
}

