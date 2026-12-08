using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace LaptopTesterPro.UI.Converters;

public class InverseBoolConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is bool b && !b;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => value is bool b && !b;
}

public class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is bool b && b ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => value is Visibility v && v == Visibility.Visible;
}

public class InverseBoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is bool b && !b ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => value is Visibility v && v == Visibility.Collapsed;
}

public class NullToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value != null ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

public class NullToBoolConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value != null;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

public class NullToCollapsedConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value == null ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

public class CountToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool hasItems = value is int count && count > 0;
        bool inverse = parameter?.ToString() == "inverse";
        
        if (inverse)
            return hasItems ? Visibility.Collapsed : Visibility.Visible;
        return hasItems ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

public class IntToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is int count && count > 0 ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

/// <summary>Visible when numeric value is finite and &gt; 0 (e.g. Wi‑Fi DownloadSpeed).</summary>
public class DoubleToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        double d = value switch
        {
            double x => x,
            float f => f,
            decimal m => (double)m,
            int i => i,
            long l => l,
            _ => 0d
        };
        return !double.IsNaN(d) && !double.IsInfinity(d) && d > 0
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

public class GreaterThanZeroConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is int i && i > 0;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

public class BytesToStringConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        long bytes = 0;
        if (value is long l) bytes = l;
        else if (value is int i) bytes = i;
        else if (value is double d) bytes = (long)d;
        else return "0 B";
        
        string[] sizes = { "B", "KB", "MB", "GB", "TB" };
        int order = 0;
        double size = bytes;
        while (size >= 1024 && order < sizes.Length - 1)
        {
            order++;
            size /= 1024;
        }
        return $"{size:0.##} {sizes[order]}";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

public class BytesToGBConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        long bytes = 0;
        if (value is long l) bytes = l;
        else if (value is int i) bytes = i;
        else return "0";
        
        double gb = bytes / (1024.0 * 1024 * 1024);
        return $"{gb:F1}";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

public class BoolToTextConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not bool b || parameter is not string texts) return "";
        var parts = texts.Split('|');
        return b ? parts[0] : (parts.Length > 1 ? parts[1] : "");
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

public class BoolToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not bool b) return Brushes.Gray;
        
        // If parameter is provided, use it (backward compatibility for custom needs)
        if (parameter is string colors && !string.IsNullOrEmpty(colors))
        {
            var parts = colors.Split('|');
            var colorStr = b ? parts[0] : (parts.Length > 1 ? parts[1] : "#505050");
            try 
            {
                return new SolidColorBrush((Color)ColorConverter.ConvertFromString(colorStr));
            }
            catch { return Brushes.Gray; }
        }

        // Default: Use themed Success/Surface
        return b ? (Application.Current?.TryFindResource("Success") as Brush ?? Brushes.Green) 
                 : (Application.Current?.TryFindResource("Surface") as Brush ?? Brushes.Gray);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

public class HealthToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not int percent) return Brushes.Gray;
        
        // Align with Driver/Startup health bands: Healthy/Good ≥80, Fair ≥60, Poor ≥40, Critical <40
        string resourceKey = percent switch
        {
            >= 80 => "Success",
            >= 60 => "WarningLight",
            >= 40 => "Warning",
            _ => "Error"
        };

        return Application.Current?.TryFindResource(resourceKey) as Brush
            ?? Application.Current?.TryFindResource(percent >= 60 ? "Warning" : "Error") as Brush
            ?? Brushes.Gray;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

public class StatusToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var status = value?.ToString()?.ToLower() ?? "";
        string resourceKey = status switch
        {
            "đạt" or "passed" or "ok" or "running" or "đang chạy" => "Success",
            "cảnh báo" or "warning" => "Warning",
            "không đạt" or "failed" or "lỗi" or "error" => "Error",
            _ => "TextMuted"
        };

        return Application.Current?.TryFindResource(resourceKey) as Brush ?? Brushes.Gray;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

public class PercentToHeightConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not double percent) return 0.0;
        var maxHeight = parameter is string s && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var h) ? h : 100.0;
        return percent * maxHeight;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

