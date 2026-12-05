using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using LaptopTesterPro.UI.ViewModels;

namespace LaptopTesterPro.UI.Views;

public partial class TouchpadTestView : UserControl
{
    private const int MaxCanvasSegments = 500;
    private readonly List<DispatcherTimer> _activeTimers = new();
    private int _leftClicks;
    private int _rightClicks;
    private int _scrolls;
    private Point? _lastPoint;

    public TouchpadTestView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private TouchpadTestViewModel? ViewModel => DataContext as TouchpadTestViewModel;

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        EnsureViewModelTesting();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        foreach (var timer in _activeTimers.ToArray())
        {
            timer.Stop();
        }
        _activeTimers.Clear();

        if (ViewModel is { IsTesting: true } vm)
        {
            vm.StopTestCommand.Execute(null);
        }
    }

    private void EnsureViewModelTesting()
    {
        if (ViewModel is { IsTesting: false, IsPresent: true } vm)
        {
            vm.StartTestCommand.Execute(null);
        }
    }

    private Brush ResolveBrush(string resourceKey, Brush fallback) =>
        TryFindResource(resourceKey) as Brush
        ?? Application.Current?.TryFindResource(resourceKey) as Brush
        ?? fallback;

    private void OnCanvasMouseMove(object sender, MouseEventArgs e)
    {
        var pos = e.GetPosition(DrawingCanvas);
        EnsureViewModelTesting();

        if (_lastPoint.HasValue)
        {
            while (DrawingCanvas.Children.Count >= MaxCanvasSegments)
            {
                DrawingCanvas.Children.RemoveAt(0);
            }

            var line = new Line
            {
                X1 = _lastPoint.Value.X,
                Y1 = _lastPoint.Value.Y,
                X2 = pos.X,
                Y2 = pos.Y,
                Stroke = ResolveBrush("Info", Brushes.DodgerBlue),
                StrokeThickness = 3,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };
            DrawingCanvas.Children.Add(line);

            var dx = pos.X - _lastPoint.Value.X;
            var dy = pos.Y - _lastPoint.Value.Y;
            if ((dx * dx + dy * dy) >= 16)
            {
                ViewModel?.AddTouchPoint(pos);
            }
        }
        else
        {
            ViewModel?.AddTouchPoint(pos);
        }

        _lastPoint = pos;
    }

    private void OnCanvasLeftClick(object sender, MouseButtonEventArgs e)
    {
        _leftClicks++;
        LeftClickCount.Text = _leftClicks.ToString();

        EnsureViewModelTesting();
        ViewModel?.RecordLeftClickCommand.Execute(null);

        MarkGestureTested(GestureLeftClick);

        var pos = e.GetPosition(DrawingCanvas);
        DrawClickIndicator(pos, ResolveBrush("Error", Brushes.Crimson), "L");
    }

    private void OnCanvasRightClick(object sender, MouseButtonEventArgs e)
    {
        _rightClicks++;
        RightClickCount.Text = _rightClicks.ToString();

        EnsureViewModelTesting();
        ViewModel?.RecordRightClickCommand.Execute(null);

        MarkGestureTested(GestureRightClick);

        var pos = e.GetPosition(DrawingCanvas);
        DrawClickIndicator(pos, ResolveBrush("Accent", Brushes.ForestGreen), "R");
    }

    private void OnCanvasMouseWheel(object sender, MouseWheelEventArgs e)
    {
        _scrolls++;
        ScrollCount.Text = _scrolls.ToString();

        EnsureViewModelTesting();
        ViewModel?.RecordScrollCommand.Execute(null);

        MarkGestureTested(GestureScroll);

        var pos = e.GetPosition(DrawingCanvas);
        var direction = e.Delta > 0 ? "↑" : "↓";

        var text = new TextBlock
        {
            Text = direction,
            FontSize = 24,
            FontWeight = FontWeights.Bold,
            Foreground = ResolveBrush("Success", Brushes.MediumSeaGreen)
        };

        Canvas.SetLeft(text, pos.X - 10);
        Canvas.SetTop(text, pos.Y - 15);
        while (DrawingCanvas.Children.Count >= MaxCanvasSegments)
        {
            DrawingCanvas.Children.RemoveAt(0);
        }
        DrawingCanvas.Children.Add(text);

        StartTransientTimer(TimeSpan.FromMilliseconds(500), () =>
        {
            DrawingCanvas.Children.Remove(text);
        });
    }

    private void MarkGestureTested(Border border)
    {
        border.SetResourceReference(Border.BackgroundProperty, "SuccessSubtle");
        if (border.Child is TextBlock textBlock)
        {
            textBlock.SetResourceReference(TextBlock.TextProperty, "Touchpad.TestedOk");
            textBlock.SetResourceReference(TextBlock.ForegroundProperty, "Success");
        }
    }

    private void DrawClickIndicator(Point pos, Brush brush, string label)
    {
        var ellipse = new Ellipse
        {
            Width = 30,
            Height = 30,
            Fill = brush,
            Stroke = ResolveBrush("CardBackground", Brushes.Black),
            StrokeThickness = 2
        };

        Canvas.SetLeft(ellipse, pos.X - 15);
        Canvas.SetTop(ellipse, pos.Y - 15);

        var text = new TextBlock
        {
            Text = label,
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            Foreground = ResolveBrush("TextOnAccent", Brushes.White)
        };

        Canvas.SetLeft(text, pos.X - 5);
        Canvas.SetTop(text, pos.Y - 10);

        while (DrawingCanvas.Children.Count >= MaxCanvasSegments - 1)
        {
            DrawingCanvas.Children.RemoveAt(0);
        }
        DrawingCanvas.Children.Add(ellipse);
        DrawingCanvas.Children.Add(text);

        StartTransientTimer(TimeSpan.FromSeconds(2), () =>
        {
            DrawingCanvas.Children.Remove(ellipse);
            DrawingCanvas.Children.Remove(text);
        });
    }

    private void StartTransientTimer(TimeSpan interval, Action onElapsed)
    {
        var timer = new DispatcherTimer { Interval = interval };
        _activeTimers.Add(timer);
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            _activeTimers.Remove(timer);
            onElapsed();
        };
        timer.Start();
    }

    private void OnClearCanvas(object sender, RoutedEventArgs e)
    {
        DrawingCanvas.Children.Clear();
        _lastPoint = null;
        ViewModel?.ClearTouchPointsCommand.Execute(null);
    }

    private void OnResetAll(object sender, RoutedEventArgs e)
    {
        DrawingCanvas.Children.Clear();
        _lastPoint = null;
        _leftClicks = 0;
        _rightClicks = 0;
        _scrolls = 0;

        LeftClickCount.Text = "0";
        RightClickCount.Text = "0";
        ScrollCount.Text = "0";

        ResetGestureIndicator(GestureScroll);
        ResetGestureIndicator(GestureLeftClick);
        ResetGestureIndicator(GestureRightClick);

        ViewModel?.ResetTestCommand.Execute(null);
    }

    private void ResetGestureIndicator(Border border)
    {
        border.SetResourceReference(Border.BackgroundProperty, "Surface");
        if (border.Child is TextBlock textBlock)
        {
            textBlock.SetResourceReference(TextBlock.TextProperty, "Touchpad.NotTested");
            textBlock.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
        }
    }
}
