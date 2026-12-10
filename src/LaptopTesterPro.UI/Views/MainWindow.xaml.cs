using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Runtime.InteropServices;
using Microsoft.Extensions.DependencyInjection;
using LaptopTesterPro.UI.ViewModels;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.Core.Services;

namespace LaptopTesterPro.UI.Views;

public partial class MainWindow : Window
{
    private readonly ISettingsService? _settingsService;
    private readonly IQuickTestNavigationService? _quickTestNavigation;
    private readonly ILocalizationService? _localization;
    private MainViewModel? _mainVm;
    private bool _isCloseRequested;

    public MainWindow()
    {
        try
        {
            InitializeComponent();
            _mainVm = App.Services.GetRequiredService<MainViewModel>();
            DataContext = _mainVm;
            _settingsService = App.Services.GetService<ISettingsService>();
            if (_settingsService != null)
                _settingsService.SettingsChanged += SettingsService_SettingsChanged;
            _quickTestNavigation = App.Services.GetService<IQuickTestNavigationService>();
            _localization = App.Services.GetService<ILocalizationService>();
            Title = $"LaptopTester v{Services.UpdateService.CurrentVersion}";

            // Fit restored (non-maximized) size to the monitor work area
            ClampToWorkArea();
            
            // Register keyboard shortcuts
            PreviewKeyDown += MainWindow_PreviewKeyDown;
            SourceInitialized += MainWindow_SourceInitialized;
            SizeChanged += MainWindow_SizeChanged;
            DpiChanged += (_, _) => ApplyResponsiveLayout(ActualWidth, ActualHeight);
            Loaded += (_, _) =>
            {
                ApplyResponsiveLayout(ActualWidth, ActualHeight);
                UpdateMaximizeGlyph();
                UpdateMaximizeChrome();
            };
            Closed += (_, _) =>
            {
                if (_settingsService != null)
                    _settingsService.SettingsChanged -= SettingsService_SettingsChanged;
            };

            // Fade content on every navigation (UX-04) — Loaded-only animation never re-fired
            _mainVm.PropertyChanged += MainViewModel_PropertyChanged;
            ApplyResponsiveLayout(ActualWidth > 0 ? ActualWidth : Width, ActualHeight > 0 ? ActualHeight : Height);
            
            // Check if should show onboarding
            if (_settingsService?.Settings.ShowOnboarding == true)
            {
                _mainVm.StartInitialOnboarding();
            }
        }
        catch (Exception ex)
        {
            var resolver = AppDataPathResolver.Current;
            if (!resolver.IsReadOnlyMode)
            {
                var logsDir = resolver.GetLogsDirectory();
                if (!string.IsNullOrEmpty(logsDir))
                {
                    try
                    {
                        AppDataPathResolver.TryCreateDirectory(logsDir);
                        var logPath = System.IO.Path.Combine(logsDir, "crash.log");
                        var msg = $"[{DateTime.Now}] MainWindow constructor failed: {ex.Message}\n{ex.StackTrace}\n";
                        if (ex.InnerException != null)
                        {
                            msg += $"Inner: {ex.InnerException.Message}\n{ex.InnerException.StackTrace}\n";
                        }
                        msg += "\n";
                        System.IO.File.AppendAllText(logPath, msg);
                    }
                    catch
                    {
                        // Never mask the original startup exception on read-only/locked media
                    }
                }
            }
            throw;
        }
    }