public class TempToWidthConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length < 2) return 0.0;
        double temp = 0;
        if (values[0] is float f) temp = f;
        else if (values[0] is double d) temp = d;
        else if (values[0] is int i) temp = i;
        
        double maxWidth = 100;
        if (values[1] is int w) maxWidth = w;
        else if (values[1] is double dw) maxWidth = dw;
        else if (values[1] is string s && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var sw)) maxWidth = sw;
        
        return Math.Min(maxWidth, Math.Max(0, temp / 100.0 * maxWidth));
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

public class HealthToBackgroundConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        int percent = 0;
        if (value is int i) percent = i;
        else if (value is double d) percent = (int)d;
        
        string resourceKey = percent switch
        {
            >= 80 => "SuccessSubtle",
            >= 50 => "WarningSubtle",
            _ => "ErrorSubtle"
        };

        return Application.Current?.TryFindResource(resourceKey) as Brush ?? Brushes.Transparent;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

public class StatusToBackgroundConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var status = value?.ToString()?.ToLower() ?? "";
        string resourceKey = status switch
        {
            "đạt" or "passed" or "ok" or "running" or "đang chạy" => "Success",
            "cảnh báo" or "warning" => "Warning",
            "không đạt" or "failed" or "lỗi" => "Error",
            "skipped" or "bỏ qua" => "SecondaryButton", // Will fallback to Surface or SecondaryButton style background
             _ => "Surface"
        };
        
        // Special case for skipped to use a gray/neutral background
        if (status == "skipped" || status == "bỏ qua") resourceKey = "BorderActiveBrush";

        return Application.Current?.TryFindResource(resourceKey) as Brush ?? Brushes.Transparent;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

public class StringToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => !string.IsNullOrEmpty(value?.ToString()) ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}


public class StepToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is int currentStep && parameter is string stepStr && int.TryParse(stepStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out int targetStep))
        {
            return currentStep == targetStep ? Visibility.Visible : Visibility.Collapsed;
        }
        return Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

public class GreaterThanConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is int intValue && parameter is string paramStr && int.TryParse(paramStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out int threshold))
        {
            return intValue > threshold;
        }
        if (value is double doubleValue && parameter is string paramStr2 && double.TryParse(paramStr2, NumberStyles.Float, CultureInfo.InvariantCulture, out double threshold2))
        {
            return doubleValue > threshold2;
        }
        return false;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}


public class PercentToWidthConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length < 2) return 0.0;
        
        double percent = 0;
        if (values[0] is int i) percent = i;
        else if (values[0] is double d) percent = d;
        else if (values[0] is float f) percent = f;
        
        double maxWidth = 100;
        if (values[1] is double dw) maxWidth = dw;
        else if (values[1] is int iw) maxWidth = iw;
        
        return Math.Max(0, Math.Min(maxWidth, percent / 100.0 * maxWidth));
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}


public class TempToWarningConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        double temp = 0;
        if (value is double d) temp = d;
        else if (value is float f) temp = f;
        else if (value is int i) temp = i;
        
        // Return true if temperature is >= 80°C (warning threshold)
        return temp >= 80;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

public class TempToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        double temp = 0;
        if (value is double d) temp = d;
        else if (value is float f) temp = f;
        else if (value is int i) temp = i;
        
        string resourceKey = temp switch
        {
            < 60 => "Success",
            < 80 => "Warning",
            _ => "Error"
        };

        return Application.Current?.TryFindResource(resourceKey) as Brush ?? Brushes.Gray;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

