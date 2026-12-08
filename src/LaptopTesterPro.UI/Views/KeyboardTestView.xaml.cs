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
///   This view captures focused native messages via ComponentDispatcher.
///   Uses dynamic theme resource references so Light/Dark theme switches stay readable.
/// </summary>
public partial class KeyboardTestView : UserControl
{
    private readonly HashSet<string> _testedKeys = new();    // Keys that have been pressed & released at least once
    private readonly HashSet<string> _heldKeyNames = new();  // Keys currently physically held down
    private readonly Dictionary<string, Border> _keyBorderCache = new(); // Cache FindName results for performance
    private ScrollViewer? _attachedScrollViewer;
    private Window? _ownerWindow;

    private readonly IKeyboardTestService? _keyboardService;

    public KeyboardTestView()
    {
        InitializeComponent();

        if (App.Services != null)
        {
            _keyboardService = App.Services.GetService<IKeyboardTestService>();
        }
        else
        {
            System.Diagnostics.Debug.WriteLine("[KeyboardTestView] App.Services is NULL.");
        }

        this.Loaded += OnLoaded;
        this.Unloaded += OnUnloaded;
        this.LostKeyboardFocus += OnViewLostKeyboardFocus;
    }

    private Brush ResolveThemeBrush(string key, Brush fallback) =>
        TryFindResource(key) as Brush
        ?? Application.Current?.TryFindResource(key) as Brush
        ?? fallback;

