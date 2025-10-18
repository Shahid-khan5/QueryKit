using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using TodoApp.Wpf.Data;
using TodoApp.Wpf.Services;
using TodoApp.Wpf.ViewModels;

namespace TodoApp.Wpf;

public partial class App : Application
{
    private ServiceProvider? _serviceProvider;

    public IServiceProvider Services => _serviceProvider!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Setup Dependency Injection
        var services = new ServiceCollection();
        ConfigureServices(services);
        _serviceProvider = services.BuildServiceProvider();

        // Show main window
        var mainWindow = new MainWindow();
        mainWindow.Show();
    }

    private void ConfigureServices(ServiceCollection services)
    {
        // Register services
        services.AddSingleton<TodoApiService>();
        services.AddSingleton<TodoQueryContext>();

        // Register ViewModels
        services.AddTransient<MainViewModel>();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _serviceProvider?.Dispose();
        base.OnExit(e);
    }
}
