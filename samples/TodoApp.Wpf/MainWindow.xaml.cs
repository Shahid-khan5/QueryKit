using System.Windows;
using TodoApp.Wpf.ViewModels;

namespace TodoApp.Wpf;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        
        // Set DataContext from App's service provider
        DataContext = ((App)Application.Current).Services.GetService(typeof(MainViewModel));
        
        // Subscribe to window closing event to dispose ViewModel
        Closing += OnWindowClosing;
    }

    private void OnWindowClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        // Dispose ViewModel to clean up subscriptions and prevent memory leaks
        if (DataContext is MainViewModel viewModel)
        {
            viewModel.Dispose();
        }
    }
}