    private void MainViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.CurrentView))
            PlayContentFadeIn();
        else if (e.PropertyName == nameof(MainViewModel.IsCommandPaletteOpen)
                 && _mainVm?.IsCommandPaletteOpen == true)
            FocusCommandPaletteSearch();
    }

    private void FocusCommandPaletteSearch()
    {
        Dispatcher.BeginInvoke(() =>
        {
            CommandPaletteSearchBox?.Focus();
            CommandPaletteSearchBox?.SelectAll();
        }, System.Windows.Threading.DispatcherPriority.Input);
    }

    private void PlayContentFadeIn()
    {
        if (MainContentHost == null) return;
        var anim = new DoubleAnimation
        {
            From = 0.0,
            To = 1.0,
            Duration = TimeSpan.FromMilliseconds(150),
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
        MainContentHost.BeginAnimation(UIElement.OpacityProperty, anim);
    }

    private void SettingsService_SettingsChanged(object? sender, EventArgs e)
    {
        if (!Dispatcher.HasShutdownStarted && !Dispatcher.HasShutdownFinished)
            Dispatcher.BeginInvoke(() => ApplyResponsiveLayout(ActualWidth, ActualHeight));
    }

    private void MainWindow_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        ApplyResponsiveLayout(e.NewSize.Width, e.NewSize.Height);
        UpdateMaximizeChrome();
    }

    private void ApplyResponsiveLayout(double width, double height)
    {
        var autoFit = _settingsService?.Settings.AutoFitWindow ?? true;

        var dpiScale = 1.0;
        try
        {
            var source = PresentationSource.FromVisual(this);
            if (source?.CompositionTarget != null)
                dpiScale = source.CompositionTarget.TransformToDevice.M11;
        }
        catch
        {
            /* keep 1.0 */
        }

        // P2-07: everything below works from the size the workspace really lays out at.
        var layout = UiLayoutDensity.ResolveEffectiveLayout(width, height, dpiScale, autoFit);
        if (WorkspaceScaleTransform != null)
        {
            WorkspaceScaleTransform.ScaleX = layout.AutoScale;
            WorkspaceScaleTransform.ScaleY = layout.AutoScale;
        }
        // "Display" glyph snapping blurs under a non-identity scale; use "Ideal" while scaled.
        if (WorkspaceBodyHost != null)
            TextOptions.SetTextFormattingMode(WorkspaceBodyHost,
                layout.IsScaled ? TextFormattingMode.Ideal : TextFormattingMode.Display);
        _mainVm?.SetAutoFitScale(layout.AutoScale);

        if (MainContentHost != null)
            MainContentHost.MaxWidth = autoFit ? double.PositiveInfinity : 1140.0;

        // Use icon-only navigation first, then remove the brand block on very
        // narrow effective viewports such as 720p at 150–175% Windows scaling.
        var lw = layout.LayoutWidth;
        var lh = layout.LayoutHeight;
        _mainVm?.SetViewportMode(
            compact: lw > 0 && lw < 1050,
            narrow: lw > 0 && (lw < 900 || lh < 520));

        // Spacing / type scale for 720p shops and high-res / low-DPI-scaling monitors
        UiLayoutDensity.Apply(layout, dpiScale);
    }

    /// <summary>Fit default Normal window to min(1360, 88% WorkArea) x min(840, 88% WorkArea), centered.</summary>
    private void ClampToWorkArea()
    {
        try
        {
            var work = SystemParameters.WorkArea;
            if (work.Width <= 0 || work.Height <= 0) return;

            var targetW = Math.Max(MinWidth, Math.Min(1360.0, work.Width * 0.88));
            var targetH = Math.Max(MinHeight, Math.Min(840.0, work.Height * 0.88));
            var maxW = Math.Max(MinWidth, work.Width - 16);
            var maxH = Math.Max(MinHeight, work.Height - 16);

            Width = Math.Min(targetW, maxW);
            Height = Math.Min(targetH, maxH);
            Left = work.Left + Math.Max(0, (work.Width - Width) / 2.0);
            Top = work.Top + Math.Max(0, (work.Height - Height) / 2.0);
        }
        catch
        {
            /* ignore — maximize path still uses WM_GETMINMAXINFO */
        }
    }

    private void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var mainVm = DataContext as MainViewModel;
        if (mainVm == null) return;

        // A keyboard test must receive every key, including Esc, F1-F7 and
        // Ctrl+K/Ctrl+H. The Window preview handler is earlier in WPF's input
        // route than the page, so global shortcuts must yield while capture is
        // active or the user is navigated away before the key can be tested.
        if (IsKeyboardCaptureActive(mainVm))
            return;

        // Ctrl+K / Ctrl+P always available for command palette (even if other shortcuts off)
        if (Keyboard.Modifiers == ModifierKeys.Control && (e.Key == Key.K || e.Key == Key.P))
        {
            mainVm.OpenCommandPaletteCommand.Execute(null);
            FocusCommandPaletteSearch();
            e.Handled = true;
            return;
        }

        if (mainVm.IsCommandPaletteOpen)
        {
            if (e.Key == Key.Escape)
            {
                mainVm.CloseCommandPaletteCommand.Execute(null);
                e.Handled = true;
            }
            return;
        }

        // Check if keyboard shortcuts are enabled
        if (_settingsService?.Settings.EnableKeyboardShortcuts != true) return;

        // Handle keyboard shortcuts
        switch (e.Key)
        {
            case Key.F1:
                mainVm.NavigateToCommand.Execute("Dashboard");
                e.Handled = true;
                break;
            case Key.F2:
                mainVm.NavigateToCommand.Execute("GuidedCheck");
                e.Handled = true;
                break;
            case Key.F3:
                mainVm.NavigateToCommand.Execute("HardwareHub");
                e.Handled = true;
                break;
            case Key.F4:
                mainVm.NavigateToCommand.Execute("HardwareHub");
                e.Handled = true;
                break;
            case Key.F5:
                mainVm.NavigateToCommand.Execute("Report");
                e.Handled = true;
                break;
            case Key.F6:
                mainVm.NavigateToCommand.Execute("Settings");
                e.Handled = true;
                break;
            case Key.F7:
                mainVm.NavigateToCommand.Execute("History");
                e.Handled = true;
                break;
            case Key.Escape:
                mainVm.GoBackCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.H:
                if (Keyboard.Modifiers == ModifierKeys.Control)
                {
                    mainVm.GoHomeCommand.Execute(null);
                    e.Handled = true;
                }
                break;
        }
    }

    private static bool IsKeyboardCaptureActive(MainViewModel mainVm) =>
        mainVm.CurrentPage == NavigationPages.Keyboard
        || mainVm.CurrentView is QuickTestWizardViewModel { WaitingForKeyboardTest: true };

    private void CommandPaletteBackdrop_Click(object sender, MouseButtonEventArgs e)
    {
        _mainVm?.CloseCommandPaletteCommand.Execute(null);
        e.Handled = true;
    }

    private void CommandPaletteClose_Click(object sender, RoutedEventArgs e)
    {
        _mainVm?.CloseCommandPaletteCommand.Execute(null);
        e.Handled = true;
    }

    private void OpenCommandPaletteButton_Click(object sender, RoutedEventArgs e)
    {
        _mainVm?.OpenCommandPaletteCommand.Execute(null);
        FocusCommandPaletteSearch();
    }

    private void CommandPaletteSearch_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (_mainVm == null) return;
        switch (e.Key)
        {
            case Key.Down:
                _mainVm.CommandPaletteMoveSelectionCommand.Execute("down");
                e.Handled = true;
                break;
            case Key.Up:
                _mainVm.CommandPaletteMoveSelectionCommand.Execute("up");
                e.Handled = true;
                break;
            case Key.Enter:
                _mainVm.ExecuteSelectedCommandCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.Escape:
                _mainVm.CloseCommandPaletteCommand.Execute(null);
                e.Handled = true;
                break;
        }
    }

    private void CommandPaletteList_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (_mainVm == null) return;
        if (e.Key == Key.Enter)
        {
            _mainVm.ExecuteSelectedCommandCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            _mainVm.CloseCommandPaletteCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void CommandPaletteList_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source && FindAncestor<ListBoxItem>(source) != null)
        {
            _mainVm?.ExecuteSelectedCommandCommand.Execute(null);
        }
    }

    private void CommandPaletteList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        _mainVm?.ExecuteSelectedCommandCommand.Execute(null);
    }

    private static T? FindAncestor<T>(DependencyObject? current) where T : DependencyObject
    {
        while (current != null)
        {
            if (current is T match)
                return match;
            current = VisualTreeHelper.GetParent(current);
        }
        return null;
    }

    private void SettingsButton_Click(object sender, RoutedEventArgs e)
    {
        var mainVm = DataContext as MainViewModel;
        mainVm?.NavigateToCommand.Execute("Settings");
    }

    private void StatusAttribution_Click(object sender, RoutedEventArgs e)
        => UrlHelper.OpenUrl(OfficialSources.GitHubUrl);

    private void StatusGitHub_Click(object sender, RoutedEventArgs e)
        => UrlHelper.OpenUrl(OfficialSources.GitHubUrl);

    private void StatusFacebook_Click(object sender, RoutedEventArgs e)
        => UrlHelper.OpenUrl(OfficialSources.FacebookUrl);

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed)
            return;

        if (e.OriginalSource is DependencyObject src &&
            FindAncestor<System.Windows.Controls.Primitives.ButtonBase>(src) != null)
            return;

        if (e.ClickCount == 2)
        {
            MaximizeButton_Click(sender, e);
        }
        else
        {
            try { DragMove(); }
            catch (InvalidOperationException) { /* mouse released before DragMove */ }
        }
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void MaximizeButton_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        UpdateMaximizeGlyph();
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        UpdateMaximizeGlyph();
        UpdateMaximizeChrome();
    }

    /// <summary>
    /// Computes padding for <see cref="RootGrid"/> when maximized so OS window frame overscan
    /// (for example 1936x1066 on a 1920x1040 work area) never pushes the Close button off-screen.
    /// </summary>
    public static Thickness ComputeMaximizedOverscanMargin(
        double windowWidth, double windowHeight, double workWidth, double workHeight)
    {
        if (windowWidth <= 0 || windowHeight <= 0 || workWidth <= 0 || workHeight <= 0)
            return new Thickness(0);

        double horiz = Math.Clamp((windowWidth - workWidth) / 2.0, 0.0, 12.0);
        double vert = Math.Clamp((windowHeight - workHeight) / 2.0, 0.0, 12.0);
        return new Thickness(horiz, vert, horiz, vert);
    }

    private void UpdateMaximizeChrome()
    {
        if (MainWindowChrome == null || RootGrid == null) return;

        if (WindowState == WindowState.Maximized)
        {
            MainWindowChrome.ResizeBorderThickness = new Thickness(0);

            double workW = SystemParameters.WorkArea.Width;
            double workH = SystemParameters.WorkArea.Height;
            try
            {
                var handle = new WindowInteropHelper(this).Handle;
                var monitor = handle != IntPtr.Zero ? MonitorFromWindow(handle, 2) : IntPtr.Zero;
                var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
                if (monitor != IntPtr.Zero && GetMonitorInfo(monitor, ref info))
                {
                    var source = PresentationSource.FromVisual(this);
                    double scaleX = source?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
                    double scaleY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;
                    if (scaleX > 0 && scaleY > 0)
                    {
                        workW = (info.rcWork.Right - info.rcWork.Left) / scaleX;
                        workH = (info.rcWork.Bottom - info.rcWork.Top) / scaleY;
                    }
                }
            }
            catch { /* keep SystemParameters.WorkArea fallback */ }

            RootGrid.Margin = ComputeMaximizedOverscanMargin(ActualWidth, ActualHeight, workW, workH);
        }
        else
        {
            MainWindowChrome.ResizeBorderThickness = new Thickness(5);
            RootGrid.Margin = new Thickness(0);
        }
    }

    private void UpdateMaximizeGlyph()
    {
        if (MaximizeGlyph == null || RestoreGlyph == null) return;
        var restored = WindowState == WindowState.Maximized;
        MaximizeGlyph.Visibility = restored ? Visibility.Collapsed : Visibility.Visible;
        RestoreGlyph.Visibility = restored ? Visibility.Visible : Visibility.Collapsed;
        var tip = TryFindResource(restored ? "MainWindow.RestoreTooltip" : "MainWindow.MaximizeTooltip") as string
                  ?? (restored ? "Restore" : "Maximize");
        MaximizeBtn.ToolTip = tip;
        System.Windows.Automation.AutomationProperties.SetName(MaximizeBtn, tip);
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isCloseRequested) return;
        _isCloseRequested = true;
        Close();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!e.Cancel && _quickTestNavigation?.IsInQuickTestMode == true)
        {
            var confirmed = ConfirmDialog.ShowConfirm(
                _localization?.Get("mainWindow.closeDuringTestTitle") ?? "Test in progress",
                _localization?.Get("mainWindow.closeDuringTestMessage")
                    ?? "A quick test is still in progress. Close the app and discard this progress?",
                _localization?.Get("mainWindow.closeApp") ?? "Close app",
                _localization?.Get("dialog.no") ?? "Continue testing",
                owner: this);
            if (!confirmed)
            {
                e.Cancel = true;
                _isCloseRequested = false;
                return;
            }
        }

        base.OnClosing(e);
        if (e.Cancel)
            _isCloseRequested = false;
    }

    // === Fix: WindowStyle=None + Maximized covers taskbar ===
    private void MainWindow_SourceInitialized(object? sender, EventArgs e)
    {
        var handle = new WindowInteropHelper(this).Handle;
        HwndSource.FromHwnd(handle)?.AddHook(WndProc);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int WM_GETMINMAXINFO = 0x0024;
        if (msg == WM_GETMINMAXINFO)
        {
            var mmi = Marshal.PtrToStructure<MINMAXINFO>(lParam);
            var monitor = MonitorFromWindow(hwnd, 2 /* MONITOR_DEFAULTTONEAREST */);
            if (monitor != IntPtr.Zero)
            {
                var monitorInfo = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
                if (GetMonitorInfo(monitor, ref monitorInfo))
                {
                    var work = monitorInfo.rcWork;
                    var monitor_rect = monitorInfo.rcMonitor;
                    mmi.ptMaxPosition.X = work.Left - monitor_rect.Left;
                    mmi.ptMaxPosition.Y = work.Top - monitor_rect.Top;
                    mmi.ptMaxSize.X = work.Right - work.Left;
                    mmi.ptMaxSize.Y = work.Bottom - work.Top;
                }
            }
            // handled = true skips WPF's own min/max handling, so enforce MinWidth/MinHeight here
            // too (device pixels), or the window could be dragged below 640×360 (P3-21).
            var dpi = VisualTreeHelper.GetDpi(this);
            if (MinWidth > 0)
                mmi.ptMinTrackSize.X = Math.Max(mmi.ptMinTrackSize.X, (int)Math.Ceiling(MinWidth * dpi.DpiScaleX));
            if (MinHeight > 0)
                mmi.ptMinTrackSize.Y = Math.Max(mmi.ptMinTrackSize.Y, (int)Math.Ceiling(MinHeight * dpi.DpiScaleY));
            Marshal.StructureToPtr(mmi, lParam, true);
            handled = true;
        }
        return IntPtr.Zero;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MINMAXINFO
    {
        public POINT ptReserved;
        public POINT ptMaxSize;
        public POINT ptMaxPosition;
        public POINT ptMinTrackSize;
        public POINT ptMaxTrackSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }
}
