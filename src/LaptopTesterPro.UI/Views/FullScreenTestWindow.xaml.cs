using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using LaptopTesterPro.Core.Services;
using Microsoft.Extensions.DependencyInjection;

namespace LaptopTesterPro.UI.Views;

public enum DisplayTestMode
{
    Color,
    DeadPixel,
    Gradient,
    Pattern
}

public partial class FullScreenTestWindow : Window, INotifyPropertyChanged
{
    private readonly Brush[] _colors;
    private readonly Brush[] _gradients;
    private readonly Brush[] _patterns;
    private readonly ILocalizationService? _localization;
    private int _currentColorIndex;
    private int _deadPixelCount;
    private bool _isDeadPixelMode;
    private bool _isGradientMode;
    private bool _isPatternMode;
    private bool _showGrid;
    private DisplayTestMode _testMode;
    
    public enum DisplayTestResult { Pending, Passed, Failed, Skipped }
    public DisplayTestResult Result { get; private set; } = DisplayTestResult.Pending;

    public event PropertyChangedEventHandler? PropertyChanged;

    public Brush TestColor => _testMode switch
    {
        DisplayTestMode.Gradient => _gradients[_currentColorIndex % _gradients.Length],
        DisplayTestMode.Pattern => _patterns[_currentColorIndex % _patterns.Length],
        _ => _colors[_currentColorIndex % _colors.Length]
    };
    
    public string CurrentColorName => _testMode switch
    {
        DisplayTestMode.Gradient => GetGradientName(_currentColorIndex % _gradients.Length),
        DisplayTestMode.Pattern => GetPatternName(_currentColorIndex % _patterns.Length),
        _ => GetColorName(_currentColorIndex % _colors.Length)
    };

    public int DeadPixelCount
    {
        get => _deadPixelCount;
        set { _deadPixelCount = value; OnPropertyChanged(); }
    }

    public bool IsDeadPixelMode
    {
        get => _isDeadPixelMode;
        set { _isDeadPixelMode = value; OnPropertyChanged(); }
    }

    public bool ShowGrid
    {
        get => _showGrid;
        set { _showGrid = value; OnPropertyChanged(); }
    }

    public FullScreenTestWindow(bool deadPixelMode = false, bool gradientMode = false, DisplayTestMode testMode = DisplayTestMode.Color)
    {
        _localization = App.Services.GetService<ILocalizationService>();
        
        _colors = new Brush[]
        {
            Brushes.Red,
            Brushes.Green,
            Brushes.Blue,
            Brushes.White,
            Brushes.Black,
            Brushes.Yellow,
            Brushes.Cyan,
            Brushes.Magenta,
            new SolidColorBrush(Color.FromRgb(128, 128, 128))
        };

        _gradients = new Brush[]
        {
            new LinearGradientBrush(Colors.Black, Colors.White, 0),
            new LinearGradientBrush(Colors.Black, Colors.Red, 0),
            new LinearGradientBrush(Colors.Black, Colors.Green, 0),
            new LinearGradientBrush(Colors.Black, Colors.Blue, 0),
            new LinearGradientBrush(Colors.Red, Colors.Blue, 0),
            new LinearGradientBrush(Colors.Red, Colors.Green, 0),
            new LinearGradientBrush(Colors.Green, Colors.Blue, 0),
            // Vertical gradients
            new LinearGradientBrush(Colors.Black, Colors.White, 90),
            new LinearGradientBrush(Colors.Red, Colors.Blue, 90),
        };
        
        _patterns = CreatePatternBrushes();

        // Handle legacy parameters
        if (deadPixelMode)
            testMode = DisplayTestMode.DeadPixel;
        else if (gradientMode)
            testMode = DisplayTestMode.Gradient;
            
        _testMode = testMode;
        _isDeadPixelMode = testMode == DisplayTestMode.DeadPixel;
        _isGradientMode = testMode == DisplayTestMode.Gradient;
        _isPatternMode = testMode == DisplayTestMode.Pattern;
        _showGrid = _isDeadPixelMode;

        InitializeComponent();
        DataContext = this;

        UpdateBackground();

        if (_showGrid)
        {
            Loaded += (s, e) => DrawGrid();
        }
        
        if (_isPatternMode)
        {
            Loaded += (s, e) => DrawPattern();
        }

        // Hide instructions delayed - changed to NOT hide automatically or only delay longer if buttons are there?
        // Actually user wants buttons to click. If we auto hide, they can't click.
        // Let's keep it visible or show on mouse move. For now let's set a long timeout or remove auto-hide if buttons are critical.
        // User request: "chỉ cần confirm trên modal" -> buttons must be accessible.
        // Let's remove the auto-hide timer for now, or make it toggleable?
        // Better: Don't hide it automatically so user can click buttons. Or only hide the text part?
        // Let's keep it simple: Don't auto-hide the overlay completely if it contains the buttons.
        /* 
        var timer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(3)
        };
        timer.Tick += (s, e) =>
        {
            InstructionsOverlay.Visibility = Visibility.Collapsed;
            timer.Stop();
        };
        timer.Start();
        */
    }
    
