using System.Diagnostics;
using System.Runtime.InteropServices;
using LaptopTesterPro.Core.Models;

namespace LaptopTesterPro.Core.Services;

public class KeyboardTestService : IKeyboardTestService, IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_KEYUP = 0x0101;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int WM_SYSKEYUP = 0x0105;

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll")]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetModuleHandle(string lpModuleName);

    private IntPtr _hookId = IntPtr.Zero;
    private LowLevelKeyboardProc? _proc;
    private readonly Dictionary<int, KeyTestResult> _results = new();
    private readonly object _lock = new();
    private DateTime _startTime;
    private bool _isRunning;
    private long _activeSessionGeneration;

    // N-key rollover tracking
    private readonly HashSet<int> _currentlyHeldKeys = new();
    private int _maxSimultaneousKeys;

    // Fn lock detection: media VK codes that F-row keys send when Fn lock is OFF
    private bool _fnLockWarning;
    private bool _anyFKeyReceived;

    // Key chatter detection (per-key bounce counting)
    private readonly Dictionary<int, long> _lastKeyReleaseTick = new();
    private readonly Dictionary<int, int> _bounceCountPerKey = new();  // VK → bounce count
    private readonly Dictionary<int, long> _keyDownTick = new();       // VK → hold start
    private const long CHATTER_THRESHOLD_MS = 25; // Keys re-pressed within 25ms = potential chatter
    private const int CHATTER_MIN_BOUNCES = 2;    // Must bounce ≥2 times to confirm chatter
    private const long STUCK_THRESHOLD_MS = 5000; // Held ≥5s when test ends → Stuck
    private static readonly HashSet<int> MediaKeyVkCodes = new()
    {
        0xAD, // VK_VOLUME_MUTE
        0xAE, // VK_VOLUME_DOWN
        0xAF, // VK_VOLUME_UP
        0xB0, // VK_MEDIA_NEXT_TRACK
        0xB1, // VK_MEDIA_PREV_TRACK
        0xB2, // VK_MEDIA_STOP
        0xB3, // VK_MEDIA_PLAY_PAUSE
        0xAC, // VK_BROWSER_HOME
        0xB4, // VK_LAUNCH_MAIL
        0xB6, // VK_LAUNCH_APP1
        0xB7, // VK_LAUNCH_APP2
    };
    private static readonly HashSet<int> FunctionKeyVkCodes = new()
    {
        0x70, 0x71, 0x72, 0x73, 0x74, 0x75,
        0x76, 0x77, 0x78, 0x79, 0x7A, 0x7B  // F1-F12
    };

    public event EventHandler<KeyTestResult>? KeyTested;
    public event EventHandler<int>? OnKeyDown;
    public event EventHandler<int>? OnKeyUp;

    // Standard laptop keys represented by the primary (non-numpad) layout.
    // The optional numpad remains visually testable, but does not prevent a
    // compact laptop from completing the standard keyboard test.
    private static readonly Dictionary<int, string> StandardKeys = new()
    {
        { 0x1B, "Escape" },
        { 0x70, "F1" }, { 0x71, "F2" }, { 0x72, "F3" }, { 0x73, "F4" },
        { 0x74, "F5" }, { 0x75, "F6" }, { 0x76, "F7" }, { 0x77, "F8" },
        { 0x78, "F9" }, { 0x79, "F10" }, { 0x7A, "F11" }, { 0x7B, "F12" },

        { 0xC0, "OemTilde" },
        { 0x31, "D1" }, { 0x32, "D2" }, { 0x33, "D3" }, { 0x34, "D4" }, { 0x35, "D5" },
        { 0x36, "D6" }, { 0x37, "D7" }, { 0x38, "D8" }, { 0x39, "D9" }, { 0x30, "D0" },
        { 0xBD, "OemMinus" }, { 0xBB, "OemPlus" }, { 0x08, "Back" },

        { 0x09, "Tab" },
        { 0x51, "Q" }, { 0x57, "W" }, { 0x45, "E" }, { 0x52, "R" }, { 0x54, "T" },
        { 0x59, "Y" }, { 0x55, "U" }, { 0x49, "I" }, { 0x4F, "O" }, { 0x50, "P" },
        { 0xDB, "OemOpenBrackets" }, { 0xDD, "OemCloseBrackets" }, { 0xDC, "OemPipe" },

        { 0x14, "Capital" },
        { 0x41, "A" }, { 0x53, "S" }, { 0x44, "D" }, { 0x46, "F" }, { 0x47, "G" },
        { 0x48, "H" }, { 0x4A, "J" }, { 0x4B, "K" }, { 0x4C, "L" },
        { 0xBA, "OemSemicolon" }, { 0xDE, "OemQuotes" }, { 0x0D, "Return" },

        { 0xA0, "LeftShift" },
        { 0x5A, "Z" }, { 0x58, "X" }, { 0x43, "C" }, { 0x56, "V" }, { 0x42, "B" },
        { 0x4E, "N" }, { 0x4D, "M" },
        { 0xBC, "OemComma" }, { 0xBE, "OemPeriod" }, { 0xBF, "OemQuestion" },
        { 0xA1, "RightShift" },

        { 0xA2, "LeftCtrl" }, { 0x5B, "LWin" }, { 0xA4, "LeftAlt" },
        { 0x20, "Space" }, { 0xA5, "RightAlt" }, { 0x5D, "Apps" }, { 0xA3, "RightCtrl" },

        { 0x2C, "PrintScreen" }, { 0x91, "Scroll" }, { 0x13, "Pause" },
        { 0x2D, "Insert" }, { 0x24, "Home" }, { 0x21, "PageUp" },
        { 0x2E, "Delete" }, { 0x23, "End" }, { 0x22, "PageDown" },
        { 0x26, "Up" }, { 0x25, "Left" }, { 0x28, "Down" }, { 0x27, "Right" }
    };

    // These keys are absent or Fn-combined on many compact laptops. They remain
    // visible and testable, but must not make an otherwise healthy keyboard
    // impossible to complete.
    public static IReadOnlySet<string> OptionalKeyNames { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        "Apps", "PrintScreen", "Scroll", "Pause", "Insert", "Home", "End", "PageUp", "PageDown"
    };

    public void StartMonitoring()
    {
        lock (_lock)
        {
            System.Diagnostics.Debug.WriteLine("[KeyboardTestService] StartMonitoring called...");
            if (_hookId == IntPtr.Zero)
            {
                _proc = HookCallback;
                _hookId = SetHook(_proc);
                System.Diagnostics.Debug.WriteLine($"[KeyboardTestService] SetHook returned handle: {_hookId}");
                if (_hookId == IntPtr.Zero)
                {
                    var err = Marshal.GetLastWin32Error();
                    System.Diagnostics.Debug.WriteLine($"[KeyboardTestService] FATAL: SetWindowsHookEx failed with error code: {err}");
                }
            }
            else
            {
                System.Diagnostics.Debug.WriteLine($"[KeyboardTestService] StartMonitoring ignored (already hooked: {_hookId})");
            }
            _isRunning = true;
        }
    }

    public void StopMonitoring()
    {
        StopTest();
    }

    public async Task<KeyboardTestReport> StartTestAsync(CancellationToken cancellationToken = default)
    {
        long sessionGen;
        lock (_lock)
        {
            sessionGen = ++_activeSessionGeneration;
            _startTime = DateTime.Now;
            _results.Clear();
            _currentlyHeldKeys.Clear();
            _maxSimultaneousKeys = 0;
            _fnLockWarning = false;
            _anyFKeyReceived = false;
            _lastKeyReleaseTick.Clear();
            _bounceCountPerKey.Clear();
            _keyDownTick.Clear();

            // Initialize all keys as not tested
            foreach (var key in StandardKeys)
            {
                _results[key.Key] = new KeyTestResult(key.Key, key.Value, KeyStatus.NotTested, null);
            }
        }

        StartMonitoring();

        try
        {
            // Wait for cancellation or timeout
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // Test ended
        }
        finally
        {
            StopTestIfGenerationMatches(sessionGen);
        }

        return GetCurrentReport();
    }

    public void RecordKeyPress(int virtualKeyCode, int messageTimestamp = 0)
    {
        KeyTestResult? testedResult = null;
        lock (_lock)
        {
            // Deduplicate: skip if key already held (auto-repeat protection)
            // This is critical — without this, auto-repeat would flood bounce detection
            if (!_currentlyHeldKeys.Add(virtualKeyCode))
                return;

            _keyDownTick[virtualKeyCode] = Environment.TickCount64;

            // Track N-key rollover
            if (_currentlyHeldKeys.Count > _maxSimultaneousKeys)
                _maxSimultaneousKeys = _currentlyHeldKeys.Count;

            // Key chatter detection:
            // Chatter = switch contacts "bounce" on close, causing rapid release→press within ~5-20ms
            // We only flag chatter if same key bounces ≥ CHATTER_MIN_BOUNCES times (avoid false-positive)
            if (_lastKeyReleaseTick.TryGetValue(virtualKeyCode, out var lastRelease))
            {
                var elapsed = Environment.TickCount64 - lastRelease;
                if (elapsed < CHATTER_THRESHOLD_MS && elapsed >= 0)
                {
                    _bounceCountPerKey.TryGetValue(virtualKeyCode, out var count);
                    _bounceCountPerKey[virtualKeyCode] = count + 1;
                    System.Diagnostics.Debug.WriteLine(
                        $"[Keyboard] Bounce #{count + 1} on VK={virtualKeyCode} ({elapsed}ms re-press)");
                }
            }

            if (StandardKeys.TryGetValue(virtualKeyCode, out var keyName))
            {
                testedResult = new KeyTestResult(
                    virtualKeyCode,
                    keyName,
                    KeyStatus.Working,
                    DateTime.Now
                );
                _results[virtualKeyCode] = testedResult;
            }
        }

        if (testedResult != null)
            KeyTested?.Invoke(this, testedResult);
    }

    public void RecordKeyRelease(int virtualKeyCode)
    {
        lock (_lock)
        {
            // Only process if key is actually held (dedup)
            if (!_currentlyHeldKeys.Remove(virtualKeyCode))
                return;
            _lastKeyReleaseTick[virtualKeyCode] = Environment.TickCount64;
            _keyDownTick.Remove(virtualKeyCode);
        }
    }

    public KeyboardTestReport GetCurrentReport()
    {
        List<KeyTestResult>? newlyStuck;
        KeyboardTestReport report;

        lock (_lock)
        {
            // The ViewModel queries the report before the asynchronous test starts.
            // Return the complete baseline instead of an empty projection.
            if (_results.Count == 0)
            {
                foreach (var key in StandardKeys)
                    _results[key.Key] = new KeyTestResult(key.Key, key.Value, KeyStatus.NotTested, null);
            }

            newlyStuck = MarkStuckKeysLocked();

            var results = _results.Values.ToList();
            var requiredResults = results.Where(result => !OptionalKeyNames.Contains(result.KeyName)).ToList();

            // Confirmed chatter: only keys that bounced ≥ CHATTER_MIN_BOUNCES times
            var chatteredKeys = _bounceCountPerKey
                .Where(kvp => kvp.Value >= CHATTER_MIN_BOUNCES)
                .Select(kvp => StandardKeys.TryGetValue(kvp.Key, out var name) ? name : $"VK{kvp.Key}")
                .ToList();

            report = new KeyboardTestReport(
                Results: results,
                TotalKeys: requiredResults.Count,
                TestedKeys: requiredResults.Count(r => r.Status != KeyStatus.NotTested),
                WorkingKeys: requiredResults.Count(r => r.Status == KeyStatus.Working),
                FailedKeys: requiredResults.Count(r => r.Status is KeyStatus.Stuck or KeyStatus.NotResponding),
                StartTime: _startTime,
                EndTime: _isRunning ? null : DateTime.Now,
                MaxSimultaneousKeys: _maxSimultaneousKeys,
                FnLockWarning: _fnLockWarning,
                KeyBounceCount: chatteredKeys.Count,
                ChatteredKeyNames: chatteredKeys.Count > 0 ? chatteredKeys : null
            );
        }

        NotifyKeyTested(newlyStuck);
        return report;
    }

    /// <summary>
    /// Keys still held for ≥ STUCK_THRESHOLD_MS when reporting are marked Stuck.
    /// Emits notifications only on transition to Stuck to avoid re-entrant report loops.
    /// </summary>
    private List<KeyTestResult>? MarkStuckKeysLocked()
    {
        List<KeyTestResult>? newlyStuck = null;
        var now = Environment.TickCount64;
        foreach (var vk in _currentlyHeldKeys.ToList())
        {
            if (!_keyDownTick.TryGetValue(vk, out var downTick))
                continue;
            if (now - downTick < STUCK_THRESHOLD_MS)
                continue;
            if (!StandardKeys.TryGetValue(vk, out var keyName))
                continue;
            if (_results.TryGetValue(vk, out var existing) && existing.Status == KeyStatus.Stuck)
                continue;

            var result = new KeyTestResult(vk, keyName, KeyStatus.Stuck, DateTime.Now);
            _results[vk] = result;
            newlyStuck ??= new List<KeyTestResult>();
            newlyStuck.Add(result);
        }
        return newlyStuck;
    }

    private void NotifyKeyTested(List<KeyTestResult>? results)
    {
        if (results == null) return;
        foreach (var result in results)
        {
            KeyTested?.Invoke(this, result);
        }
    }

    private IntPtr SetHook(LowLevelKeyboardProc proc)
    {
        // For WH_KEYBOARD_LL, hMod must be the handle to the DLL containing the hook procedure.
        // If the threadId is 0 (global), hMod is required.
        // In managed .NET apps, using the MainModule handle (GetModuleHandle(null)) usually works best.
        // Passing specific module name like "dotnet.exe" or "LaptopTesterPro.UI.exe" can be flaky.

        IntPtr hMod = GetModuleHandle(null!);
        System.Diagnostics.Debug.WriteLine($"[KeyboardTestService] Installing hook with module handle: {hMod}");
        return SetWindowsHookEx(WH_KEYBOARD_LL, proc, hMod, 0);
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int vkCode = Marshal.ReadInt32(lParam);
            var msg = (int)wParam;

            if (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN)
            {
                // Fn lock detection: synchronize shared flags with StartTestAsync/GetCurrentReport
                lock (_lock)
                {
                    if (MediaKeyVkCodes.Contains(vkCode) && !_anyFKeyReceived)
                    {
                        _fnLockWarning = true;
                    }
                    else if (FunctionKeyVkCodes.Contains(vkCode))
                    {
                        _anyFKeyReceived = true;
                        _fnLockWarning = false;
                    }
                }

                RecordKeyPress(vkCode);
                OnKeyDown?.Invoke(this, vkCode);
            }
            else if (msg == WM_KEYUP || msg == WM_SYSKEYUP)
            {
                RecordKeyRelease(vkCode);
                OnKeyUp?.Invoke(this, vkCode);
            }
        }

        IntPtr hookId;
        lock (_lock)
        {
            hookId = _hookId;
        }
        return CallNextHookEx(hookId, nCode, wParam, lParam);
    }

    private void StopTestIfGenerationMatches(long sessionGen)
    {
        lock (_lock)
        {
            if (_activeSessionGeneration != sessionGen)
                return;
        }
        StopTest();
    }

    private void StopTest()
    {
        List<KeyTestResult>? newlyStuck;
        IntPtr hookToUnhook;

        lock (_lock)
        {
            _activeSessionGeneration++;
            newlyStuck = MarkStuckKeysLocked();
            _currentlyHeldKeys.Clear();
            _keyDownTick.Clear();
            _isRunning = false;
            hookToUnhook = _hookId;
            _hookId = IntPtr.Zero;
        }

        if (hookToUnhook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(hookToUnhook);
        }

        NotifyKeyTested(newlyStuck);
    }

    public void Dispose()
    {
        StopTest();
        GC.SuppressFinalize(this);
    }
}
