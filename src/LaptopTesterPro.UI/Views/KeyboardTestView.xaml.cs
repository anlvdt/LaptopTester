using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Interop;
using LaptopTesterPro.Core.Services;
using Microsoft.Extensions.DependencyInjection;

namespace LaptopTesterPro.UI.Views;

/// <summary>
/// Keyboard test view following the standard professional keyboard tester pattern:
///   - Untested: default/dark background (CardBackground)
///   - Pressing: accent color while key is physically held down
///   - Tested:   green (Success) after key is released — persists permanently
///   
/// API-DRIVEN ARCHITECTURE:
///   This view subscribes to IKeyboardTestService events (triggered by Global Hook).
///   This ensures the visual feedback works REGARDLESS of where focus is (even if modal loses focus).
/// </summary>
public partial class KeyboardTestView : UserControl
{
    private readonly HashSet<string> _testedKeys = new();    // Keys that have been pressed & released at least once
    private readonly HashSet<string> _heldKeyNames = new();  // Keys currently physically held down
    private Brush _testedBrush = Brushes.Transparent;        // Green — after release
    private Brush _pressingBrush = Brushes.Transparent;      // Accent — while held
    private Brush _untestedBrush = Brushes.Transparent;      // Dark — never pressed
    private readonly Dictionary<string, Border> _keyBorderCache = new(); // Cache FindName results for performance
    
    private readonly IKeyboardTestService? _keyboardService;

    public KeyboardTestView()
    {
        InitializeComponent();
        UpdateBrushes();
        
        // Resolve service for API-driven events 
        // Note: This assumes App.Services is built. If null, it will crash or remain null.
        if (App.Services != null)
        {
            _keyboardService = App.Services.GetService<IKeyboardTestService>()!;
        }
        else
        {
            System.Diagnostics.Debug.WriteLine("[KeyboardTestView] App.Services is NULL.");
        }
        
        this.Loaded += OnLoaded;
        this.Unloaded += OnUnloaded;
    }

    private void UpdateBrushes()
    {
        _testedBrush = Application.Current.TryFindResource("Success") as Brush ?? new SolidColorBrush(Color.FromRgb(16, 185, 129));
        _pressingBrush = Application.Current.TryFindResource("Accent") as Brush ?? new SolidColorBrush(Color.FromRgb(99, 102, 241));
        _untestedBrush = Application.Current.TryFindResource("CardBackground") as Brush ?? new SolidColorBrush(Color.FromRgb(45, 45, 68));
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Use WPF Native Message Loop to capture keys reliably when app is focused
        ComponentDispatcher.ThreadFilterMessage += ComponentDispatcher_ThreadFilterMessage;
        
        // Auto-start the keyboard service monitoring so metrics (N-Key rollover, 
        // response time, bounce detection) actually track key presses via global hook
        // Auto-start the ViewModel test (populates report metrics via KeyTested events)
        if (DataContext is ViewModels.KeyboardTestViewModel vm && !vm.IsTesting)
        {
            vm.StartTestCommand.Execute(null);
        }
        
        // CRITICAL: Stop global hook to prevent double-counting (we rely on ComponentDispatcher)
        _keyboardService?.StopMonitoring();
        
        // Subscribe to scroll events to reapply tested key colors 
        // (WPF may reset Border.Background from StaticResource when scrolling out of view)
        var scrollViewer = FindScrollViewer(this);
        if (scrollViewer != null)
        {
            scrollViewer.ScrollChanged += OnScrollChanged;
        }
        
        // Focus is less critical now due to global hook, but good for UX
        Focus();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        ComponentDispatcher.ThreadFilterMessage -= ComponentDispatcher_ThreadFilterMessage;
        _keyboardService?.StopMonitoring();
        
        var scrollViewer = FindScrollViewer(this);
        if (scrollViewer != null)
        {
            scrollViewer.ScrollChanged -= OnScrollChanged;
        }
        
        // Stop the ViewModel test if still running
        if (DataContext is ViewModels.KeyboardTestViewModel vm && vm.IsTesting)
        {
            vm.StopTestCommand.Execute(null);
        }
    }

