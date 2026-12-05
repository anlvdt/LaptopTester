using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace LaptopTesterPro.UI.Converters;

public class BoolToErrorBackgroundConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var isError = value is bool b && b;
        return isError 
            ? Application.Current.FindResource("ErrorSubtle") 
            : Application.Current.FindResource("SuccessSubtle");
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
            ? Application.Current.FindResource("Error") 
            : Application.Current.FindResource("Success");
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
