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
    }
}
