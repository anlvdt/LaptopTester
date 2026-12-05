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
        
        StatusMessage = L("keyboard.startPrompt");
        InitializeKeyDisplay();
        
        // Notify UI about quick test mode
        OnPropertyChanged(nameof(IsInQuickTestMode));
    }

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

    [RelayCommand]
    private async Task StartTestAsync()
    {
        if (IsTesting) return;

        IsTesting = true;
        _cts = new CancellationTokenSource();
        StartTime = DateTime.Now;
        StatusMessage = L("keyboard.testing");

        // Reset all keys
        foreach (var key in Keys)
        {
            key.Status = KeyStatus.NotTested;
        }

        // Start timer
        _ = UpdateTimerAsync(_cts.Token);

        try
        {
            await _keyboardService.StartTestAsync(_cts.Token);
        }
        catch (OperationCanceledException)
        {
            // Test stopped
        }
        finally
        {
            IsTesting = false;
            // Cancellation is a terminal lifecycle transition. Do not let the
            // async continuation overwrite StopTest's Warning with Running.
            UpdateReport(allowRunningStatus: false);
        }
    }

    [RelayCommand]
    private void StopTest()
    {
        _cts?.Cancel();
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
        // leaves the page. Keep its measured progress, but surface it as an
        // incomplete warning so reports cannot imply that a background test
        // is still active indefinitely.
        if (TestedKeys > 0 && TestedKeys < TotalKeys)
        {
            TestResultsStore.Instance.UpdateResult(
                TestNames.Keyboard,
                TestStatus.Warning,
                StatusMessage);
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
    
    [RelayCommand]
    private void ConfirmPassed()
    {
        _quickTestNav?.ReportTestResult(new QuickTestResult
        {
            TestType = QuickTestType.Keyboard,
            Passed = true,
            Message = L("quickTest.keyboardGood")
        });
    }
    
    [RelayCommand]
    private void ConfirmFailed()
    {
        _quickTestNav?.ReportTestResult(new QuickTestResult
        {
            TestType = QuickTestType.Keyboard,
            Passed = false,
            Message = FailedKeys > 0 ? string.Format(L("quickTest.keysFailed"), FailedKeys) : L("quickTest.hasIssue")
        });
    }
    
    [RelayCommand]
    private void SkipTest()
    {
        _quickTestNav?.ReportTestResult(new QuickTestResult
        {
            TestType = QuickTestType.Keyboard,
            Skipped = true,
            Message = L("quickTest.skip")
        });
    }

    private void OnKeyTested(object? sender, KeyTestResult result)
    {
        System.Windows.Application.Current?.Dispatcher?.Invoke(() =>
        {
            var keyDisplay = Keys.FirstOrDefault(k => k.VirtualKeyCode == result.VirtualKeyCode);
            if (keyDisplay != null)
            {
                keyDisplay.Status = result.Status;
            }

            LastKeyPressed = result.KeyName;
            UpdateReport();
        });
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

        // N-Key assessment in plain Vietnamese
        NKeyAssessment = MaxSimultaneousKeys switch
        {
            >= 6 => L("keyboard.nkeyGood"),      // "Tốt"
            >= 3 => L("keyboard.nkeyAverage"),    // "Trung bình"
            > 0 => L("keyboard.nkeyPoor"),        // "Có thể bị mất phím"
            _ => ""
        };

        if (TestedKeys == TotalKeys)
        {
            StatusMessage = FailedKeys == 0 
                ? $"✓ {L("keyboard.allWorking")}" 
                : $"⚠ {string.Format(L("keyboard.someIssues"), FailedKeys)}";
            _cts?.Cancel();
            
            // Update TestResultsStore
            var status = FailedKeys == 0 ? TestStatus.Passed : TestStatus.Failed;
            var details = FailedKeys == 0 
                ? string.Format(L("keyboard.keysOk"), WorkingKeys, TotalKeys)
                : string.Format(L("keyboard.keysFailed"), FailedKeys);
            TestResultsStore.Instance.UpdateResult(TestNames.Keyboard, status, details);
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
        while (!ct.IsCancellationRequested && StartTime.HasValue)
        {
            ElapsedTime = DateTime.Now - StartTime.Value;
            await Task.Delay(100, ct).ConfigureAwait(false);
        }
    }

    public void Dispose()
    {
        _keyboardService.KeyTested -= OnKeyTested;
        _cts?.Cancel();
        _cts?.Dispose();
        if (_keyboardService is IDisposable disposable)
        {
            disposable.Dispose();
        }
        GC.SuppressFinalize(this);
    }
}

public partial class KeyDisplayInfo : ObservableObject
{
    public string KeyName { get; }
    public int VirtualKeyCode { get; }

    [ObservableProperty]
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
}
