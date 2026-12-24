using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using System.Collections.ObjectModel;
using System.Windows;

namespace LaptopTesterPro.UI.ViewModels;

public partial class TouchpadTestViewModel : ObservableObject, IDisposable
{
    private readonly ITouchpadTestService? _touchpadService;
    private readonly ILocalizationService? _localization;
    private readonly IQuickTestNavigationService? _quickTestNav;
    private Dictionary<string, string>? _rawPrecisionSettings;
    private bool _disposed;
    private MissingDriverDevice? _missingDriver;
    internal Func<MissingDriverDevice?>? MissingDriverLookup { get; set; }

    private string L(string key) => _localization?.Get(key) ?? key;

    private string LOr(string key, string fallback)
    {
        var value = _localization?.Get(key);
        return !string.IsNullOrEmpty(value) && !string.Equals(value, key, StringComparison.Ordinal)
            ? value
            : fallback;
    }

    [ObservableProperty]
    private bool _isTesting;

    [ObservableProperty]
    private string _touchpadInfo = "";

    [ObservableProperty]
    private string _touchpadDriver = "---";

    [ObservableProperty]
    private string _touchpadManufacturer = "---";

    [ObservableProperty]
    private bool _isPresent;

    [ObservableProperty]
    private bool _multiTouchSupported;

    [ObservableProperty]
    private int _maxTouchPoints;

    [ObservableProperty]
    private bool _isPrecision;

    [ObservableProperty]
    private bool _leftClickOk;

    [ObservableProperty]
    private bool _rightClickOk;

    [ObservableProperty]
    private bool _scrollOk;

    [ObservableProperty]
    private bool _dragOk;

    [ObservableProperty]
    private bool _pinchZoomOk;

    [ObservableProperty]
    private bool _twoFingerScrollOk;

    [ObservableProperty]
    private bool _threeFingerSwipeOk;

    [ObservableProperty]
    private int _touchCount;

    [ObservableProperty]
    private string _lastGesture = "";

    [ObservableProperty]
    private string _statusMessage = "";

    public ObservableCollection<Point> TouchPoints { get; } = new();
    public ObservableCollection<GestureTestItem> GestureTests { get; } = new();
    public ObservableCollection<PrecisionSettingItem> PrecisionSettings { get; } = new();

    // Quick Test Mode
    public bool IsInQuickTestMode => _quickTestNav?.IsInQuickTestMode == true && _quickTestNav?.CurrentTestType == QuickTestType.Touchpad;

    public TouchpadTestViewModel() : this(null, null, null) { }

    public TouchpadTestViewModel(ITouchpadTestService? touchpadService, ILocalizationService? localization = null, IQuickTestNavigationService? quickTestNav = null)
    {
        _touchpadService = touchpadService;
        _localization = localization;
        _quickTestNav = quickTestNav;
        if (_quickTestNav != null)
        {
            _quickTestNav.NavigateToTestRequested += OnQuickTestNavigationChanged;
            _quickTestNav.NavigateBackToWizardRequested += OnQuickTestNavigationChanged;
        }
        if (_localization != null)
        {
            _localization.LanguageChanged += OnLanguageChanged;
        }

        TouchpadInfo = L("touchpad.loading");
        LastGesture = L("touchpad.notDetected");
        StatusMessage = L("touchpad.clickStart");
        InitializeGestureTests();
        _ = LoadTouchpadInfoAsync();
        OnPropertyChanged(nameof(IsInQuickTestMode));
    }

    private void OnQuickTestNavigationChanged(object? sender, EventArgs e) =>
        OnPropertyChanged(nameof(IsInQuickTestMode));

    private void InitializeGestureTests()
    {
        GestureTests.Add(new GestureTestItem("LeftClick", L("touchpad.gestureLeftClick"), L("touchpad.gestureLeftClickDesc"), false));
        GestureTests.Add(new GestureTestItem("RightClick", L("touchpad.gestureRightClick"), L("touchpad.gestureRightClickDesc"), false));
        GestureTests.Add(new GestureTestItem("TwoFingerScroll", L("touchpad.gestureTwoFingerScroll"), L("touchpad.gestureTwoFingerScrollDesc"), false));
        GestureTests.Add(new GestureTestItem("DragDrop", L("touchpad.gestureDragDrop"), L("touchpad.gestureDragDropDesc"), false));
        GestureTests.Add(new GestureTestItem("PinchZoom", L("touchpad.gesturePinchZoom"), L("touchpad.gesturePinchZoomDesc"), false));
        GestureTests.Add(new GestureTestItem("ThreeFingerSwipe", L("touchpad.gestureThreeFingerSwipe"), L("touchpad.gestureThreeFingerSwipeDesc"), false));
    }