    /// <summary>
    /// When the user scrolls, WPF may re-render Borders from their StaticResource default,
    /// losing the imperative Background we set. Reapply green to all tested keys.
    /// </summary>
    private void OnScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        ReapplyTestedKeyColors();
    }

    private void ReapplyTestedKeyColors()
    {
        foreach (var keyName in _testedKeys)
        {
            var border = GetCachedBorder(keyName);
            if (border != null && !_heldKeyNames.Contains(keyName))
            {
                border.Background = _testedBrush;
            }
        }
    }

    private static ScrollViewer? FindScrollViewer(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is ScrollViewer sv) return sv;
            var found = FindScrollViewer(child);
            if (found != null) return found;
        }
        return null;
    }

    private void ComponentDispatcher_ThreadFilterMessage(ref MSG msg, ref bool handled)
    {
        // ComponentDispatcher is thread-wide. If WPF delays (or misses) the
        // Unloaded notification while swapping the ContentControl, this view's
        // handler can otherwise keep swallowing F1-F7/Esc after navigation.
        // Never capture input unless the keyboard surface is actually active.
        if (!IsLoaded || !IsVisible)
            return;

        const int WM_KEYDOWN = 0x0100;
        const int WM_KEYUP = 0x0101;
        const int WM_SYSKEYDOWN = 0x0104;
        const int WM_SYSKEYUP = 0x0105;

        // Let the command palette own its input. Capturing these messages here
        // previously swallowed search text and counted its closing Enter key.
        if (Application.Current?.MainWindow?.DataContext is ViewModels.MainViewModel
            { IsCommandPaletteOpen: true })
            return;

        if (msg.message == WM_KEYDOWN || msg.message == WM_SYSKEYDOWN)
        {
            int vkCode = (int)msg.wParam;
            int mappedVk = MapExtendedVk(vkCode, msg.lParam);
            // Forward to service for metrics tracking (N-Key, response time, bounce)
            _keyboardService?.RecordKeyPress(mappedVk, msg.time);
            HandleKeyDown(mappedVk);
            // Pause/Break and PrintScreen are special Windows keys that may not
            // produce a normal WM_KEYUP for the focused WPF window. Count them
            // on key-down so they cannot remain blue forever.
            if (mappedVk is 0x13 or 0x2C)
            {
                _keyboardService?.RecordKeyRelease(mappedVk);
                HandleKeyUp(mappedVk);
            }
            // Prevent WPF from processing keys (e.g. Enter activating focused buttons)
            handled = true;
        }
        else if (msg.message == WM_KEYUP || msg.message == WM_SYSKEYUP)
        {
            int vkCode = (int)msg.wParam;
            int mappedVk = MapExtendedVk(vkCode, msg.lParam);
            _keyboardService?.RecordKeyRelease(mappedVk);
            HandleKeyUp(mappedVk);
            handled = true;
        }
    }

    /// <summary>
    /// Map generic VK codes to left/right specific VK codes using lParam flags.
    /// - Ctrl/Alt: use extended key flag (bit 24) — Right = extended
    /// - Shift: use scan code (bits 16-23) — Right Shift = scan code 0x36
    /// </summary>
    private static int MapExtendedVk(int vkCode, IntPtr lParam)
    {
        bool isExtended = ((long)lParam & (1 << 24)) != 0;
        int scanCode = (int)(((long)lParam >> 16) & 0xFF);

        return vkCode switch
        {
            0x11 => isExtended ? 0xA3 : 0xA2, // VK_CONTROL → VK_RCONTROL / VK_LCONTROL
            0x12 => isExtended ? 0xA5 : 0xA4, // VK_MENU    → VK_RMENU    / VK_LMENU
            0x10 => scanCode == 0x36 ? 0xA1 : 0xA0, // VK_SHIFT: scan 0x36 = Right, 0x2A = Left
            0x0D => isExtended ? 0x0E : 0x0D,  // VK_RETURN: extended = NumPad Enter, normal = main Enter
            _ => vkCode
        };
    }

    /// <summary>
    /// Direct VK-to-name mapping for modifier keys where KeyInterop cannot distinguish L/R.
    /// </summary>
    private static string? GetKeyNameFromVk(int vkCode) => vkCode switch
    {
        0xA2 => "LeftCtrl",    // VK_LCONTROL
        0xA3 => "RightCtrl",   // VK_RCONTROL
        0xA4 => "LeftAlt",     // VK_LMENU
        0xA5 => "RightAlt",    // VK_RMENU
        0xA0 => "LeftShift",   // VK_LSHIFT
        0xA1 => "RightShift",  // VK_RSHIFT
        0x0D => "Return",      // Main Enter
        0x0E => "NumPadEnter", // NumPad Enter (mapped from extended VK_RETURN)
        _ => null
    };

    private Border? GetCachedBorder(string keyName)
    {
        if (_keyBorderCache.TryGetValue(keyName, out var cached))
            return cached;
        var border = FindName("Key_" + keyName) as Border;
        if (border != null)
            _keyBorderCache[keyName] = border;
        return border;
    }

    private void HandleKeyDown(int vkCode)
    {
        // Try direct VK mapping first (for L/R modifiers), then fall back to KeyInterop
        var keyName = GetKeyNameFromVk(vkCode);
        if (keyName == null)
        {
            Key key;
            try { key = KeyInterop.KeyFromVirtualKey(vkCode); }
            catch { return; }
            keyName = GetKeyName(key);
        }
        if (string.IsNullOrEmpty(keyName)) return;

        // Skip redundant updates if key is already held (OS key repeat)
        if (_heldKeyNames.Contains(keyName)) return;

        LastKeyText.Text = GetDisplayName(keyName);

        // Track physically held key
        _heldKeyNames.Add(keyName);

        // Apply pressing color — cached lookup
        var border = GetCachedBorder(keyName);
        if (border != null)
            border.Background = _pressingBrush;
    }

    private void HandleKeyUp(int vkCode)
    {
        // Try direct VK mapping first (for L/R modifiers), then fall back to KeyInterop
        var keyName = GetKeyNameFromVk(vkCode);
        if (keyName == null)
        {
            Key key;
            try { key = KeyInterop.KeyFromVirtualKey(vkCode); }
            catch { return; }
            keyName = GetKeyName(key);
        }
        if (string.IsNullOrEmpty(keyName)) return;

        // Key released — remove from held set
        if (_heldKeyNames.Remove(keyName))
            MarkKeyTestedWithFlash(keyName);
    }

    /// <summary>
    /// Mark key as tested. On first press, just set green.
    /// On subsequent presses, animate from bright white flash back to green
    /// so the user sees clear visual feedback every time.
    /// </summary>
    private void MarkKeyTestedWithFlash(string keyName)
    {
        var border = GetCachedBorder(keyName);
        if (border == null) return;

        if (!_testedKeys.Contains(keyName))
        {
            _testedKeys.Add(keyName);
            var requiredCount = _testedKeys.Count(name => !KeyboardTestService.OptionalKeyNames.Contains(name));
            TestedCountText.Text = requiredCount.ToString();
            ProgressBar.Value = requiredCount;
            border.Background = _testedBrush;
        }
        else
        {
            // Already tested — flash white then animate back to green
            FlashKey(border);
        }
    }

    private void FlashKey(Border border)
    {
        var flashBrush = new SolidColorBrush(Colors.White);
        border.Background = flashBrush;

        var animation = new ColorAnimation
        {
            To = (_testedBrush is SolidColorBrush scb) ? scb.Color : Color.FromRgb(16, 185, 129),
            Duration = TimeSpan.FromMilliseconds(250),
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
        animation.Completed += (_, _) => border.Background = _testedBrush;
        flashBrush.BeginAnimation(SolidColorBrush.ColorProperty, animation);
    }

    private void OnResetClick(object sender, RoutedEventArgs e)
    {
        _testedKeys.Clear();
        _heldKeyNames.Clear();
        _keyBorderCache.Clear();
        TestedCountText.Text = "0";
        ProgressBar.Value = 0;
        LastKeyText.Text = "-";
        ResetKeyBackgrounds(KeyboardPanel);
        if (DataContext is ViewModels.KeyboardTestViewModel vm)
        {
            vm.ResetTestCommand.Execute(null);
            vm.StartTestCommand.Execute(null);
            // The view uses focused native messages to avoid counting keys typed
            // in other applications; keep the global hook disabled.
            _keyboardService?.StopMonitoring();
        }
        Focus();
    }

    private void OnHelpClick(object sender, RoutedEventArgs e)
    {
        HelpPanel.Visibility = HelpPanel.Visibility == Visibility.Visible 
            ? Visibility.Collapsed 
            : Visibility.Visible;
        HelpArrow.Text = HelpPanel.Visibility == Visibility.Visible ? "\uE76B" : "\uE76C";
    }

    private void ResetKeyBackgrounds(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is Border border && border.Name.StartsWith("Key_"))
                border.Background = _untestedBrush;
            ResetKeyBackgrounds(child);
        }
    }

    private string GetKeyName(Key key) => key switch
    {
        Key.Escape => "Escape",
        Key.F1 => "F1", Key.F2 => "F2", Key.F3 => "F3", Key.F4 => "F4",
        Key.F5 => "F5", Key.F6 => "F6", Key.F7 => "F7", Key.F8 => "F8",
        Key.F9 => "F9", Key.F10 => "F10", Key.F11 => "F11", Key.F12 => "F12",
        Key.OemTilde => "OemTilde",
        Key.D1 => "D1", Key.D2 => "D2", Key.D3 => "D3", Key.D4 => "D4", Key.D5 => "D5",
        Key.D6 => "D6", Key.D7 => "D7", Key.D8 => "D8", Key.D9 => "D9", Key.D0 => "D0",
        Key.OemMinus => "OemMinus", Key.OemPlus => "OemPlus", Key.Back => "Back",
        Key.Tab => "Tab",
        Key.Q => "Q", Key.W => "W", Key.E => "E", Key.R => "R", Key.T => "T",
        Key.Y => "Y", Key.U => "U", Key.I => "I", Key.O => "O", Key.P => "P",
        Key.OemOpenBrackets => "OemOpenBrackets", Key.OemCloseBrackets => "OemCloseBrackets",
        Key.Oem5 => "OemPipe",
        Key.CapsLock => "Capital",
        Key.A => "A", Key.S => "S", Key.D => "D", Key.F => "F", Key.G => "G",
        Key.H => "H", Key.J => "J", Key.K => "K", Key.L => "L",
        Key.Oem1 => "OemSemicolon", Key.Oem7 => "OemQuotes",
        Key.Enter => "Return",
        Key.LeftShift => "LeftShift", Key.RightShift => "RightShift",
        Key.Z => "Z", Key.X => "X", Key.C => "C", Key.V => "V", Key.B => "B",
        Key.N => "N", Key.M => "M",
        Key.OemComma => "OemComma", Key.OemPeriod => "OemPeriod", Key.Oem2 => "OemQuestion",
        Key.LeftCtrl => "LeftCtrl", Key.RightCtrl => "RightCtrl",
        Key.LWin => "LWin", Key.RWin => "LWin",
        Key.LeftAlt => "LeftAlt", Key.RightAlt => "RightAlt",
        Key.Space => "Space",
        Key.Apps => "Apps",
        Key.Up => "Up", Key.Down => "Down", Key.Left => "Left", Key.Right => "Right",
        Key.PrintScreen => "PrintScreen", Key.Scroll => "Scroll", Key.Pause => "Pause",
        Key.Insert => "Insert", Key.Delete => "Delete", Key.Home => "Home", Key.End => "End",
        Key.PageUp => "PageUp", Key.PageDown => "PageDown",
        Key.NumLock => "NumLock", Key.Divide => "Divide", Key.Multiply => "Multiply",
        Key.Subtract => "Subtract", Key.Add => "Add", Key.Decimal => "Decimal",
        Key.NumPad0 => "NumPad0", Key.NumPad1 => "NumPad1", Key.NumPad2 => "NumPad2",
        Key.NumPad3 => "NumPad3", Key.NumPad4 => "NumPad4", Key.NumPad5 => "NumPad5",
        Key.NumPad6 => "NumPad6", Key.NumPad7 => "NumPad7", Key.NumPad8 => "NumPad8",
        Key.NumPad9 => "NumPad9",
        _ => ""
    };

    private string GetDisplayName(string keyName) => keyName switch
    {
        "OemTilde" => "`", "OemMinus" => "-", "OemPlus" => "=",
        "OemOpenBrackets" => "[", "OemCloseBrackets" => "]", "OemPipe" => "\\",
        "OemSemicolon" => ";", "OemQuotes" => "'",
        "OemComma" => ",", "OemPeriod" => ".", "OemQuestion" => "/",
        "Capital" => "Caps", "Return" => "Enter", "Back" => "Backspace",
        "LeftShift" or "RightShift" => "Shift",
        "LeftCtrl" or "RightCtrl" => "Ctrl",
        "LeftAlt" or "RightAlt" => "Alt",
        "LWin" => "Win", "Apps" => "Menu",
        "PrintScreen" => "PrtSc", "Scroll" => "ScrLk",
        "Insert" => "Ins", "Delete" => "Delete",
        "PageUp" => "PgUp", "PageDown" => "PgDn", "NumLock" => "NumLk",
        "Divide" => "Num/", "Multiply" => "Num*", "Subtract" => "Num-", 
        "Add" => "Num+", "Decimal" => "Num.",
        "NumPadEnter" => "Num↵",
        _ => keyName
    };
}