/// <summary>
/// Localizes English status values ("Passed"/"Failed"/"Warning"/"Pending"/"Skipped"/"Running"/"OK"/"Error")
/// by resolving QuickTest.WizardStatus.* / Common.Error resources for the active language
/// (vi → "Đạt", en → "Passed", …). Falls back to the historical Vietnamese literals when no
/// resource is available (unit tests / no Application context).
/// </summary>
public class StatusToVietnameseConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var status = value?.ToString()?.ToLower() ?? "";
        var key = status switch
        {
            "passed" or "ok" => "QuickTest.WizardStatus.Passed",
            "failed" => "QuickTest.WizardStatus.Failed",
            "warning" => "QuickTest.WizardStatus.Warning",
            "pending" => "QuickTest.WizardStatus.Pending",
            "skipped" => "QuickTest.WizardStatus.Skipped",
            "running" => "QuickTest.WizardStatus.Running",
            "error" => "Common.Error",
            _ => null
        };
        if (key == null) return value?.ToString() ?? "";

        var resolved = System.Windows.Application.Current?.TryFindResource(key) as string;
        if (!string.IsNullOrEmpty(resolved)) return resolved;

        // Resource missing (tests / early startup) — keep prior Vietnamese behavior
        return status switch
        {
            "passed" or "ok" => "Đạt",
            "failed" => "Không Đạt",
            "warning" => "Cảnh Báo",
            "pending" => "Chờ",
            "skipped" => "Bỏ Qua",
            "running" => "Đang Chạy",
            "error" => "Lỗi",
            _ => value?.ToString() ?? ""
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

/// <summary>
/// Converts audio level (0.0-1.0) to percentage (0-100) for use with PercentToWidthConverter
/// </summary>
public class LevelToPercentConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        double level = 0;
        if (value is double d) level = d;
        else if (value is float f) level = f;
        
        // Convert 0.0-1.0 level to 0-100 percent
        return Math.Max(0, Math.Min(100, level * 100));
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

/// <summary>
/// Converts a resource key string (e.g., "Success", "Warning", "Error", "TextMuted")
/// to the corresponding Brush from the application's resource dictionary.
/// Used with ViewModel properties that expose color intent as string keys.
/// </summary>
public class ResourceKeyToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not string resourceKey || string.IsNullOrEmpty(resourceKey))
            return Application.Current?.TryFindResource("TextMuted") as Brush ?? Brushes.Gray;

        resourceKey = resourceKey switch
        {
            "#10B981" or "#16A34A" or "#1DB954" or "#10b981" or "#059669" => "Success",
            "#F59E0B" or "#C9862A" or "#F59B23" or "#f59e0b" => "Warning",
            "#EF4444" or "#DC5A5A" or "#ef4444" or "#dc2626" => "Error",
            "#3B82F6" or "#3b82f6" => "Info",
            "#6B7280" or "#6b7280" => "TextMuted",
            _ => resourceKey
        };

        return Application.Current?.TryFindResource(resourceKey) as Brush ?? Brushes.Gray;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

/// <summary>
/// Converts a percentage (0-100) to an arc PathGeometry for circular ring gauges.
/// Parameter format: "radius,center" e.g. "34,40" means radius=34 with center at (40,40).
/// If only one value, it's the radius and center = radius.
/// Arc starts at top (12 o'clock) and goes clockwise.
/// </summary>
public class PercentToArcConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        double percent = 0;
        if (value is double d) percent = d;
        else if (value is int i) percent = i;
        else if (value is float f) percent = f;

        double radius = 34;
        double center = 40;
        
        if (parameter is string s)
        {
            var parts = s.Split(';');
            if (parts.Length >= 1 && double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var r)) radius = r;
            if (parts.Length >= 2 && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var c)) center = c;
            else center = radius;
        }
        
        percent = Math.Max(0, Math.Min(100, percent));
        if (percent <= 0) return Geometry.Empty;
        if (percent >= 100) percent = 99.99;

        double angle = percent / 100.0 * 360.0;
        double radians = (angle - 90) * Math.PI / 180.0;

        double cx = center;
        double cy = center;
        
        var startX = cx;
        var startY = cy - radius;
        var endX = cx + radius * Math.Cos(radians);
        var endY = cy + radius * Math.Sin(radians);

        bool isLargeArc = angle > 180;

        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(new Point(startX, startY), false, false);
            ctx.ArcTo(
                new Point(endX, endY),
                new Size(radius, radius),
                0,
                isLargeArc,
                SweepDirection.Clockwise,
                true,
                false);
        }
        geometry.Freeze();
        return geometry;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}
