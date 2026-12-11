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
    private bool _isClampingMaximizedBounds;
    private string? _lastMaximizeDiag;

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
    private void ClampToWorkArea(IntPtr hwnd = default)
    {
        try
        {
            var work = SystemParameters.WorkArea;
            if (hwnd != IntPtr.Zero)
            {
                var monitor = MonitorFromWindow(hwnd, 2);
                var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
                if (monitor != IntPtr.Zero && GetMonitorInfo(monitor, ref info))
                {
                    var effective = GetEffectiveWorkArea(info, out _);
                    var source = PresentationSource.FromVisual(this);
                    var scaleX = source?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
                    var scaleY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;
                    if (scaleX > 0 && scaleY > 0)
                    {
                        work = new Rect(
                            effective.Left / scaleX,
                            effective.Top / scaleY,
                            (effective.Right - effective.Left) / scaleX,
                            (effective.Bottom - effective.Top) / scaleY);
                    }
                }
            }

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
                    var effectiveWork = GetEffectiveWorkArea(info, out var diag);
                    var source = PresentationSource.FromVisual(this);
                    double scaleX = source?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
                    double scaleY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;
                    if (scaleX > 0 && scaleY > 0)
                    {
                        workW = (effectiveWork.Right - effectiveWork.Left) / scaleX;
                        workH = (effectiveWork.Bottom - effectiveWork.Top) / scaleY;
                    }

                    if (handle != IntPtr.Zero && GetWindowRect(handle, out var actualRect))
                    {
                        var diagKey = $"{diag}|act=({actualRect.Left},{actualRect.Top},{actualRect.Right},{actualRect.Bottom})";
                        if (!string.Equals(_lastMaximizeDiag, diagKey, StringComparison.Ordinal))
                        {
                            _lastMaximizeDiag = diagKey;
                            Serilog.Log.Information("[Window] Maximize {DiagKey}", diagKey);
                        }

                        var protrudes = actualRect.Bottom > effectiveWork.Bottom
                                        || actualRect.Top < effectiveWork.Top
                                        || actualRect.Left < effectiveWork.Left
                                        || actualRect.Right > effectiveWork.Right;
                        if (protrudes && !_isClampingMaximizedBounds)
                        {
                            _isClampingMaximizedBounds = true;
                            try
                            {
                                const uint SWP_NOZORDER = 0x0004;
                                const uint SWP_NOACTIVATE = 0x0010;
                                const uint SWP_ASYNCWINDOWPOS = 0x4000;
                                SetWindowPos(
                                    handle,
                                    IntPtr.Zero,
                                    effectiveWork.Left,
                                    effectiveWork.Top,
                                    effectiveWork.Right - effectiveWork.Left,
                                    effectiveWork.Bottom - effectiveWork.Top,
                                    SWP_NOZORDER | SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS);
                            }
                            finally
                            {
                                _isClampingMaximizedBounds = false;
                            }
                        }
                    }
                }
            }
            catch { /* keep SystemParameters.WorkArea fallback */ }

            RootGrid.Margin = ComputeMaximizedOverscanMargin(ActualWidth, ActualHeight, workW, workH);
        }
        else
        {
            _lastMaximizeDiag = null;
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
        if (WindowState == WindowState.Normal)
            ClampToWorkArea(handle);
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
                    var work = GetEffectiveWorkArea(monitorInfo, out _);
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

    public readonly record struct PixelRect(int Left, int Top, int Right, int Bottom);

    /// <summary>
    /// Computes the effective usable monitor work area in physical pixels by clamping <paramref name="workRect"/>
    /// inside <paramref name="monitorRect"/> and subtracting a visible taskbar docked to any edge.
    /// If <paramref name="isTaskbarAutoHide"/> is true, only skips clamping when the taskbar is actually hidden
    /// (thickness overlap &lt; 12 px) so bogus ABM_GETSTATE auto-hide flags on WinPE never cause overlap.
    /// </summary>
    public static PixelRect ComputeEffectiveWorkArea(
        PixelRect monitorRect,
        PixelRect workRect,
        PixelRect? taskbarRect,
        bool isTaskbarAutoHide)
    {
        var left = Math.Max(monitorRect.Left, workRect.Left);
        var top = Math.Max(monitorRect.Top, workRect.Top);
        var right = Math.Min(monitorRect.Right, workRect.Right);
        var bottom = Math.Min(monitorRect.Bottom, workRect.Bottom);

        if (taskbarRect is { } tb)
        {
            var monW = monitorRect.Right - monitorRect.Left;
            var monH = monitorRect.Bottom - monitorRect.Top;
            var tbW = tb.Right - tb.Left;
            var tbH = tb.Bottom - tb.Top;
            var overlapW = Math.Min(monitorRect.Right, tb.Right) - Math.Max(monitorRect.Left, tb.Left);
            var overlapH = Math.Min(monitorRect.Bottom, tb.Bottom) - Math.Max(monitorRect.Top, tb.Top);

            if (tbW > 0 && tbH > 0 && monW > 0 && monH > 0 && overlapW > 0 && overlapH > 0)
            {
                const int edgeTolerance = 4;
                const int minVisibleThicknessPx = 12;

                var isBottom = tb.Bottom >= monitorRect.Bottom - edgeTolerance && tbH < monH / 2 && overlapW >= monW / 2;
                var isTop = tb.Top <= monitorRect.Top + edgeTolerance && tbH < monH / 2 && overlapW >= monW / 2;
                var isLeft = tb.Left <= monitorRect.Left + edgeTolerance && tbW < monW / 2 && overlapH >= monH / 2;
                var isRight = tb.Right >= monitorRect.Right - edgeTolerance && tbW < monW / 2 && overlapH >= monH / 2;

                if (isBottom && (!isTaskbarAutoHide || overlapH >= minVisibleThicknessPx))
                    bottom = Math.Min(bottom, tb.Top);
                else if (isTop && (!isTaskbarAutoHide || overlapH >= minVisibleThicknessPx))
                    top = Math.Max(top, tb.Bottom);
                else if (isLeft && (!isTaskbarAutoHide || overlapW >= minVisibleThicknessPx))
                    left = Math.Max(left, tb.Right);
                else if (isRight && (!isTaskbarAutoHide || overlapW >= minVisibleThicknessPx))
                    right = Math.Min(right, tb.Left);
            }
        }

        if (right <= left || bottom <= top)
            return workRect;

        return new PixelRect(left, top, right, bottom);
    }

    private static PixelRect GetEffectiveWorkArea(MONITORINFO monitorInfo, out string diagnosticSummary)
    {
        var monitorRect = new PixelRect(
            monitorInfo.rcMonitor.Left, monitorInfo.rcMonitor.Top,
            monitorInfo.rcMonitor.Right, monitorInfo.rcMonitor.Bottom);
        var effective = new PixelRect(
            monitorInfo.rcWork.Left, monitorInfo.rcWork.Top,
            monitorInfo.rcWork.Right, monitorInfo.rcWork.Bottom);

        var isAutoHide = false;
        var abmDiag = "none";
        try
        {
            const uint ABM_GETSTATE = 0x00000004;
            const uint ABM_GETTASKBARPOS = 0x00000005;
            const int ABS_AUTOHIDE = 0x00000001;

            var abd = new APPBARDATA { cbSize = Marshal.SizeOf<APPBARDATA>() };
            var state = (int)SHAppBarMessage(ABM_GETSTATE, ref abd);
            isAutoHide = (state & ABS_AUTOHIDE) != 0;

            var posData = new APPBARDATA { cbSize = Marshal.SizeOf<APPBARDATA>() };
            if (SHAppBarMessage(ABM_GETTASKBARPOS, ref posData) != IntPtr.Zero)
            {
                var abmRect = new PixelRect(posData.rc.Left, posData.rc.Top, posData.rc.Right, posData.rc.Bottom);
                effective = ComputeEffectiveWorkArea(monitorRect, effective, abmRect, isAutoHide);
                abmDiag = $"({abmRect.Left},{abmRect.Top},{abmRect.Right},{abmRect.Bottom})";
            }
        }
        catch
        {
            /* shell appbar query unavailable */
        }

        var trayHits = new List<string>();
        try
        {
            void ApplyWindowRects(IntPtr trayHwnd, string tag)
            {
                if (trayHwnd == IntPtr.Zero || !IsWindowVisible(trayHwnd))
                    return;

                if (GetWindowRect(trayHwnd, out var wRect))
                {
                    var pr = new PixelRect(wRect.Left, wRect.Top, wRect.Right, wRect.Bottom);
                    effective = ComputeEffectiveWorkArea(monitorRect, effective, pr, isAutoHide);
                    trayHits.Add($"{tag}:({pr.Left},{pr.Top},{pr.Right},{pr.Bottom})");
                }

                if (TryGetDwmExtendedBounds(trayHwnd, out var dwmRect))
                {
                    effective = ComputeEffectiveWorkArea(monitorRect, effective, dwmRect, isAutoHide);
                }
            }

            ApplyWindowRects(FindWindow("Shell_TrayWnd", null), "Shell_TrayWnd");

            var secondaryTray = IntPtr.Zero;
            while ((secondaryTray = FindWindowEx(IntPtr.Zero, secondaryTray, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero)
                ApplyWindowRects(secondaryTray, "SecondaryTray");

            // Fallback for custom WinPE shells (WinXShell/PE taskbar): scan visible uncloaked WS_EX_TOPMOST edge bars.
            var ownPid = (uint)Environment.ProcessId;
            var monW = monitorRect.Right - monitorRect.Left;
            var monH = monitorRect.Bottom - monitorRect.Top;
            EnumWindows((wnd, _) =>
            {
                if (!IsWindowVisible(wnd) || IsWindowCloaked(wnd))
                    return true;

                GetWindowThreadProcessId(wnd, out var pid);
                if (pid == 0 || pid == ownPid)
                    return true;

                const int GWL_EXSTYLE = -20;
                const int WS_EX_TOPMOST = 0x00000008;
                const int WS_EX_TRANSPARENT = 0x00000020;
                var exStyle = GetWindowLong(wnd, GWL_EXSTYLE);
                if ((exStyle & WS_EX_TOPMOST) == 0 || (exStyle & WS_EX_TRANSPARENT) != 0)
                    return true;

                if (!GetWindowRect(wnd, out var r))
                    return true;

                var pr = TryGetDwmExtendedBounds(wnd, out var dpr) ? dpr : new PixelRect(r.Left, r.Top, r.Right, r.Bottom);
                var w = pr.Right - pr.Left;
                var h = pr.Bottom - pr.Top;
                var overlapW = Math.Min(monitorRect.Right, pr.Right) - Math.Max(monitorRect.Left, pr.Left);
                var overlapH = Math.Min(monitorRect.Bottom, pr.Bottom) - Math.Max(monitorRect.Top, pr.Top);

                var horizBar = h >= 16 && h <= monH / 4 && overlapW >= (int)(monW * 0.65)
                               && (pr.Bottom >= monitorRect.Bottom - 4 || pr.Top <= monitorRect.Top + 4);
                var vertBar = w >= 16 && w <= monW / 4 && overlapH >= (int)(monH * 0.65)
                              && (pr.Left <= monitorRect.Left + 4 || pr.Right >= monitorRect.Right - 4);

                if (horizBar || vertBar)
                {
                    effective = ComputeEffectiveWorkArea(monitorRect, effective, pr, isAutoHide);
                    trayHits.Add($"TopEdge:({pr.Left},{pr.Top},{pr.Right},{pr.Bottom})");
                }
                return true;
            }, IntPtr.Zero);
        }
        catch
        {
            /* fallback to collected bounds */
        }

        diagnosticSummary =
            $"mon=({monitorRect.Left},{monitorRect.Top},{monitorRect.Right},{monitorRect.Bottom}) " +
            $"rcWork=({monitorInfo.rcWork.Left},{monitorInfo.rcWork.Top},{monitorInfo.rcWork.Right},{monitorInfo.rcWork.Bottom}) " +
            $"autoHide={isAutoHide} abm={abmDiag} bars=[{string.Join(";", trayHits)}] " +
            $"eff=({effective.Left},{effective.Top},{effective.Right},{effective.Bottom})";
        return effective;
    }

    private static bool TryGetDwmExtendedBounds(IntPtr hwnd, out PixelRect rect)
    {
        rect = default;
        try
        {
            const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;
            if (DwmGetWindowAttribute(hwnd, DWMWA_EXTENDED_FRAME_BOUNDS, out RECT r, Marshal.SizeOf<RECT>()) == 0
                && r.Right > r.Left && r.Bottom > r.Top)
            {
                rect = new PixelRect(r.Left, r.Top, r.Right, r.Bottom);
                return true;
            }
        }
        catch { /* dwmapi unavailable */ }
        return false;
    }

    private static bool IsWindowCloaked(IntPtr hwnd)
    {
        try
        {
            const int DWMWA_CLOAKED = 14;
            if (DwmGetWindowAttribute(hwnd, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0)
                return cloaked != 0;
        }
        catch { /* dwmapi unavailable */ }
        return false;
    }

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string? lpClassName, string? lpWindowName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string? lpszClass, string? lpszWindow);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out RECT pvAttribute, int cbAttribute);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);

    [DllImport("shell32.dll")]
    private static extern IntPtr SHAppBarMessage(uint dwMessage, ref APPBARDATA pData);

    [StructLayout(LayoutKind.Sequential)]
    private struct APPBARDATA
    {
        public int cbSize;
        public IntPtr hWnd;
        public uint uCallbackMessage;
        public uint uEdge;
        public RECT rc;
        public IntPtr lParam;
    }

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