    private Task RunOnUiAsync(Action action)
    {
        if (_disposed) return Task.CompletedTask;
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher != null &&
            !dispatcher.HasShutdownStarted &&
            !dispatcher.HasShutdownFinished &&
            !dispatcher.CheckAccess())
        {
            return dispatcher.InvokeAsync(() =>
            {
                if (!_disposed) action();
            }).Task;
        }

        if (dispatcher == null || dispatcher.CheckAccess())
            action();
        return Task.CompletedTask;
    }

    private Task LoadTouchpadInfoAsync() => LoadTouchpadInfoAsync(forceRefresh: false);

    private async Task LoadTouchpadInfoAsync(bool forceRefresh)
    {
        if (_disposed) return;
        if (_touchpadService == null)
        {
            TouchpadInfo = L("touchpad.serviceError");
            TouchpadDriver = "---";
            TouchpadManufacturer = "---";
            IsPresent = false;
            MultiTouchSupported = false;
            MaxTouchPoints = 0;
            IsPrecision = false;
            StatusMessage = L("touchpad.serviceError");
            return;
        }

        try
        {
            var info = forceRefresh && _touchpadService is TouchpadTestService concreteTp
                ? await concreteTp.GetTouchpadInfoAsync(forceRefresh: true)
                : await _touchpadService.GetTouchpadInfoAsync();
            if (_disposed) return;

            var missingDriver = !info.IsPresent
                ? (MissingDriverLookup?.Invoke() ?? (_touchpadService as TouchpadTestService)?.LastMissingDriver)
                : null;
            var driver = info.IsPresent ? DetectTouchpadDriver(info.DeviceName) : L("common.noDriver");
            var mfgInput = info.IsPresent ? info.DeviceName : (missingDriver?.DeviceName ?? "");
            var manufacturer = DetectTouchpadManufacturer(mfgInput);
            if (!info.IsPresent && manufacturer == "Unknown")
                manufacturer = "---";
            var multiTouch = info.MaxTouchPoints > 1;
            Dictionary<string, string>? settings = null;

            // Load detailed precision settings
            if (info.SupportsPrecision && _touchpadService is TouchpadTestService tps)
            {
                try
                {
                    settings = await tps.GetPrecisionSettingsAsync();
                }
                catch (Exception ex) { Serilog.Log.Debug(ex, "[Touchpad] Precision settings failed"); }
            }

            if (_disposed) return;

            await RunOnUiAsync(() =>
            {
                _missingDriver = missingDriver;
                IsPresent = info.IsPresent;
                MultiTouchSupported = multiTouch;
                MaxTouchPoints = info.MaxTouchPoints;
                IsPrecision = info.SupportsPrecision;

                if (info.IsPresent)
                {
                    TouchpadInfo = info.DeviceName;
                    TouchpadDriver = driver;
                    TouchpadManufacturer = manufacturer;
                }
                else if (missingDriver != null)
                {
                    TouchpadInfo = missingDriver.DeviceName;
                    TouchpadDriver = string.Format(L("common.noDriverCode"), missingDriver.ErrorCode);
                    TouchpadManufacturer = manufacturer;
                    StatusMessage = $"⚠ {string.Format(L("touchpad.noDriverWarning"), missingDriver.DeviceName, missingDriver.ErrorCode)}";
                }
                else
                {
                    TouchpadInfo = L("touchpad.notDetected");
                    TouchpadDriver = L("common.noDriver");
                    TouchpadManufacturer = "---";
                    StatusMessage = $"⚠ {L("touchpad.noTouchpadOrDriver")}";
                }

                if (settings != null)
                {
                    _rawPrecisionSettings = settings;
                    PopulatePrecisionSettings(settings);
                }
            });
        }
        catch (Exception ex)
        {
            await RunOnUiAsync(() => StatusMessage = $"Error: {ex.Message}");
        }
    }

    private static string DetectTouchpadDriver(string deviceName)
    {
        var upperName = deviceName.ToUpperInvariant();
        if (upperName.Contains("SYNAPTICS")) return "Synaptics HID Driver";
        if (upperName.Contains("ELAN")) return "ELAN Input Device Driver";
        if (upperName.Contains("ALPS")) return "Alps Pointing Device Driver";
        if (upperName.Contains("PRECISION")) return "Windows Precision Driver";
        if (upperName.Contains("I2C")) return "I2C HID Device Driver";
        return "HID-compliant Driver";
    }

    private static string DetectTouchpadManufacturer(string deviceName)
    {
        var upperName = deviceName.ToUpperInvariant();
        if (upperName.Contains("SYNAPTICS")) return "Synaptics";
        if (upperName.Contains("ELAN")) return "ELAN Microelectronics";
        if (upperName.Contains("ALPS")) return "Alps Electric";
        if (upperName.Contains("CYPRESS")) return "Cypress Semiconductor";
        if (upperName.Contains("GOODIX")) return "Goodix Technology";
        return "Unknown";
    }

    [RelayCommand]
    private Task RefreshTouchpadAsync() => LoadTouchpadInfoAsync(forceRefresh: true);

    private CrossVerificationResult BuildTouchpadVerification(bool primaryPassed)
    {
        var missing = _missingDriver ?? MissingDriverLookup?.Invoke() ?? (_touchpadService as TouchpadTestService)?.LastMissingDriver;
        return PerTestCrossVerifier.VerifyGenericDevice(
            TestNames.Touchpad,
            "Touchpad",
            primaryPassed: primaryPassed,
            pnpHasDriverError: missing != null,
            driverErrorSummary: missing != null ? $"{missing.DeviceName} (Code {missing.ErrorCode})" : null);
    }

    [RelayCommand]
    private void StartTest()
    {
        if (!IsPresent)
        {
            var missing = _missingDriver ?? MissingDriverLookup?.Invoke() ?? (_touchpadService as TouchpadTestService)?.LastMissingDriver;
            if (missing != null)
            {
                StatusMessage = $"⚠ {string.Format(L("touchpad.noDriverWarning"), missing.DeviceName, missing.ErrorCode)}";
                TestResultsStore.Instance.UpdateResult(
                    TestNames.Touchpad,
                    TestStatus.Warning,
                    $"{missing.DeviceName} (Code {missing.ErrorCode})",
                    TestSource.Manual,
                    BuildTouchpadVerification(false));
            }
            else
            {
                StatusMessage = $"⚠ {L("touchpad.noTouchpadOrDriver")}";
                TestResultsStore.Instance.UpdateResult(
                    TestNames.Touchpad,
                    TestStatus.Failed,
                    L("touchpad.noTouchpadOrDriver"),
                    TestSource.Manual,
                    BuildTouchpadVerification(false));
            }
            return;
        }

        IsTesting = true;
        TouchPoints.Clear();
        TouchCount = 0;
        ResetGestureTests();
        LastGesture = L("touchpad.waiting");
        StatusMessage = L("touchpad.moveFinger");
    }

    [RelayCommand]
    private void StopTest()
    {
        IsTesting = false;
        var passedCount = GestureTests.Count(g => g.IsPassed);
        StatusMessage = string.Format(L("touchpad.testStopped"), passedCount, GestureTests.Count);

        if (!IsPresent)
        {
            var missing = _missingDriver ?? MissingDriverLookup?.Invoke() ?? (_touchpadService as TouchpadTestService)?.LastMissingDriver;
            var absentStatus = missing != null ? TestStatus.Warning : TestStatus.Failed;
            var absentDetails = missing != null
                ? $"{missing.DeviceName} (Code {missing.ErrorCode})"
                : L("touchpad.noTouchpadOrDriver");
            TestResultsStore.Instance.UpdateResult(
                TestNames.Touchpad,
                absentStatus,
                absentDetails,
                TestSource.Manual,
                BuildTouchpadVerification(false));
            return;
        }

        // Update TestResultsStore
        var status = passedCount == GestureTests.Count ? TestStatus.Passed
                   : passedCount > 0 ? TestStatus.Warning
                   : TestStatus.NotStarted;
        var details = $"{passedCount}/{GestureTests.Count} gesture OK";
        TestResultsStore.Instance.UpdateResult(
            TestNames.Touchpad,
            status,
            details,
            TestSource.Manual,
            BuildTouchpadVerification(status == TestStatus.Passed));
    }

    [RelayCommand]
    private void RecordLeftClick()
    {
        if (!IsTesting) return;
        LeftClickOk = true;
        LastGesture = L("touchpad.gestureLeftClick");
        UpdateGestureTest("LeftClick", true);
    }

    [RelayCommand]
    private void RecordRightClick()
    {
        if (!IsTesting) return;
        RightClickOk = true;
        LastGesture = L("touchpad.gestureRightClick");
        UpdateGestureTest("RightClick", true);
    }

    [RelayCommand]
    private void RecordScroll()
    {
        if (!IsTesting) return;
        ScrollOk = true;
        TwoFingerScrollOk = true;
        LastGesture = L("touchpad.gestureTwoFingerScroll");
        UpdateGestureTest("TwoFingerScroll", true);
    }

    [RelayCommand]
    private void RecordDrag()
    {
        if (!IsTesting) return;
        DragOk = true;
        LastGesture = L("touchpad.gestureDragDrop");
        UpdateGestureTest("DragDrop", true);
    }

    [RelayCommand]
    private void RecordPinchZoom()
    {
        if (!IsTesting) return;
        PinchZoomOk = true;
        LastGesture = L("touchpad.gesturePinchZoom");
        UpdateGestureTest("PinchZoom", true);
    }

    [RelayCommand]
    private void RecordThreeFingerSwipe()
    {
        if (!IsTesting) return;
        ThreeFingerSwipeOk = true;
        LastGesture = L("touchpad.gestureThreeFingerSwipe");
        UpdateGestureTest("ThreeFingerSwipe", true);
    }

    [RelayCommand]
    private void ClearTouchPoints()
    {
        TouchPoints.Clear();
        TouchCount = 0;
    }

    [RelayCommand]
    private void ResetTest()
    {
        StopTest();
        ResetGestureTests();
        LeftClickOk = false;
        RightClickOk = false;
        ScrollOk = false;
        DragOk = false;
        PinchZoomOk = false;
        TwoFingerScrollOk = false;
        ThreeFingerSwipeOk = false;
        TouchPoints.Clear();
        TouchCount = 0;
        LastGesture = L("touchpad.notDetected");
        StatusMessage = L("touchpad.clickStart");
    }

    [RelayCommand]
    private void ConfirmPassed()
    {
        var msg = L("quickTest.touchpadGood");
        TestResultsStore.Instance.UpdateResult(
            TestNames.Touchpad,
            TestStatus.Passed,
            msg,
            TestSource.Manual,
            BuildTouchpadVerification(true));
        _quickTestNav?.ReportTestResult(new QuickTestResult
        {
            TestType = QuickTestType.Touchpad,
            Passed = true,
            Message = msg
        });
    }

    [RelayCommand]
    private void ConfirmFailed()
    {
        var passedCount = GestureTests.Count(g => g.IsPassed);
        var msg = passedCount > 0 ? $"{passedCount}/{GestureTests.Count} gesture OK" : L("quickTest.hasIssue");
        var missing = _missingDriver ?? MissingDriverLookup?.Invoke() ?? (_touchpadService as TouchpadTestService)?.LastMissingDriver;
        var status = missing != null ? TestStatus.Warning : TestStatus.Failed;
        TestResultsStore.Instance.UpdateResult(
            TestNames.Touchpad,
            status,
            msg,
            TestSource.Manual,
            BuildTouchpadVerification(false));
        _quickTestNav?.ReportTestResult(new QuickTestResult
        {
            TestType = QuickTestType.Touchpad,
            Passed = false,
            Message = msg
        });
    }

    [RelayCommand]
    private void SkipTest()
    {
        var msg = L("quickTest.skip");
        TestResultsStore.Instance.UpdateResult(TestNames.Touchpad, TestStatus.Skipped, msg, TestSource.Manual);
        _quickTestNav?.ReportTestResult(new QuickTestResult
        {
            TestType = QuickTestType.Touchpad,
            Skipped = true,
            Message = msg
        });
    }

    public void AddTouchPoint(Point point)
    {
        if (!IsTesting) return;
        TouchPoints.Add(point);
        TouchCount++;
    }

    private void UpdateGestureTest(string keyOrName, bool passed)
    {
        var test = GestureTests.FirstOrDefault(g => g.Key == keyOrName || g.Name == keyOrName);
        if (test != null)
        {
            test.IsPassed = passed;
        }

        // Check if all tests passed
        if (GestureTests.All(g => g.IsPassed))
        {
            StatusMessage = L("touchpad.allWorking");
            IsTesting = false;

            // Update TestResultsStore
            TestResultsStore.Instance.UpdateResult(
                TestNames.Touchpad,
                TestStatus.Passed,
                $"{GestureTests.Count}/{GestureTests.Count} gesture OK",
                TestSource.Manual,
                BuildTouchpadVerification(true));
        }
    }

    private void ResetGestureTests()
    {
        foreach (var test in GestureTests)
        {
            test.IsPassed = false;
        }
    }

    private void OnLanguageChanged()
    {
        if (_disposed || _rawPrecisionSettings == null) return;
        _ = RunOnUiAsync(() =>
        {
            if (_rawPrecisionSettings != null)
                PopulatePrecisionSettings(_rawPrecisionSettings);
        });
    }

    private void PopulatePrecisionSettings(Dictionary<string, string> settings)
    {
        PrecisionSettings.Clear();
        foreach (var kvp in settings)
        {
            PrecisionSettings.Add(new PrecisionSettingItem(
                LocalizePrecisionSettingName(kvp.Key),
                LocalizePrecisionSettingValue(kvp.Value)));
        }
    }

    private string LocalizePrecisionSettingName(string key) => key switch
    {
        "PrecisionTouchpad" => LOr("touchpad.setting.precisionTouchpad", "Precision Touchpad"),
        "PalmRejectionLevel" => LOr("touchpad.setting.palmRejectionLevel", "Palm Rejection Level"),
        "TapToClick" => LOr("touchpad.setting.tapToClick", "Tap to Click"),
        "TwoFingerTap" => LOr("touchpad.setting.twoFingerTap", "Two-Finger Tap"),
        "ThreeFingerTap" => LOr("touchpad.setting.threeFingerTap", "Three-Finger Tap"),
        "TwoFingerScroll" => LOr("touchpad.setting.twoFingerScroll", "Two-Finger Scroll"),
        "PinchZoom" => LOr("touchpad.setting.pinchZoom", "Pinch to Zoom"),
        "ThreeFingerGestures" => LOr("touchpad.setting.threeFingerGestures", "Three-Finger Gestures"),
        "FourFingerGestures" => LOr("touchpad.setting.fourFingerGestures", "Four-Finger Gestures"),
        "CursorSpeed" => LOr("touchpad.setting.cursorSpeed", "Cursor Speed"),
        _ => key
    };

    private string LocalizePrecisionSettingValue(string value) => value switch
    {
        "Supported" => LOr("touchpad.value.supported", value),
        "Not Available" => LOr("touchpad.value.notAvailable", value),
        "Error Reading Settings" => LOr("touchpad.value.errorReading", value),
        "Enabled" => LOr("touchpad.value.enabled", value),
        "Disabled" => LOr("touchpad.value.disabled", value),
        "Default" => LOr("touchpad.value.default", value),
        "Most Sensitive" => LOr("touchpad.value.mostSensitive", value),
        "High Sensitivity" => LOr("touchpad.value.highSensitivity", value),
        "Medium Sensitivity" => LOr("touchpad.value.mediumSensitivity", value),
        "Low Sensitivity" => LOr("touchpad.value.lowSensitivity", value),
        _ => value
    };

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_quickTestNav != null)
        {
            _quickTestNav.NavigateToTestRequested -= OnQuickTestNavigationChanged;
            _quickTestNav.NavigateBackToWizardRequested -= OnQuickTestNavigationChanged;
        }
        if (_localization != null)
        {
            _localization.LanguageChanged -= OnLanguageChanged;
        }
        GC.SuppressFinalize(this);
    }
}

public partial class GestureTestItem : ObservableObject
{
    public string Key { get; }
    public string Name { get; }
    public string Description { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusIcon))]
    [NotifyPropertyChangedFor(nameof(StatusColor))]
    private bool _isPassed;

    public string StatusIcon => IsPassed ? "✓" : "○";
    public string StatusColor => IsPassed ? "Success" : "TextMuted";

    public GestureTestItem(string name, string description, bool isPassed)
        : this(name, name, description, isPassed)
    {
    }

    public GestureTestItem(string key, string name, string description, bool isPassed)
    {
        Key = key;
        Name = name;
        Description = description;
        _isPassed = isPassed;
    }

    public override string ToString() => $"{Name} — {Description} ({StatusIcon})";
}

public class PrecisionSettingItem
{
    public string Name { get; }
    public string Value { get; }

    public PrecisionSettingItem(string name, string value)
    {
        Name = name;
        Value = value;
    }

    public override string ToString() => $"{Name}: {Value}";
}
