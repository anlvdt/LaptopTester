using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace LaptopTesterPro.UI.Controls;

/// <summary>
/// Shared test-screen state banner (P3 kit): Loading, Empty, Warning, Error, Success.
/// </summary>
public partial class TestStateBanner : UserControl
{
    public TestStateBanner()
    {
        InitializeComponent();
        Loaded += (_, _) => ApplyKind();
    }

    public static readonly DependencyProperty KindProperty =
        DependencyProperty.Register(nameof(Kind), typeof(string), typeof(TestStateBanner),
            new PropertyMetadata("Empty", (_, __) => { /* reapplied via Coerce */ }));

    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(nameof(Title), typeof(string), typeof(TestStateBanner), new PropertyMetadata(""));

    public static readonly DependencyProperty MessageProperty =
        DependencyProperty.Register(nameof(Message), typeof(string), typeof(TestStateBanner), new PropertyMetadata(""));

    public static readonly DependencyProperty ActionLabelProperty =
        DependencyProperty.Register(nameof(ActionLabel), typeof(string), typeof(TestStateBanner), new PropertyMetadata(""));

    public static readonly DependencyProperty ActionCommandProperty =
        DependencyProperty.Register(nameof(ActionCommand), typeof(ICommand), typeof(TestStateBanner));

    public static readonly DependencyProperty ShowActionProperty =
        DependencyProperty.Register(nameof(ShowAction), typeof(bool), typeof(TestStateBanner), new PropertyMetadata(false));

    public static readonly DependencyProperty IsLoadingProperty =
        DependencyProperty.Register(nameof(IsLoading), typeof(bool), typeof(TestStateBanner), new PropertyMetadata(false));

    public static readonly DependencyProperty IconGlyphProperty =
        DependencyProperty.Register(nameof(IconGlyph), typeof(string), typeof(TestStateBanner), new PropertyMetadata("\uE946"));

    public static readonly DependencyProperty IconBackgroundProperty =
        DependencyProperty.Register(nameof(IconBackground), typeof(Brush), typeof(TestStateBanner));

    public static readonly DependencyProperty IconForegroundProperty =
        DependencyProperty.Register(nameof(IconForeground), typeof(Brush), typeof(TestStateBanner));

    /// <summary>Loading | Empty | Warning | Error | Success</summary>
    public string Kind
    {
        get => (string)GetValue(KindProperty);
        set { SetValue(KindProperty, value); ApplyKind(); }
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string Message
    {
        get => (string)GetValue(MessageProperty);
        set => SetValue(MessageProperty, value);
    }

    public string ActionLabel
    {
        get => (string)GetValue(ActionLabelProperty);
        set => SetValue(ActionLabelProperty, value);
    }

    public ICommand? ActionCommand
    {
        get => (ICommand?)GetValue(ActionCommandProperty);
        set => SetValue(ActionCommandProperty, value);
    }

    public bool ShowAction
    {
        get => (bool)GetValue(ShowActionProperty);
        set => SetValue(ShowActionProperty, value);
    }

    public bool IsLoading
    {
        get => (bool)GetValue(IsLoadingProperty);
        set => SetValue(IsLoadingProperty, value);
    }

    public string IconGlyph
    {
        get => (string)GetValue(IconGlyphProperty);
        set => SetValue(IconGlyphProperty, value);
    }

    public Brush? IconBackground
    {
        get => (Brush?)GetValue(IconBackgroundProperty);
        set => SetValue(IconBackgroundProperty, value);
    }

    public Brush? IconForeground
    {
        get => (Brush?)GetValue(IconForegroundProperty);
        set => SetValue(IconForegroundProperty, value);
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == KindProperty)
            ApplyKind();
    }

    private void ApplyKind()
    {
        var app = Application.Current;
        Brush Brush(string key) =>
            app?.TryFindResource(key) as Brush
            ?? Brushes.Gray;

        switch ((Kind ?? "Empty").Trim().ToLowerInvariant())
        {
            case "loading":
                IsLoading = true;
                IconGlyph = "\uE895";
                IconBackground = Brush("AccentSubtle");
                IconForeground = Brush("AccentLight");
                break;
            case "error":
                IsLoading = false;
                IconGlyph = "\uE783";
                IconBackground = Brush("ErrorSubtle");
                IconForeground = Brush("ErrorOnSubtle");
                break;
            case "warning":
                IsLoading = false;
                IconGlyph = "\uE7BA";
                IconBackground = Brush("WarningSubtle");
                IconForeground = Brush("Warning");
                break;
            case "success":
                IsLoading = false;
                IconGlyph = "\uE73E";
                IconBackground = Brush("SuccessSubtle");
                IconForeground = Brush("Success");
                break;
            default: // Empty
                IsLoading = false;
                IconGlyph = "\uE946";
                IconBackground = Brush("Surface");
                IconForeground = Brush("TextMuted");
                break;
        }
    }
}
