using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using TodoApp.Wpf.Models;

namespace TodoApp.Wpf;

public class PriorityToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is TodoPriority priority)
        {
            return priority switch
            {
                TodoPriority.High => new SolidColorBrush(Color.FromRgb(244, 67, 54)), // Red
                TodoPriority.Medium => new SolidColorBrush(Color.FromRgb(255, 152, 0)), // Orange
                TodoPriority.Low => new SolidColorBrush(Color.FromRgb(76, 175, 80)), // Green
                _ => new SolidColorBrush(Colors.Gray)
            };
        }
        return new SolidColorBrush(Colors.Gray);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

public class BoolToTextDecorationConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool isCompleted && isCompleted)
        {
            return TextDecorations.Strikethrough;
        }
        return null!;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
