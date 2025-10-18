using System.Windows;
using TodoApp.Wpf.ViewModels;

namespace TodoApp.Wpf;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow(TodosViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}