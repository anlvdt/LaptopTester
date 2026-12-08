using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace LaptopTesterPro.UI.Converters;

public class BoolToErrorBackgroundConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var isError = value is bool b && b;
        return isError 
            ? (Application.Current?.TryFindResource("ErrorSubtle") as Brush ?? Brushes.DarkRed)
            : (Application.Current?.TryFindResource("SuccessSubtle") as Brush ?? Brushes.DarkGreen);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

public class BoolToErrorForegroundConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var isError = value is bool b && b;
        return isError 
            ? (Application.Current?.TryFindResource("Error") as Brush ?? Brushes.Red)
            : (Application.Current?.TryFindResource("Success") as Brush ?? Brushes.Green);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