    private static void SetChildTextForeground(DependencyObject parent, string foregroundKey)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is TextBlock tb)
            {
                tb.SetResourceReference(TextBlock.ForegroundProperty, foregroundKey);
            }
            SetChildTextForeground(child, foregroundKey);
        }
    }

    private static void ApplyKeyVisualState(Border border, string backgroundKey, string foregroundKey)
    {
        border.SetResourceReference(Border.BackgroundProperty, backgroundKey);
        SetChildTextForeground(border, foregroundKey);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Guard against duplicate Loaded subscriptions when re-entering view
        ComponentDispatcher.ThreadFilterMessage -= ComponentDispatcher_ThreadFilterMessage;
        ComponentDispatcher.ThreadFilterMessage += ComponentDispatcher_ThreadFilterMessage;

        if (_ownerWindow != null)
        {
            _ownerWindow.Deactivated -= OnOwnerWindowDeactivated;
        }
        _ownerWindow = Window.GetWindow(this);
        if (_ownerWindow != null)
        {
            _ownerWindow.Deactivated += OnOwnerWindowDeactivated;
        }

        // Auto-start the ViewModel test (populates report metrics via KeyTested events)
        if (DataContext is ViewModels.KeyboardTestViewModel vm && !vm.IsTesting)
        {
            vm.StartTestCommand.Execute(null);
        }

        // CRITICAL: Stop global hook to prevent double-counting (we rely on ComponentDispatcher)
        _keyboardService?.StopMonitoring();

        // Subscribe to scroll events to reapply tested key colors
        // (WPF may reset Border.Background from StaticResource when scrolling out of view)
        if (_attachedScrollViewer != null)
        {
            _attachedScrollViewer.ScrollChanged -= OnScrollChanged;
        }
        _attachedScrollViewer = FindScrollViewer(this);
        if (_attachedScrollViewer != null)
        {
            _attachedScrollViewer.ScrollChanged += OnScrollChanged;
        }

        ReapplyTestedKeyColors();
        Focus();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        ComponentDispatcher.ThreadFilterMessage -= ComponentDispatcher_ThreadFilterMessage;
        _keyboardService?.StopMonitoring();

        if (_ownerWindow != null)
        {
            _ownerWindow.Deactivated -= OnOwnerWindowDeactivated;
            _ownerWindow = null;
        }
        ReleaseHeldKeys();

        if (_attachedScrollViewer != null)
        {
            _attachedScrollViewer.ScrollChanged -= OnScrollChanged;
            _attachedScrollViewer = null;
        }

        // Stop the ViewModel test if still running
        if (DataContext is ViewModels.KeyboardTestViewModel vm && vm.IsTesting)
        {
            vm.StopTestCommand.Execute(null);
        }
    }

    private void OnOwnerWindowDeactivated(object? sender, EventArgs e) => ReleaseHeldKeys();

    private void OnViewLostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (!IsKeyboardFocusWithin)
            ReleaseHeldKeys();
    }

    private void ReleaseHeldKeys()
    {
        if (_heldKeyNames.Count == 0) return;
        foreach (var keyName in _heldKeyNames.ToArray())
        {
            _heldKeyNames.Remove(keyName);
            var border = GetCachedBorder(keyName);
            if (border != null)
            {
                if (_testedKeys.Contains(keyName))
                    ApplyKeyVisualState(border, "Success", "TextOnAccent");
                else
                    ApplyKeyVisualState(border, "CardBackground", "TextPrimary");
            }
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
                ApplyKeyVisualState(border, "Success", "TextOnAccent");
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
        // ComponentDispatcher is thread-wide. Never capture input unless the keyboard surface is active.
        if (!IsLoaded || !IsVisible)
            return;

        const int WM_KEYDOWN = 0x0100;
        const int WM_KEYUP = 0x0101;
        const int WM_SYSKEYDOWN = 0x0104;
        const int WM_SYSKEYUP = 0x0105;

        // Let the command palette own its input.
        if (Application.Current?.MainWindow?.DataContext is ViewModels.MainViewModel
            { IsCommandPaletteOpen: true })
            return;

        if (msg.message == WM_KEYDOWN || msg.message == WM_SYSKEYDOWN)
        {
            int vkCode = (int)msg.wParam;
            int mappedVk = MapExtendedVk(vkCode, msg.lParam);
            _keyboardService?.RecordKeyPress(mappedVk, msg.time);
            HandleKeyDown(mappedVk);
            if (mappedVk is 0x13 or 0x2C)
            {
                _keyboardService?.RecordKeyRelease(mappedVk);
                HandleKeyUp(mappedVk);
            }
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

        // Apply pressing color — dynamic theme resource + readable foreground
        var border = GetCachedBorder(keyName);
        if (border != null)
            ApplyKeyVisualState(border, "Accent", "TextOnAccent");
    }

    private void HandleKeyUp(int vkCode)
    {
        var keyName = GetKeyNameFromVk(vkCode);
        if (keyName == null)
        {
            Key key;
            try { key = KeyInterop.KeyFromVirtualKey(vkCode); }
            catch { return; }
            keyName = GetKeyName(key);
        }
        if (string.IsNullOrEmpty(keyName)) return;

        // Windows often sends only WM_KEYUP (without WM_KEYDOWN) for PrintScreen (0x2C).
        if (_heldKeyNames.Remove(keyName) || vkCode == 0x2C)
        {
            if (vkCode == 0x2C)
                LastKeyText.Text = GetDisplayName(keyName);
            MarkKeyTestedWithFlash(keyName);
        }
    }

    /// <summary>
    /// Mark key as tested. On first press, apply Success + TextOnAccent.
    /// On subsequent presses, pulse Accent -> Success without a harsh white flash.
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
            ApplyKeyVisualState(border, "Success", "TextOnAccent");
        }
        else
        {
            FlashKey(border);
        }
    }

    private void FlashKey(Border border)
    {
        var accentBrush = ResolveThemeBrush("Accent", new SolidColorBrush(Color.FromRgb(21, 128, 61)));
        var testedBrush = ResolveThemeBrush("Success", new SolidColorBrush(Color.FromRgb(61, 155, 106)));
        var fromColor = (accentBrush as SolidColorBrush)?.Color ?? Color.FromRgb(21, 128, 61);
        var toColor = (testedBrush as SolidColorBrush)?.Color ?? Color.FromRgb(61, 155, 106);

        var flashBrush = new SolidColorBrush(fromColor);
        border.Background = flashBrush;
        SetChildTextForeground(border, "TextOnAccent");

        var animation = new ColorAnimation
        {
            To = toColor,
            Duration = TimeSpan.FromMilliseconds(220),
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
        animation.Completed += (_, _) => ApplyKeyVisualState(border, "Success", "TextOnAccent");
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
                ApplyKeyVisualState(border, "CardBackground", "TextPrimary");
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
