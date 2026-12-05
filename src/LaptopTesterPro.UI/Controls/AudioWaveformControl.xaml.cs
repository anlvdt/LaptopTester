using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Collections.Generic;

namespace LaptopTesterPro.UI.Controls;

public partial class AudioWaveformControl : UserControl
{
    private readonly List<double> _samples = new();
    private const int MaxSamples = 100;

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
        SizeChanged += (_, _) => DrawWaveform();
    }

    private static void OnLevelChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AudioWaveformControl control)
        {
            control.AddSample((double)e.NewValue);
        }
    }

    private void AddSample(double level)
    {
        // Amplify the level for more dramatic visualization
        double amplifiedLevel = Math.Min(1.0, level * 3.5);
        _samples.Add(amplifiedLevel);
        if (_samples.Count > MaxSamples)
            _samples.RemoveAt(0);
        
        DrawWaveform();
    }

    private void DrawWaveform()
    {
        WaveformCanvas.Children.Clear();
        
        if (_samples.Count < 2 || WaveformCanvas.ActualWidth <= 0 || WaveformCanvas.ActualHeight <= 0)
            return;

        double canvasWidth = WaveformCanvas.ActualWidth;
        double canvasHeight = WaveformCanvas.ActualHeight;
        double centerY = canvasHeight / 2;
        double stepX = canvasWidth / (MaxSamples - 1);
        double amplitudeScale = (canvasHeight / 2) * 0.95; // Use 95% of available height

        // Create gradient brush for glow effect
        var gradientBrush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(0, 1)
        };
        gradientBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 29, 185, 84), 0));
        gradientBrush.GradientStops.Add(new GradientStop(Color.FromArgb(80, 29, 185, 84), 0.3));
        gradientBrush.GradientStops.Add(new GradientStop(Color.FromArgb(80, 29, 185, 84), 0.7));
        gradientBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 29, 185, 84), 1));

        // Build path for filled area (mirrored waveform)
        var fillGeometry = new StreamGeometry();
        using (var ctx = fillGeometry.Open())
        {
            // Start from left center
            int startIndex = MaxSamples - _samples.Count;
            double startX = startIndex * stepX;
            ctx.BeginFigure(new Point(startX, centerY), true, true);

            // Draw top wave (positive)
            for (int i = 0; i < _samples.Count; i++)
            {
                double x = (startIndex + i) * stepX;
                double amplitude = _samples[i] * amplitudeScale;
                ctx.LineTo(new Point(x, centerY - amplitude), true, true);
            }

            // Draw bottom wave (negative/mirror) - go backwards
            for (int i = _samples.Count - 1; i >= 0; i--)
            {
                double x = (startIndex + i) * stepX;
                double amplitude = _samples[i] * amplitudeScale;
                ctx.LineTo(new Point(x, centerY + amplitude), true, true);
            }
        }
        fillGeometry.Freeze();

        // Draw filled area
        var fillPath = new System.Windows.Shapes.Path
        {
            Data = fillGeometry,
            Fill = gradientBrush
        };
        WaveformCanvas.Children.Add(fillPath);

        // Draw center line (main waveform stroke)
        var lineGeometry = new StreamGeometry();
        using (var ctx = lineGeometry.Open())
        {
            int startIndex = MaxSamples - _samples.Count;
            double startX = startIndex * stepX;
            ctx.BeginFigure(new Point(startX, centerY), false, false);

            for (int i = 0; i < _samples.Count; i++)
            {
                double x = (startIndex + i) * stepX;
                double amplitude = _samples[i] * amplitudeScale;
                
                // Smooth bezier curve between points
                if (i > 0)
                {
                    double prevX = (startIndex + i - 1) * stepX;
                    double prevAmplitude = _samples[i - 1] * amplitudeScale;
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

        // Top line
        var topLine = new System.Windows.Shapes.Path
        {
            Data = lineGeometry,
            Stroke = new SolidColorBrush(Color.FromRgb(29, 185, 84)),
            StrokeThickness = 2,
            StrokeLineJoin = PenLineJoin.Round
        };
        WaveformCanvas.Children.Add(topLine);

        // Bottom line (mirrored)
        var bottomGeometry = new StreamGeometry();
        using (var ctx = bottomGeometry.Open())
        {
            int startIndex = MaxSamples - _samples.Count;
            double startX = startIndex * stepX;
            ctx.BeginFigure(new Point(startX, centerY), false, false);

            for (int i = 0; i < _samples.Count; i++)
            {
                double x = (startIndex + i) * stepX;
                double amplitude = _samples[i] * amplitudeScale;
                
                if (i > 0)
                {
                    double prevX = (startIndex + i - 1) * stepX;
                    double prevAmplitude = _samples[i - 1] * amplitudeScale;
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

        var bottomLine = new System.Windows.Shapes.Path
        {
            Data = bottomGeometry,
            Stroke = new SolidColorBrush(Color.FromRgb(29, 185, 84)),
            StrokeThickness = 2,
            StrokeLineJoin = PenLineJoin.Round
        };
        WaveformCanvas.Children.Add(bottomLine);

        // Center baseline
        var baseline = new System.Windows.Shapes.Line
        {
            X1 = 0,
            Y1 = centerY,
            X2 = canvasWidth,
            Y2 = centerY,
            Stroke = new SolidColorBrush(Color.FromArgb(60, 29, 185, 84)),
            StrokeThickness = 1,
            StrokeDashArray = new DoubleCollection { 4, 4 }
        };
        WaveformCanvas.Children.Add(baseline);
    }

    public void Clear()
    {
        _samples.Clear();
        WaveformCanvas.Children.Clear();
    }
}
