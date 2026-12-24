using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using System.Collections.ObjectModel;

namespace LaptopTesterPro.UI.ViewModels;

public partial class KeyboardTestViewModel : ObservableObject, IDisposable
{
    private readonly IKeyboardTestService _keyboardService;
    private readonly ILocalizationService? _localization;
    private readonly IQuickTestNavigationService? _quickTestNav;
    private CancellationTokenSource? _cts;
    private bool _disposed;
    internal Func<MissingDriverDevice?>? MissingDriverLookup { get; set; }

    private string L(string key) => _localization?.Get(key) ?? key;

    [ObservableProperty]
    private bool _isTesting;

    [ObservableProperty]
    private int _totalKeys;

    [ObservableProperty]
    private int _testedKeys;

    [ObservableProperty]
    private int _workingKeys;

    [ObservableProperty]
    private int _failedKeys;

    [ObservableProperty]
    private double _progressPercent;

    [ObservableProperty]
    private string _statusMessage = "";

    [ObservableProperty]
    private string _lastKeyPressed = "-";

    [ObservableProperty]
    private DateTime? _startTime;

    [ObservableProperty]
    private TimeSpan _elapsedTime;

    // N-key rollover metrics
    [ObservableProperty]
    private int _maxSimultaneousKeys;

    // Fn lock detection
    [ObservableProperty]
    private bool _fnLockWarning;

    // Key chatter detection
    [ObservableProperty]
    private int _keyBounceCount;

    [ObservableProperty]
    private string _chatteredKeyNames = "";

    [ObservableProperty]
    private string _nKeyAssessment = "";

    // Quick Test Mode
    public bool IsInQuickTestMode => _quickTestNav?.IsInQuickTestMode == true && _quickTestNav?.CurrentTestType == QuickTestType.Keyboard;

    public ObservableCollection<KeyDisplayInfo> Keys { get; } = new();

