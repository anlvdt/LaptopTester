using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using System.Collections.ObjectModel;
using System.Windows;

namespace LaptopTesterPro.UI.ViewModels;

public partial class TouchpadTestViewModel : ObservableObject
{
    private readonly ITouchpadTestService? _touchpadService;
    private readonly ILocalizationService? _localization;
    private readonly IQuickTestNavigationService? _quickTestNav;

    private string L(string key) => _localization?.Get(key) ?? key;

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
        TouchpadInfo = L("touchpad.loading");
        LastGesture = L("touchpad.notDetected");
        StatusMessage = L("touchpad.clickStart");
        InitializeGestureTests();
        _ = LoadTouchpadInfoAsync();
        OnPropertyChanged(nameof(IsInQuickTestMode));
    }

    private void InitializeGestureTests()
    {
        GestureTests.Add(new GestureTestItem(L("touchpad.gestureLeftClick"), L("touchpad.gestureLeftClickDesc"), false));
        GestureTests.Add(new GestureTestItem(L("touchpad.gestureRightClick"), L("touchpad.gestureRightClickDesc"), false));
        GestureTests.Add(new GestureTestItem(L("touchpad.gestureTwoFingerScroll"), L("touchpad.gestureTwoFingerScrollDesc"), false));
        GestureTests.Add(new GestureTestItem(L("touchpad.gestureDragDrop"), L("touchpad.gestureDragDropDesc"), false));
        GestureTests.Add(new GestureTestItem(L("touchpad.gesturePinchZoom"), L("touchpad.gesturePinchZoomDesc"), false));
        GestureTests.Add(new GestureTestItem(L("touchpad.gestureThreeFingerSwipe"), L("touchpad.gestureThreeFingerSwipeDesc"), false));
    }

    private async Task LoadTouchpadInfoAsync()
    {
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
            var info = await _touchpadService.GetTouchpadInfoAsync();
            TouchpadInfo = info.DeviceName;
            TouchpadDriver = DetectTouchpadDriver(info.DeviceName);
            TouchpadManufacturer = DetectTouchpadManufacturer(info.DeviceName);
            IsPresent = info.IsPresent;
            MultiTouchSupported = info.MaxTouchPoints > 1;
            MaxTouchPoints = info.MaxTouchPoints;
            IsPrecision = info.SupportsPrecision;

            // Load detailed precision settings
            if (IsPrecision && _touchpadService is TouchpadTestService tps)
            {
                try
                {
                    var settings = await tps.GetPrecisionSettingsAsync();
                    PrecisionSettings.Clear();
                    foreach (var kvp in settings)
                    {
                        PrecisionSettings.Add(new PrecisionSettingItem(kvp.Key, kvp.Value));
                    }
                }
                catch (Exception ex) { Serilog.Log.Debug(ex, "[Touchpad] Precision settings failed"); }
            }

            if (!IsPresent)
            {
                StatusMessage = L("touchpad.noTouchpad");
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error: {ex.Message}";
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
    private void StartTest()
    {
        if (!IsPresent)
        {
            StatusMessage = L("touchpad.noTouchpadToTest");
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
        
        // Update TestResultsStore
        var status = passedCount == GestureTests.Count ? TestStatus.Passed 
                   : passedCount > 0 ? TestStatus.Warning 
                   : TestStatus.NotStarted;
        var details = $"{passedCount}/{GestureTests.Count} gesture OK";
        TestResultsStore.Instance.UpdateResult(TestNames.Touchpad, status, details);
    }

    [RelayCommand]
    private void RecordLeftClick()
    {
        if (!IsTesting) return;
        LeftClickOk = true;
        LastGesture = L("touchpad.gestureLeftClick");
        UpdateGestureTest(L("touchpad.gestureLeftClick"), true);
    }

    [RelayCommand]
    private void RecordRightClick()
    {
        if (!IsTesting) return;
        RightClickOk = true;
        LastGesture = L("touchpad.gestureRightClick");
        UpdateGestureTest(L("touchpad.gestureRightClick"), true);
    }

    [RelayCommand]
    private void RecordScroll()
    {
        if (!IsTesting) return;
        ScrollOk = true;
        TwoFingerScrollOk = true;
        LastGesture = L("touchpad.gestureTwoFingerScroll");
        UpdateGestureTest(L("touchpad.gestureTwoFingerScroll"), true);
    }

    [RelayCommand]
    private void RecordDrag()
    {
        if (!IsTesting) return;
        DragOk = true;
        LastGesture = L("touchpad.gestureDragDrop");
        UpdateGestureTest(L("touchpad.gestureDragDrop"), true);
    }

    [RelayCommand]
    private void RecordPinchZoom()
    {
        if (!IsTesting) return;
        PinchZoomOk = true;
        LastGesture = L("touchpad.gesturePinchZoom");
        UpdateGestureTest(L("touchpad.gesturePinchZoom"), true);
    }

    [RelayCommand]
    private void RecordThreeFingerSwipe()
    {
        if (!IsTesting) return;
        ThreeFingerSwipeOk = true;
        LastGesture = L("touchpad.gestureThreeFingerSwipe");
        UpdateGestureTest(L("touchpad.gestureThreeFingerSwipe"), true);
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
        _quickTestNav?.ReportTestResult(new QuickTestResult
        {
            TestType = QuickTestType.Touchpad,
            Passed = true,
            Message = L("quickTest.touchpadGood")
        });
    }
    
    [RelayCommand]
    private void ConfirmFailed()
    {
        var passedCount = GestureTests.Count(g => g.IsPassed);
        _quickTestNav?.ReportTestResult(new QuickTestResult
        {
            TestType = QuickTestType.Touchpad,
            Passed = false,
            Message = passedCount > 0 ? $"{passedCount}/{GestureTests.Count} gesture OK" : L("quickTest.hasIssue")
        });
    }
    
    [RelayCommand]
    private void SkipTest()
    {
        _quickTestNav?.ReportTestResult(new QuickTestResult
        {
            TestType = QuickTestType.Touchpad,
            Skipped = true,
            Message = L("quickTest.skip")
        });
    }

    public void AddTouchPoint(Point point)
    {
        if (!IsTesting) return;
        TouchPoints.Add(point);
        TouchCount++;
    }

    private void UpdateGestureTest(string name, bool passed)
    {
        var test = GestureTests.FirstOrDefault(g => g.Name == name);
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
            TestResultsStore.Instance.UpdateResult(TestNames.Touchpad, TestStatus.Passed, 
                $"{GestureTests.Count}/{GestureTests.Count} gesture OK");
        }
    }

    private void ResetGestureTests()
    {
        foreach (var test in GestureTests)
        {
            test.IsPassed = false;
        }
    }
}

public partial class GestureTestItem : ObservableObject
{
    public string Name { get; }
    public string Description { get; }

    [ObservableProperty]
    private bool _isPassed;

    public string StatusIcon => IsPassed ? "✓" : "○";
    public string StatusColor => IsPassed ? "Success" : "TextMuted";

    public GestureTestItem(string name, string description, bool isPassed)
    {
        Name = name;
        Description = description;
        _isPassed = isPassed;
    }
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
}