    private Brush[] CreatePatternBrushes()
    {
        var patterns = new List<Brush>();
        
        // Checkerboard pattern (kiểm tra độ sắc nét)
        var checkerboard = new DrawingBrush
        {
            TileMode = TileMode.Tile,
            Viewport = new Rect(0, 0, 20, 20),
            ViewportUnits = BrushMappingMode.Absolute,
            Drawing = new GeometryDrawing
            {
                Brush = Brushes.White,
                Geometry = new GeometryGroup
                {
                    Children = new GeometryCollection
                    {
                        new RectangleGeometry(new Rect(0, 0, 10, 10)),
                        new RectangleGeometry(new Rect(10, 10, 10, 10))
                    }
                }
            }
        };
        patterns.Add(checkerboard);
        
        // Fine checkerboard (kiểm tra độ phân giải)
        var fineChecker = new DrawingBrush
        {
            TileMode = TileMode.Tile,
            Viewport = new Rect(0, 0, 4, 4),
            ViewportUnits = BrushMappingMode.Absolute,
            Drawing = new GeometryDrawing
            {
                Brush = Brushes.White,
                Geometry = new GeometryGroup
                {
                    Children = new GeometryCollection
                    {
                        new RectangleGeometry(new Rect(0, 0, 2, 2)),
                        new RectangleGeometry(new Rect(2, 2, 2, 2))
                    }
                }
            }
        };
        patterns.Add(fineChecker);
        
        // Horizontal lines
        var hLines = new DrawingBrush
        {
            TileMode = TileMode.Tile,
            Viewport = new Rect(0, 0, 10, 4),
            ViewportUnits = BrushMappingMode.Absolute,
            Drawing = new GeometryDrawing
            {
                Brush = Brushes.White,
                Geometry = new RectangleGeometry(new Rect(0, 0, 10, 2))
            }
        };
        patterns.Add(hLines);
        
        // Vertical lines
        var vLines = new DrawingBrush
        {
            TileMode = TileMode.Tile,
            Viewport = new Rect(0, 0, 4, 10),
            ViewportUnits = BrushMappingMode.Absolute,
            Drawing = new GeometryDrawing
            {
                Brush = Brushes.White,
                Geometry = new RectangleGeometry(new Rect(0, 0, 2, 10))
            }
        };
        patterns.Add(vLines);
        
        // Grid pattern
        var grid = new DrawingBrush
        {
            TileMode = TileMode.Tile,
            Viewport = new Rect(0, 0, 20, 20),
            ViewportUnits = BrushMappingMode.Absolute,
            Drawing = new GeometryDrawing
            {
                Pen = new Pen(Brushes.White, 1),
                Geometry = new RectangleGeometry(new Rect(0, 0, 20, 20))
            }
        };
        patterns.Add(grid);
        
        return patterns.ToArray();
    }

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape:
                Result = DisplayTestResult.Skipped;
                DialogResult = true;
                Close();
                break;
            case Key.Space:
            case Key.Right:
                NextColor();
                break;
            case Key.Left:
                PreviousColor();
                break;
            case Key.G:
                ToggleGrid();
                break;
            case Key.H:
                InstructionsOverlay.Visibility = InstructionsOverlay.Visibility == Visibility.Visible
                    ? Visibility.Collapsed
                    : Visibility.Visible;
                break;
        }
    }

    private void OnBackgroundClick(object sender, MouseButtonEventArgs e)
    {
        // Only change color if clicking the background, not controls
        if (e.OriginalSource == MainRootGrid || e.OriginalSource is Shape)
        {
            NextColor();
        }
    }

    private void OnMouseRightClick(object sender, MouseButtonEventArgs e)
    {
        if (_isDeadPixelMode)
        {
            DeadPixelCount++;
            MarkDeadPixelAt(e.GetPosition(this));
        }
    }

    private void NextColor()
    {
        var maxIndex = _testMode switch
        {
            DisplayTestMode.Gradient => _gradients.Length,
            DisplayTestMode.Pattern => _patterns.Length,
            _ => _colors.Length
        };
        _currentColorIndex = (_currentColorIndex + 1) % maxIndex;
        UpdateBackground();
        
        if (_isPatternMode) DrawPattern();
    }

    private void PreviousColor()
    {
        var maxIndex = _testMode switch
        {
            DisplayTestMode.Gradient => _gradients.Length,
            DisplayTestMode.Pattern => _patterns.Length,
            _ => _colors.Length
        };
        _currentColorIndex = (_currentColorIndex - 1 + maxIndex) % maxIndex;
        UpdateBackground();
        
        if (_isPatternMode) DrawPattern();
    }

    private void UpdateBackground()
    {
        ColorNameText.Text = CurrentColorName;
        OnPropertyChanged(nameof(TestColor));
        OnPropertyChanged(nameof(CurrentColorName));
    }
    
    private void DrawPattern()
    {
        GridCanvas.Children.Clear();
        
        var width = ActualWidth > 0 ? ActualWidth : SystemParameters.PrimaryScreenWidth;
        var height = ActualHeight > 0 ? ActualHeight : SystemParameters.PrimaryScreenHeight;
        
        var rect = new Rectangle
        {
            Width = width,
            Height = height,
            Fill = _patterns[_currentColorIndex % _patterns.Length]
        };
        
        GridCanvas.Children.Add(rect);
        GridCanvas.Visibility = Visibility.Visible;
    }

    private void ToggleGrid()
    {
        ShowGrid = !ShowGrid;
        GridCanvas.Visibility = ShowGrid ? Visibility.Visible : Visibility.Collapsed;
        if (ShowGrid)
        {
            DrawGrid();
        }
    }

    private void DrawGrid()
    {
        GridCanvas.Children.Clear();

        var width = ActualWidth > 0 ? ActualWidth : SystemParameters.PrimaryScreenWidth;
        var height = ActualHeight > 0 ? ActualHeight : SystemParameters.PrimaryScreenHeight;
        var gridSize = 50;

        var gridBrush = new SolidColorBrush(Color.FromArgb(100, 255, 255, 255));

        for (double x = 0; x < width; x += gridSize)
        {
            var line = new Line { X1 = x, Y1 = 0, X2 = x, Y2 = height, Stroke = gridBrush, StrokeThickness = 1 };
            GridCanvas.Children.Add(line);
        }

        for (double y = 0; y < height; y += gridSize)
        {
            var line = new Line { X1 = 0, Y1 = y, X2 = width, Y2 = y, Stroke = gridBrush, StrokeThickness = 1 };
            GridCanvas.Children.Add(line);
        }
    }

    private void MarkDeadPixelAt(Point position)
    {
        var marker = new Ellipse
        {
            Width = 20,
            Height = 20,
            Stroke = Brushes.Red,
            StrokeThickness = 3,
            Fill = new SolidColorBrush(Color.FromArgb(100, 255, 0, 0))
        };

        Canvas.SetLeft(marker, position.X - 10);
        Canvas.SetTop(marker, position.Y - 10);
        GridCanvas.Children.Add(marker);
    }

    private string R(string resourceKey, string fallback) =>
        TryFindResource(resourceKey) as string
        ?? Application.Current?.TryFindResource(resourceKey) as string
        ?? fallback;

    private string GetColorName(int index) => index switch
    {
        0 => R("Display.Color.Red", "Red"),
        1 => R("Display.Color.Green", "Green"),
        2 => R("Display.Color.Blue", "Blue"),
        3 => R("Display.Color.White", "White"),
        4 => R("Display.Color.Black", "Black"),
        5 => R("Display.Color.Yellow", "Yellow"),
        6 => R("Display.Color.Cyan", "Cyan"),
        7 => R("Display.Color.Magenta", "Magenta"),
        8 => R("Display.Color.Gray", "50% Gray"),
        _ => R("Display.Color.Unknown", "Unknown")
    };

    private string GetGradientName(int index) => index switch
    {
        0 => R("Display.Gradient.HorizBlackWhite", "Horizontal Gradient: Black → White"),
        1 => R("Display.Gradient.HorizBlackRed", "Horizontal Gradient: Black → Red"),
        2 => R("Display.Gradient.HorizBlackGreen", "Horizontal Gradient: Black → Green"),
        3 => R("Display.Gradient.HorizBlackBlue", "Horizontal Gradient: Black → Blue"),
        4 => R("Display.Gradient.HorizRedBlue", "Horizontal Gradient: Red → Blue"),
        5 => R("Display.Gradient.HorizRedGreen", "Horizontal Gradient: Red → Green"),
        6 => R("Display.Gradient.HorizGreenBlue", "Horizontal Gradient: Green → Blue"),
        7 => R("Display.Gradient.VertBlackWhite", "Vertical Gradient: Black → White"),
        8 => R("Display.Gradient.VertRedBlue", "Vertical Gradient: Red → Blue"),
        _ => "Gradient"
    };
    
    private string L(string key) => _localization?.Get(key) ?? key;

    private string GetPatternName(int index) => index switch
    {
        0 => L("display.patternLargeSquare"),
        1 => L("display.patternSmallSquare"),
        2 => L("display.patternHorizontalLines"),
        3 => L("display.patternVerticalLines"),
        4 => L("display.patternGrid"),
        _ => "Pattern"
    };

    public int GetDeadPixelCount() => _deadPixelCount;

    private void OnPassClick(object sender, RoutedEventArgs e)
    {
        Result = DisplayTestResult.Passed;
        DialogResult = true;
        Close();
    }

    private void OnFailClick(object sender, RoutedEventArgs e)
    {
        Result = DisplayTestResult.Failed;
        DialogResult = true;
        Close();
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        Result = DisplayTestResult.Skipped;
        DialogResult = true;
        Close();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (Result == DisplayTestResult.Pending)
            Result = DisplayTestResult.Skipped;

        base.OnClosing(e);
    }
}
