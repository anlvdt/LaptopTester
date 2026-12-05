using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace LaptopTesterPro.UI.Views;

public partial class TouchpadTestView : UserControl
{
    private readonly SolidColorBrush _trailBrush = new(Color.FromRgb(99, 102, 241));
    private readonly SolidColorBrush _leftClickBrush = new(Color.FromRgb(239, 68, 68));
    private readonly SolidColorBrush _rightClickBrush = new(Color.FromRgb(59, 130, 246));
    private readonly SolidColorBrush _scrollBrush = new(Color.FromRgb(16, 185, 129));
    private readonly SolidColorBrush _testedBrush = new(Color.FromRgb(16, 185, 129));
    
    private int _leftClicks = 0;
    private int _rightClicks = 0;
    private int _scrolls = 0;
    private Point? _lastPoint;

    public TouchpadTestView()
    {
        InitializeComponent();
    }

    private void OnCanvasMouseMove(object sender, MouseEventArgs e)
    {
        var pos = e.GetPosition(DrawingCanvas);
        
        if (_lastPoint.HasValue)
        {
            var line = new Line
            {
                X1 = _lastPoint.Value.X,
                Y1 = _lastPoint.Value.Y,
                X2 = pos.X,
                Y2 = pos.Y,
                Stroke = _trailBrush,
                StrokeThickness = 3,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };
            DrawingCanvas.Children.Add(line);
        }
        
        _lastPoint = pos;
    }

    private void OnCanvasLeftClick(object sender, MouseButtonEventArgs e)
    {
        _leftClicks++;
        LeftClickCount.Text = _leftClicks.ToString();
        
        // Mark left click gesture as tested
        GestureLeftClick.Background = _testedBrush;
        var textBlock = GestureLeftClick.Child as TextBlock;
        if (textBlock != null)
        {
            textBlock.Text = "✓ OK";
            textBlock.Foreground = Brushes.White;
        }
        
        var pos = e.GetPosition(DrawingCanvas);
        DrawClickIndicator(pos, _leftClickBrush, "L");
    }

    private void OnCanvasRightClick(object sender, MouseButtonEventArgs e)
    {
        _rightClicks++;
        RightClickCount.Text = _rightClicks.ToString();
        
        // Mark right click gesture as tested
        GestureRightClick.Background = _testedBrush;
        var textBlock = GestureRightClick.Child as TextBlock;
        if (textBlock != null)
        {
            textBlock.Text = "✓ OK";
            textBlock.Foreground = Brushes.White;
        }
        
        var pos = e.GetPosition(DrawingCanvas);
        DrawClickIndicator(pos, _rightClickBrush, "R");
    }

    private void OnCanvasMouseWheel(object sender, MouseWheelEventArgs e)
    {
        _scrolls++;
        ScrollCount.Text = _scrolls.ToString();
        
        // Mark scroll gesture as tested
        GestureScroll.Background = _testedBrush;
        var textBlock = GestureScroll.Child as TextBlock;
        if (textBlock != null)
        {
            textBlock.Text = "✓ OK";
            textBlock.Foreground = Brushes.White;
        }
        
        // Draw scroll indicator
        var pos = e.GetPosition(DrawingCanvas);
        var direction = e.Delta > 0 ? "↑" : "↓";
        
        var text = new TextBlock
        {
            Text = direction,
            FontSize = 24,
            FontWeight = FontWeights.Bold,
            Foreground = _scrollBrush
        };
        
        Canvas.SetLeft(text, pos.X - 10);
        Canvas.SetTop(text, pos.Y - 15);
        DrawingCanvas.Children.Add(text);
        
        // Remove after delay
        var timer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(500)
        };
        timer.Tick += (s, args) =>
        {
            DrawingCanvas.Children.Remove(text);
            timer.Stop();
        };
        timer.Start();
    }

    private void DrawClickIndicator(Point pos, SolidColorBrush brush, string label)
    {
        var ellipse = new Ellipse
        {
            Width = 30,
            Height = 30,
            Fill = brush,
            Stroke = new SolidColorBrush(Color.FromRgb(30, 30, 46)),
            StrokeThickness = 2
        };
        
        Canvas.SetLeft(ellipse, pos.X - 15);
        Canvas.SetTop(ellipse, pos.Y - 15);
        DrawingCanvas.Children.Add(ellipse);
        
        var text = new TextBlock
        {
            Text = label,
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            Foreground = Brushes.White
        };
        
        Canvas.SetLeft(text, pos.X - 5);
        Canvas.SetTop(text, pos.Y - 10);
        DrawingCanvas.Children.Add(text);
        
        // Remove after delay
        var timer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(2)
        };
        timer.Tick += (s, args) =>
        {
            DrawingCanvas.Children.Remove(ellipse);
            DrawingCanvas.Children.Remove(text);
            timer.Stop();
        };
        timer.Start();
    }

    private void OnClearCanvas(object sender, RoutedEventArgs e)
    {
        DrawingCanvas.Children.Clear();
        _lastPoint = null;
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
        
        // Reset gesture indicators
        ResetGestureIndicator(GestureScroll);
        ResetGestureIndicator(GestureLeftClick);
        ResetGestureIndicator(GestureRightClick);
    }

    private void ResetGestureIndicator(Border border)
    {
        border.Background = new SolidColorBrush(Color.FromRgb(45, 45, 68));
        var textBlock = border.Child as TextBlock;
        if (textBlock != null)
        {
            textBlock.Text = "Not tested";
            textBlock.ClearValue(ForegroundProperty);
        }
    }
}
