using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LaptopTesterPro.UI.Controls;

public partial class AudioWaveformControl : UserControl
{
    private const int MaxSamples = 100;

    private static readonly LinearGradientBrush FillBrush = CreateFrozenFillBrush();
    private static readonly SolidColorBrush WaveStrokeBrush = CreateFrozenBrush(Color.FromRgb(29, 185, 84));
    private static readonly SolidColorBrush BaselineStrokeBrush = CreateFrozenBrush(Color.FromArgb(60, 29, 185, 84));
    private static readonly DoubleCollection BaselineDashArray = CreateFrozenDashArray();

    private readonly double[] _samples = new double[MaxSamples];
    private int _head;
    private int _count;

    private readonly System.Windows.Shapes.Path _fillPath;
    private readonly System.Windows.Shapes.Path _topLine;
    private readonly System.Windows.Shapes.Path _bottomLine;
    private readonly System.Windows.Shapes.Line _baseline;

    public static readonly DependencyProperty LevelProperty =
        DependencyProperty.Register(nameof(Level), typeof(double), typeof(AudioWaveformControl),
            new PropertyMetadata(0.0, OnLevelChanged));

    public double Level
    {
        get => (double)GetValue(LevelProperty);
        set => SetValue(LevelProperty, value);
    }

    public AudioWaveformControl()
    {
        InitializeComponent();

        _fillPath = new System.Windows.Shapes.Path
        {
            Fill = FillBrush
        };
        _topLine = new System.Windows.Shapes.Path
        {
            Stroke = WaveStrokeBrush,
            StrokeThickness = 2,
            StrokeLineJoin = PenLineJoin.Round
        };
        _bottomLine = new System.Windows.Shapes.Path
        {
            Stroke = WaveStrokeBrush,
            StrokeThickness = 2,
            StrokeLineJoin = PenLineJoin.Round
        };
        _baseline = new System.Windows.Shapes.Line
        {
            X1 = 0,
            Stroke = BaselineStrokeBrush,
            StrokeThickness = 1,
            StrokeDashArray = BaselineDashArray,
            Visibility = Visibility.Collapsed
        };

        WaveformCanvas.Children.Add(_fillPath);
        WaveformCanvas.Children.Add(_topLine);
        WaveformCanvas.Children.Add(_bottomLine);
        WaveformCanvas.Children.Add(_baseline);

        SizeChanged += (_, _) => DrawWaveform();
    }

    private static LinearGradientBrush CreateFrozenFillBrush()
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(0, 1)
        };
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 29, 185, 84), 0));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(80, 29, 185, 84), 0.3));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(80, 29, 185, 84), 0.7));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 29, 185, 84), 1));
        brush.Freeze();
        return brush;
    }

    private static SolidColorBrush CreateFrozenBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static DoubleCollection CreateFrozenDashArray()
    {
        var dashes = new DoubleCollection { 4, 4 };
        dashes.Freeze();
        return dashes;
    }

    private static void OnLevelChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AudioWaveformControl control)
        {
            control.AddSample((double)e.NewValue);
        }
    }

    private double GetSample(int index) => _samples[(_head + index) % MaxSamples];

    private void AddSample(double level)
    {
        // Amplify the level for more dramatic visualization
        double amplifiedLevel = Math.Min(1.0, level * 3.5);
        if (_count < MaxSamples)
        {
            _samples[(_head + _count) % MaxSamples] = amplifiedLevel;
            _count++;
        }
        else
        {
            _samples[_head] = amplifiedLevel;
            _head = (_head + 1) % MaxSamples;
        }

        DrawWaveform();
    }

    private void DrawWaveform()
    {
        if (_count < 2 || WaveformCanvas.ActualWidth <= 0 || WaveformCanvas.ActualHeight <= 0)
        {
            _fillPath.Data = null;
            _topLine.Data = null;
            _bottomLine.Data = null;
            _baseline.Visibility = Visibility.Collapsed;
            return;
        }

        double canvasWidth = WaveformCanvas.ActualWidth;
        double canvasHeight = WaveformCanvas.ActualHeight;
        double centerY = canvasHeight / 2;
        double stepX = canvasWidth / (MaxSamples - 1);
        double amplitudeScale = (canvasHeight / 2) * 0.95; // Use 95% of available height
        int startIndex = MaxSamples - _count;
        double startX = startIndex * stepX;

        // Build path for filled area (mirrored waveform)
        var fillGeometry = new StreamGeometry();
        using (var ctx = fillGeometry.Open())
        {
            ctx.BeginFigure(new Point(startX, centerY), true, true);

            // Draw top wave (positive)
            for (int i = 0; i < _count; i++)
            {
                double x = (startIndex + i) * stepX;
                double amplitude = GetSample(i) * amplitudeScale;
                ctx.LineTo(new Point(x, centerY - amplitude), true, true);
            }

            // Draw bottom wave (negative/mirror) - go backwards
            for (int i = _count - 1; i >= 0; i--)
            {
                double x = (startIndex + i) * stepX;
                double amplitude = GetSample(i) * amplitudeScale;
                ctx.LineTo(new Point(x, centerY + amplitude), true, true);
            }
        }
        fillGeometry.Freeze();
        _fillPath.Data = fillGeometry;

        // Top line (main waveform stroke)
        var lineGeometry = new StreamGeometry();
        using (var ctx = lineGeometry.Open())
        {
            ctx.BeginFigure(new Point(startX, centerY), false, false);

            for (int i = 0; i < _count; i++)
            {
                double x = (startIndex + i) * stepX;
                double amplitude = GetSample(i) * amplitudeScale;

                if (i > 0)
                {
                    double prevX = (startIndex + i - 1) * stepX;
                    double prevAmplitude = GetSample(i - 1) * amplitudeScale;
                    double midX = (prevX + x) / 2;

                    ctx.BezierTo(
                        new Point(midX, centerY - prevAmplitude),
                        new Point(midX, centerY - amplitude),
                        new Point(x, centerY - amplitude),
                        true, true);
                }
                else
                {
                    ctx.LineTo(new Point(x, centerY - amplitude), true, true);
                }
            }
        }
        lineGeometry.Freeze();
        _topLine.Data = lineGeometry;

        // Bottom line (mirrored)
        var bottomGeometry = new StreamGeometry();
        using (var ctx = bottomGeometry.Open())
        {
            ctx.BeginFigure(new Point(startX, centerY), false, false);

            for (int i = 0; i < _count; i++)
            {
                double x = (startIndex + i) * stepX;
                double amplitude = GetSample(i) * amplitudeScale;

                if (i > 0)
                {
                    double prevX = (startIndex + i - 1) * stepX;
                    double prevAmplitude = GetSample(i - 1) * amplitudeScale;
                    double midX = (prevX + x) / 2;

                    ctx.BezierTo(
                        new Point(midX, centerY + prevAmplitude),
                        new Point(midX, centerY + amplitude),
                        new Point(x, centerY + amplitude),
                        true, true);
                }
                else
                {
                    ctx.LineTo(new Point(x, centerY + amplitude), true, true);
                }
            }
        }
        bottomGeometry.Freeze();
        _bottomLine.Data = bottomGeometry;

        // Center baseline
        _baseline.Y1 = centerY;
        _baseline.X2 = canvasWidth;
        _baseline.Y2 = centerY;
        _baseline.Visibility = Visibility.Visible;
    }

    public void Clear()
    {
        _head = 0;
        _count = 0;
        _fillPath.Data = null;
        _topLine.Data = null;
        _bottomLine.Data = null;
        _baseline.Visibility = Visibility.Collapsed;
    }
}