    // Key layout for display
    private static readonly string[][] KeyboardLayout = new[]
    {
        new[] { "Escape", "F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8", "F9", "F10", "F11", "F12" },
        new[] { "`", "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "-", "=", "Backspace" },
        new[] { "Tab", "Q", "W", "E", "R", "T", "Y", "U", "I", "O", "P", "[", "]", "\\" },
        new[] { "CapsLock", "A", "S", "D", "F", "G", "H", "J", "K", "L", ";", "'", "Enter" },
        new[] { "Shift", "Z", "X", "C", "V", "B", "N", "M", ",", ".", "/", "Shift" },
        new[] { "Ctrl", "Win", "Alt", "Space", "Alt", "Fn", "Ctrl", "Left", "Up", "Down", "Right" }
    };

    public KeyboardTestViewModel() : this(new KeyboardTestService(), null, null) { }

    public KeyboardTestViewModel(IKeyboardTestService keyboardService, ILocalizationService? localization = null, IQuickTestNavigationService? quickTestNav = null)
    {
        _keyboardService = keyboardService;
        _localization = localization;
        _quickTestNav = quickTestNav;
        _keyboardService.KeyTested += OnKeyTested;

        if (_quickTestNav != null)
        {
            _quickTestNav.NavigateToTestRequested += OnQuickTestNavigationChanged;
            _quickTestNav.NavigateBackToWizardRequested += OnQuickTestNavigationChanged;
        }

        StatusMessage = L("keyboard.startPrompt");
        InitializeKeyDisplay();

        // Notify UI about quick test mode
        OnPropertyChanged(nameof(IsInQuickTestMode));
    }

    private void OnQuickTestNavigationChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(IsInQuickTestMode));
    }

    public void NotifyQuickTestModeChanged() => OnPropertyChanged(nameof(IsInQuickTestMode));

    private void InitializeKeyDisplay()
    {
        Keys.Clear();
        var report = _keyboardService.GetCurrentReport();
        TotalKeys = report.TotalKeys;

        foreach (var result in report.Results)
        {
            Keys.Add(new KeyDisplayInfo(result.KeyName, result.VirtualKeyCode, result.Status));
        }
    }

    private static void CancelSafe(CancellationTokenSource? cts)
    {
        if (cts == null) return;
        try { cts.Cancel(); }
        catch (ObjectDisposedException) { }
    }

    [RelayCommand]
    private async Task StartTestAsync()
    {
        if (_disposed || IsTesting) return;

        IsTesting = true;
        var cts = new CancellationTokenSource();
        var oldCts = Interlocked.Exchange(ref _cts, cts);
        CancelSafe(oldCts);
        StartTime = DateTime.Now;
        StatusMessage = L("keyboard.testing");

        // Reset all keys
        foreach (var key in Keys)
        {
            key.Status = KeyStatus.NotTested;
        }

        // Start timer
        _ = UpdateTimerAsync(cts.Token);

        try
        {
            await _keyboardService.StartTestAsync(cts.Token);
        }
        catch (OperationCanceledException)
        {
            // Test stopped
        }
        finally
        {
            var cleared = Interlocked.CompareExchange(ref _cts, null, cts) == cts;
            cts.Dispose();
            if (cleared)
            {
                IsTesting = false;
                // Cancellation is a terminal lifecycle transition. Do not let the
                // async continuation overwrite StopTest's Warning with Running.
                UpdateReport(allowRunningStatus: false);
            }
        }
    }

    [RelayCommand]
    private void StopTest()
    {
        CancelSafe(Volatile.Read(ref _cts));
        IsTesting = false;
        UpdateReport(allowRunningStatus: false);
        var stoppedTemplate = L("keyboard.stopped");
        if (!stoppedTemplate.Contains("{0}", StringComparison.Ordinal)
            || !stoppedTemplate.Contains("{1}", StringComparison.Ordinal))
        {
            stoppedTemplate = "Test stopped - {0}/{1} keys tested";
        }
        StatusMessage = string.Format(stoppedTemplate, TestedKeys, TotalKeys);

        // A partial keyboard run must never remain "Running" after the user
        // leaves the page. Preserve any FailedKeys > 0 as Failed rather than
        // downgrading to Warning; otherwise record partial run / chatter as Warning.
        if (FailedKeys > 0)
        {
            var failDetails = $"{StatusMessage} | {string.Format(L("keyboard.keysFailed"), FailedKeys)}";
            TestResultsStore.Instance.UpdateResult(
                TestNames.Keyboard,
                TestStatus.Failed,
                failDetails,
                TestSource.Manual,
                BuildKeyboardVerification(primaryPassed: false));
        }
        else if (TestedKeys > 0 && TestedKeys < TotalKeys)
        {
            var warnDetails = KeyBounceCount > 0
                ? $"{StatusMessage} | Chatter ({KeyBounceCount})"
                : StatusMessage;
            TestResultsStore.Instance.UpdateResult(
                TestNames.Keyboard,
                TestStatus.Warning,
                warnDetails,
                TestSource.Manual,
                BuildKeyboardVerification(primaryPassed: false));
        }
    }

    [RelayCommand]
    private void ResetTest()
    {
        StopTest();
        InitializeKeyDisplay();
        TestedKeys = 0;
        WorkingKeys = 0;
        FailedKeys = 0;
        ProgressPercent = 0;
        LastKeyPressed = "-";
        ElapsedTime = TimeSpan.Zero;
        StatusMessage = L("keyboard.startPrompt");
    }

    private CrossVerificationResult BuildKeyboardVerification(bool primaryPassed)
    {
        var missing = MissingDriverLookup?.Invoke();
        return PerTestCrossVerifier.VerifyGenericDevice(
            TestNames.Keyboard,
            "Keyboard Matrix",
            primaryPassed: primaryPassed,
            pnpHasDriverError: missing != null,
            driverErrorSummary: missing != null ? $"{missing.DeviceName} (Code {missing.ErrorCode})" : null);
    }

    [RelayCommand]
    private void ConfirmPassed()
    {
        var msg = L("quickTest.keyboardGood");
        TestResultsStore.Instance.UpdateResult(TestNames.Keyboard, TestStatus.Passed, msg, TestSource.Manual, BuildKeyboardVerification(true));
        _quickTestNav?.ReportTestResult(new QuickTestResult
        {
            TestType = QuickTestType.Keyboard,
            Passed = true,
            Message = msg
        });
    }

    [RelayCommand]
    private void ConfirmFailed()
    {
        var msg = FailedKeys > 0 ? string.Format(L("quickTest.keysFailed"), FailedKeys) : L("quickTest.hasIssue");
        TestResultsStore.Instance.UpdateResult(TestNames.Keyboard, TestStatus.Failed, msg, TestSource.Manual, BuildKeyboardVerification(false));
        _quickTestNav?.ReportTestResult(new QuickTestResult
        {
            TestType = QuickTestType.Keyboard,
            Passed = false,
            Message = msg
        });
    }

    [RelayCommand]
    private void SkipTest()
    {
        var msg = L("quickTest.skip");
        TestResultsStore.Instance.UpdateResult(TestNames.Keyboard, TestStatus.Skipped, msg, TestSource.Manual);
        _quickTestNav?.ReportTestResult(new QuickTestResult
        {
            TestType = QuickTestType.Keyboard,
            Skipped = true,
            Message = msg
        });
    }

    private void OnKeyTested(object? sender, KeyTestResult result)
    {
        if (_disposed) return;

        void Apply()
        {
            if (_disposed) return;
            var keyDisplay = Keys.FirstOrDefault(k => k.VirtualKeyCode == result.VirtualKeyCode);
            if (keyDisplay != null)
            {
                keyDisplay.Status = result.Status;
            }

            LastKeyPressed = result.KeyName;
            UpdateReport(allowRunningStatus: IsTesting);
        }

        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher != null &&
            !dispatcher.HasShutdownStarted &&
            !dispatcher.HasShutdownFinished &&
            !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(Apply);
        }
        else if (dispatcher == null || dispatcher.CheckAccess())
        {
            Apply();
        }
    }

    private void UpdateReport(bool allowRunningStatus = true)
    {
        var report = _keyboardService.GetCurrentReport();
        TestedKeys = report.TestedKeys;
        WorkingKeys = report.WorkingKeys;
        FailedKeys = report.FailedKeys;
        ProgressPercent = TotalKeys > 0 ? (double)TestedKeys / TotalKeys * 100 : 0;
        MaxSimultaneousKeys = report.MaxSimultaneousKeys;
        FnLockWarning = report.FnLockWarning;
        KeyBounceCount = report.KeyBounceCount;
        ChatteredKeyNames = report.ChatteredKeyNames != null
            ? string.Join(", ", report.ChatteredKeyNames)
            : "";

        NKeyAssessment = MaxSimultaneousKeys switch
        {
            >= 6 => L("keyboard.nkeyGood"),
            >= 3 => L("keyboard.nkeyAverage"),
            > 0 => L("keyboard.nkeyPoor"),
            _ => ""
        };

        if (TestedKeys == TotalKeys)
        {
            var status = FailedKeys > 0
                ? TestStatus.Failed
                : KeyBounceCount > 0
                    ? TestStatus.Warning
                    : TestStatus.Passed;

            string details;
            if (FailedKeys > 0)
            {
                StatusMessage = $"⚠ {string.Format(L("keyboard.someIssues"), FailedKeys)}";
                details = string.Format(L("keyboard.keysFailed"), FailedKeys);
            }
            else if (KeyBounceCount > 0)
            {
                var chatterDetail = string.IsNullOrWhiteSpace(ChatteredKeyNames)
                    ? $"Chatter ({KeyBounceCount})"
                    : $"Chatter ({KeyBounceCount}: {ChatteredKeyNames})";
                StatusMessage = $"⚠ {chatterDetail}";
                details = $"{string.Format(L("keyboard.keysOk"), WorkingKeys, TotalKeys)} | {chatterDetail}";
            }
            else
            {
                StatusMessage = $"✓ {L("keyboard.allWorking")}";
                details = string.Format(L("keyboard.keysOk"), WorkingKeys, TotalKeys);
            }

            CancelSafe(Volatile.Read(ref _cts));
            TestResultsStore.Instance.UpdateResult(
                TestNames.Keyboard,
                status,
                details,
                TestSource.Manual,
                BuildKeyboardVerification(status == TestStatus.Passed));
        }
        else if (TestedKeys > 0 && allowRunningStatus)
        {
            // Update as running
            TestResultsStore.Instance.UpdateResult(TestNames.Keyboard, TestStatus.Running,
                string.Format(L("keyboard.testingProgress"), TestedKeys, TotalKeys));
        }
    }

    private async Task UpdateTimerAsync(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested && StartTime.HasValue && !_disposed)
            {
                var elapsed = DateTime.Now - StartTime.Value;
                var dispatcher = System.Windows.Application.Current?.Dispatcher;
                if (dispatcher != null &&
                    !dispatcher.HasShutdownStarted &&
                    !dispatcher.HasShutdownFinished &&
                    !dispatcher.CheckAccess())
                {
                    await dispatcher.BeginInvoke(() =>
                    {
                        if (!_disposed) ElapsedTime = elapsed;
                    });
                }
                else if (dispatcher == null || dispatcher.CheckAccess())
                {
                    ElapsedTime = elapsed;
                }

                await Task.Delay(100, ct);
            }
        }
        catch (OperationCanceledException)
        {
            // Expected on test stop/reset
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _keyboardService.KeyTested -= OnKeyTested;
        if (_quickTestNav != null)
        {
            _quickTestNav.NavigateToTestRequested -= OnQuickTestNavigationChanged;
            _quickTestNav.NavigateBackToWizardRequested -= OnQuickTestNavigationChanged;
        }
        var cts = Interlocked.Exchange(ref _cts, null);
        CancelSafe(cts);
        cts?.Dispose();
        // Do NOT dispose DI-owned Singleton _keyboardService
        GC.SuppressFinalize(this);
    }
}

public partial class KeyDisplayInfo : ObservableObject
{
    public string KeyName { get; }
    public int VirtualKeyCode { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusColor))]
    private KeyStatus _status;

    public string StatusColor => Status switch
    {
        KeyStatus.Working => "Success",
        KeyStatus.NotTested => "TextMuted",
        KeyStatus.Stuck => "Warning",
        KeyStatus.NotResponding => "Error",
        _ => "TextMuted"
    };

    public KeyDisplayInfo(string keyName, int virtualKeyCode, KeyStatus status)
    {
        KeyName = keyName;
        VirtualKeyCode = virtualKeyCode;
        _status = status;
    }

    public override string ToString() => $"{KeyName} ({Status})";
}
