using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Media;

namespace LaptopTesterPro.UI.ViewModels;

public partial class DisplayTestViewModel : ObservableObject, IDisposable
{
    private readonly IDisplayTestService? _displayService;
    private readonly ILocalizationService? _localization;
    private readonly IQuickTestNavigationService? _quickTestNav;
    private readonly Func<DisplaySessionContext> _displaySessionProvider;
    private bool _disposed;
    private DisplayInfo? _primaryDisplay;
    private PanelProvenanceStatus _provenanceStatus = PanelProvenanceStatus.InsufficientData;
    private bool _isBasicOrErrorGpu;
    internal Func<bool>? GpuDriverErrorLookup { get; set; }

    private string L(string key) => _localization?.Get(key) ?? key;
    // Rebuilds code-built text when the language changes (P2-04).
    private LocalizedTextTracker? _texts;
    private LocalizedTextTracker Texts => _texts ??= new LocalizedTextTracker(_localization);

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

    [ObservableProperty]
    private bool _isFullScreenTest;

    [ObservableProperty]
    private Brush _testColor = Brushes.Red;

    [ObservableProperty]
    private int _currentColorIndex;

    [ObservableProperty]
    private string _currentColorName = "";

    [ObservableProperty]
    private bool _isDeadPixelTest;

    [ObservableProperty]
    private int _gridSize = 10;

    [ObservableProperty]
    private string _resolution = "";

    [ObservableProperty]
    private string _resolutionLabel = "";

    [ObservableProperty]
    private string _refreshRate = "";

    [ObservableProperty]
    private string _aspectRatio = "";

    [ObservableProperty]
    private string _brightness = "";

    [ObservableProperty]
    private string _displayName = "";

    [ObservableProperty]
    private int _bitsPerPixel;

    [ObservableProperty]
    private bool _deadPixelFound;

    [ObservableProperty]
    private int _deadPixelCount;

    [ObservableProperty]
    private string _statusMessage = "";

    // Panel type detection
    [ObservableProperty]
    private string _panelType = "";

    [ObservableProperty]
    private string _panelManufacturer = "";

    [ObservableProperty]
    private string _panelWarning = "";

    [ObservableProperty]
    private bool _hasPanelInfo;

    [ObservableProperty]
    private string _qualitySummary = "";

    [ObservableProperty]
    private bool _hasQuality;

    [ObservableProperty]
    private string _provenanceSummary = "";

    [ObservableProperty]
    private bool _hasProvenance;

    // Dead pixel test info from service
    [ObservableProperty]
    private string _deadPixelTestHint = "";

    public ObservableCollection<DisplayInfoDisplay> Displays { get; } = new();

    // Quick Test Mode
    public bool IsInQuickTestMode => _quickTestNav?.IsInQuickTestMode == true && _quickTestNav?.CurrentTestType == QuickTestType.Display;

    private (Brush Color, string Key)[] _testColorKeys = null!;

    public DisplayTestViewModel() : this(null, null, null, null) { }

    public DisplayTestViewModel(
        IDisplayTestService? displayService,
        ILocalizationService? localization = null,
        IQuickTestNavigationService? quickTestNav = null,
        Func<DisplaySessionContext>? displaySessionProvider = null)
    {
        _displayService = displayService;
        _localization = localization;
        _quickTestNav = quickTestNav;
        _displaySessionProvider = displaySessionProvider ?? (() => VmDetectionService.CurrentDisplaySession);

        // Initialize with localized strings
        Texts.Set(nameof(Resolution), () => L("display.loading"), v => Resolution = v);
        Texts.Set(nameof(RefreshRate), () => L("display.loading"), v => RefreshRate = v);
        Texts.Set(nameof(Brightness), () => L("display.loading"), v => Brightness = v);
        Texts.Set(nameof(DisplayName), () => L("display.loading"), v => DisplayName = v);
        Texts.Set(nameof(StatusMessage), () => L("display.selectTest"), v => StatusMessage = v);
        Texts.Set(nameof(CurrentColorName), () => L("display.colorRed"), v => CurrentColorName = v);

        // Initialize color keys
        var midGray = new SolidColorBrush(Color.FromRgb(128, 128, 128));
        midGray.Freeze();
        _testColorKeys = new (Brush, string)[]
        {
            (Brushes.Red, "display.colorRed"),
            (Brushes.Green, "display.colorGreen"),
            (Brushes.Blue, "display.colorBlue"),
            (Brushes.White, "display.colorWhite"),
            (Brushes.Black, "display.colorBlack"),
            (Brushes.Yellow, "display.colorYellow"),
            (Brushes.Cyan, "display.colorCyan"),
            (Brushes.Magenta, "display.colorMagenta"),
            (Brushes.Gray, "display.colorGray"),
            (midGray, "display.colorGray")
        };

        _ = LoadDisplayInfoAsync();
    }

    private async Task LoadDisplayInfoAsync()
    {
        if (_disposed) return;
        try
        {
            if (_displayService == null)
            {
                Texts.Set(nameof(StatusMessage), () => string.Format(L("common.serviceUnavailable"), "Display"), v => StatusMessage = v);
                return;
            }

            await RunOnUiAsync(() =>
            {
                HasPanelInfo = false;
                Texts.Set(nameof(PanelManufacturer), () => "", v => PanelManufacturer = v);
                Texts.Set(nameof(PanelType), () => "", v => PanelType = v);
                PanelWarning = "";
                HasQuality = false;
                Texts.Set(nameof(QualitySummary), () => "", v => QualitySummary = v);
                HasProvenance = false;
                Texts.Set(nameof(ProvenanceSummary), () => "", v => ProvenanceSummary = v);
                Texts.Set(nameof(DisplayName), () => L("display.loading"), v => DisplayName = v);
                Texts.Set(nameof(Resolution), () => L("display.loading"), v => Resolution = v);
                Texts.Set(nameof(ResolutionLabel), () => "", v => ResolutionLabel = v);
                AspectRatio = "";
                Texts.Set(nameof(RefreshRate), () => L("display.loading"), v => RefreshRate = v);
                BitsPerPixel = 0;
                Texts.Set(nameof(Brightness), () => L("display.loading"), v => Brightness = v);
            });

            var displays = await _displayService.GetAllDisplaysAsync();
            if (_disposed) return;

            var dpColors = DisplayTestService.GetDeadPixelTestColors();
            var dpHint = string.Join("\n", dpColors.Select(c => $"● {c.ColorName}: {c.Instruction}"));
            var primary = displays.FirstOrDefault(d => d.IsPrimary) ?? displays.FirstOrDefault();
            DisplaySessionContext? session = primary != null ? _displaySessionProvider() : null;
            bool isBasicOrErrorGpu = primary?.Name?.Contains("Microsoft Basic", StringComparison.OrdinalIgnoreCase) == true;
            if (!isBasicOrErrorGpu && _displayService is DisplayTestService)
            {
                isBasicOrErrorGpu = await Task.Run(ProbeGpuBasicOrError, CancellationToken.None);
            }

            await RunOnUiAsync(() =>
            {
                _primaryDisplay = primary;
                _isBasicOrErrorGpu = isBasicOrErrorGpu;
                _provenanceStatus = PanelProvenanceStatus.InsufficientData;
                Displays.Clear();
                foreach (var display in displays)
                {
                    Displays.Add(new DisplayInfoDisplay(
                        display.Name,
                        display.Width,
                        display.Height,
                        display.RefreshRate,
                        display.BitsPerPixel,
                        display.IsPrimary
                    ));
                }

                if (primary != null && session.HasValue)
                {
                    var sessionContext = session.Value;
                    Texts.Set(nameof(DisplayName), () => primary.Name, v => DisplayName = v);
                    Texts.Set(nameof(Resolution), () => $"{primary.Width} x {primary.Height}", v => Resolution = v);
                    AspectRatio = GetAspectRatio(primary.Width, primary.Height);
                    Texts.Set(nameof(RefreshRate), () => $"{primary.RefreshRate} Hz", v => RefreshRate = v);
                    BitsPerPixel = primary.BitsPerPixel;
                    Texts.Set(nameof(Brightness), () => "N/A", v => Brightness = v);

                    var provenance = PanelProvenanceEvaluator.Evaluate(
                        primary,
                        sessionContext.IsVirtualMachine,
                        sessionContext.IsRemoteSession);
                    _provenanceStatus = provenance.Status;
                    Texts.Set(nameof(ProvenanceSummary), () => BuildProvenanceSummary(provenance, sessionContext), v => ProvenanceSummary = v);
                    HasProvenance = true;

                    var hasPanelIdentity = PanelProvenanceEvaluator.HasIdentity(primary.Panel);
                    var canEvaluatePhysicalPanel = !sessionContext.IsVirtualMachine &&
                                                   !sessionContext.IsRemoteSession &&
                                                   hasPanelIdentity &&
                                                   provenance.Status == PanelProvenanceStatus.IdentityDetected;
                    Texts.Set(nameof(ResolutionLabel), () => sessionContext.IsVirtualMachine
                        ? L("display.resolution.virtual")
                        : sessionContext.IsRemoteSession
                            ? L("display.resolution.remote")
                            : hasPanelIdentity
                                ? GetResolutionLabel(primary.Panel!.NativeWidth > 0 ? primary.Panel.NativeWidth : primary.Width,
                                    primary.Panel.NativeHeight > 0 ? primary.Panel.NativeHeight : primary.Height)
                                : L("display.resolution.outputMode"), v => ResolutionLabel = v);

                    if (canEvaluatePhysicalPanel)
                    {
                        var quality = DisplayQualityEvaluator.Evaluate(primary);
                        Texts.Set(nameof(QualitySummary), () => BuildQualitySummary(quality), v => QualitySummary = v);
                        HasQuality = true;
                    }

                    // Panel info from EDID
                    if (primary.Panel != null && hasPanelIdentity && !sessionContext.IsVirtualMachine && !sessionContext.IsRemoteSession)
                    {
                        var panel = primary.Panel;
                        HasPanelInfo = true;
                        Texts.Set(nameof(PanelManufacturer), () => BuildPanelSummary(panel), v => PanelManufacturer = v);
                        Texts.Set(nameof(PanelType), () => ResolveDisplayPanelLabel(panel, L("display.unknownPanel"), L("display.panelWithVendor")), v => PanelType = v);
                        PanelWarning = primary.PanelWarning ?? "";
                    }
                }

                DeadPixelTestHint = dpHint;
            });
        }
        catch (Exception ex)
        {
            await RunOnUiAsync(() => StatusMessage = $"Error: {ex.Message}");
        }
    }

    public void Dispose()
    {
        _texts?.Dispose();
        _disposed = true;
        GC.SuppressFinalize(this);
    }

    internal static string ResolveDisplayPanelLabel(PanelInfo? panel, string unknownFallback,
        string vendorOnlyFormat = "Panel ({0})")
    {
        if (panel == null) return unknownFallback;
        if (!string.IsNullOrWhiteSpace(panel.PanelType) &&
            !string.Equals(panel.PanelType, "Unknown", StringComparison.OrdinalIgnoreCase))
            return panel.PanelType.Trim();

        if (!string.IsNullOrWhiteSpace(panel.ManufacturerName))
            // Vendor known but panel technology unknown: don't guess "LCD" — it may be OLED (P3-16).
            return string.Format(vendorOnlyFormat, ShortenPanelVendor(panel.ManufacturerName));

        return unknownFallback;
    }

    internal static string ShortenPanelVendor(string? manufacturer)
    {
        if (string.IsNullOrWhiteSpace(manufacturer)) return "";
        var m = manufacturer.Trim();
        if (m.Contains("BOE", StringComparison.OrdinalIgnoreCase)) return "BOE";
        if (m.Contains("LG", StringComparison.OrdinalIgnoreCase)) return "LG";
        if (m.Contains("AUO", StringComparison.OrdinalIgnoreCase) || m.Contains("AU Optronics", StringComparison.OrdinalIgnoreCase)) return "AUO";
        if (m.Contains("Samsung", StringComparison.OrdinalIgnoreCase)) return "Samsung";
        if (m.Contains("Innolux", StringComparison.OrdinalIgnoreCase) || m.Contains("Chi Mei", StringComparison.OrdinalIgnoreCase)) return "Innolux";
        if (m.Contains("Sharp", StringComparison.OrdinalIgnoreCase)) return "Sharp";
        if (m.Contains("CSOT", StringComparison.OrdinalIgnoreCase) || m.Contains("TCL", StringComparison.OrdinalIgnoreCase)) return "CSOT";
        if (m.Contains("IVO", StringComparison.OrdinalIgnoreCase)) return "IVO";
        if (m.Contains("Panasonic", StringComparison.OrdinalIgnoreCase)) return "Panasonic";
        return m.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? m;
    }

    private string BuildPanelSummary(PanelInfo panel)
    {
        var model = string.IsNullOrWhiteSpace(panel.ModelName) ? $"Panel {panel.ProductCode}" : panel.ModelName;
        var summary = string.IsNullOrWhiteSpace(panel.ManufacturerName)
            ? model
            : $"{panel.ManufacturerName} {model}";

        var details = new List<string>();
        if (panel.DiagonalInches > 0)
        {
            details.Add($"{panel.DiagonalInches.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)}\"");
        }

        if (panel.NativeWidth > 0 && panel.NativeHeight > 0)
        {
            details.Add($"{panel.NativeWidth} x {panel.NativeHeight}");
        }

        if (panel.Capability != null)
        {
            if (panel.Capability.BitsPerColor > 0)
            {
                details.Add($"{panel.Capability.BitsPerColor}-bit");
            }

            if (panel.Capability.MaxFullFrameLuminance > 0)
            {
                details.Add($"{Math.Round(panel.Capability.MaxFullFrameLuminance)} nits ({L("display.reported")})");
            }

            if (panel.Capability.Hdr)
            {
                details.Add("HDR");
            }
        }

        return details.Count == 0 ? summary : $"{summary} | {string.Join(" | ", details)}";
    }

    private string BuildProvenanceSummary(PanelProvenanceResult provenance, DisplaySessionContext session)
    {
        return provenance.Status switch
        {
            PanelProvenanceStatus.UnverifiableEnvironment when session.IsVirtualMachine =>
                string.Format(L("display.provenance.vm"), string.IsNullOrWhiteSpace(session.VirtualMachineType) ? "VM" : session.VirtualMachineType),
            PanelProvenanceStatus.UnverifiableEnvironment => L("display.provenance.remote"),
            PanelProvenanceStatus.MetadataModified => L("display.provenance.override"),
            PanelProvenanceStatus.IdentityDetected => L("display.provenance.identity"),
            _ => L("display.provenance.insufficient"),
        };
    }

    private string BuildQualitySummary(DisplayQualityResult quality)
    {
        var verdictKey = quality.Verdict switch
        {
            DisplayQualityVerdict.Excellent => "display.quality.excellent",
            DisplayQualityVerdict.Good => "display.quality.good",
            DisplayQualityVerdict.Average => "display.quality.average",
            DisplayQualityVerdict.Basic => "display.quality.basic",
            DisplayQualityVerdict.Limited => "display.quality.limited",
            _ => "display.quality.insufficient",
        };

        var confidenceKey = quality.Confidence switch
        {
            DisplayQualityConfidence.High => "display.confidence.high",
            DisplayQualityConfidence.Medium => "display.confidence.medium",
            _ => "display.confidence.low",
        };

        return $"{L(verdictKey)} | {quality.Score}/100 | {L(confidenceKey)}";
    }

    [RelayCommand]
    private void StartColorTest()
    {
        IsFullScreenTest = true;
        IsDeadPixelTest = false;
        CurrentColorIndex = 0;
        UpdateColor();
        Texts.Set(nameof(StatusMessage), () => L("display.colorTestInstructions"), v => StatusMessage = v);
    }

    [RelayCommand]
    private void StartDeadPixelTest()
    {
        IsFullScreenTest = true;
        IsDeadPixelTest = true;
        CurrentColorIndex = 0;
        UpdateColor();
        Texts.Set(nameof(StatusMessage), () => L("display.deadPixelInstructions"), v => StatusMessage = v);
    }

    [RelayCommand]
    private void StartGradientTest()
    {
        IsFullScreenTest = true;
        IsDeadPixelTest = false;
        // Would show gradient pattern
        Texts.Set(nameof(StatusMessage), () => L("display.gradientInstructions"), v => StatusMessage = v);
    }

    [RelayCommand]
    private void NextColor()
    {
        CurrentColorIndex = (CurrentColorIndex + 1) % _testColorKeys.Length;
        UpdateColor();
    }

    [RelayCommand]
    private void PreviousColor()
    {
        CurrentColorIndex = (CurrentColorIndex - 1 + _testColorKeys.Length) % _testColorKeys.Length;
        UpdateColor();
    }

    private static bool ProbeGpuBasicOrError()
    {
        try
        {
            foreach (var gpu in NativeWmiClient.Query(
                "SELECT Name, ConfigManagerErrorCode FROM Win32_VideoController", timeoutMs: 1500))
            {
                var name = gpu.GetValueOrDefault("Name")?.ToString() ?? "";
                if (name.Contains("Microsoft Basic Display", StringComparison.OrdinalIgnoreCase))
                    return true;
                var rawCode = gpu.GetValueOrDefault("ConfigManagerErrorCode");
                if (rawCode != null && Convert.ToUInt32(rawCode, CultureInfo.InvariantCulture) != 0)
                    return true;
            }
        }
        catch { /* Non-fatal GPU probe */ }
        return false;
    }

    private CrossVerificationResult BuildDisplayVerification()
    {
        var hasEdid = _primaryDisplay?.Panel != null && PanelProvenanceEvaluator.HasIdentity(_primaryDisplay.Panel);
        var resolutionStr = _primaryDisplay != null && _primaryDisplay.Width > 0 && _primaryDisplay.Height > 0
            ? $"{_primaryDisplay.Width} x {_primaryDisplay.Height}"
            : (!string.IsNullOrWhiteSpace(Resolution) && Resolution != L("display.loading") ? Resolution : null);
        var isBasicOrError = GpuDriverErrorLookup?.Invoke() ?? _isBasicOrErrorGpu;
        var edidMatchesAntiFake = _provenanceStatus != PanelProvenanceStatus.MetadataModified;
        return PerTestCrossVerifier.VerifyDisplay(
            hasEdid: hasEdid,
            resolution: resolutionStr,
            isBasicAdapterOrDriverError: isBasicOrError,
            edidMatchesAntiFake: edidMatchesAntiFake);
    }

    [RelayCommand]
    private void ExitFullScreen()
    {
        IsFullScreenTest = false;
        IsDeadPixelTest = false;
        var dispVer = BuildDisplayVerification();

        if (DeadPixelCount > 0)
        {
            Texts.Set(nameof(StatusMessage), () => "⚠ " + string.Format(L("display.deadPixelFound"), DeadPixelCount), v => StatusMessage = v);
            TestResultsStore.Instance.UpdateResult(TestNames.Display, TestStatus.Failed,
                $"{DeadPixelCount} dead pixels", TestSource.Manual, dispVer);
        }
        else
        {
            Texts.Set(nameof(StatusMessage), () => L("display.testComplete"), v => StatusMessage = v);
            TestResultsStore.Instance.UpdateResult(TestNames.Display, TestStatus.Passed,
                L("display.noDeadPixels"), TestSource.Manual, dispVer);
        }
    }

    [RelayCommand]
    private void MarkDeadPixel()
    {
        DeadPixelFound = true;
        DeadPixelCount++;
        Texts.Set(nameof(StatusMessage), () => string.Format(L("display.markedDeadPixel"), DeadPixelCount), v => StatusMessage = v);
    }

    [RelayCommand]
    private void ResetDeadPixelCount()
    {
        DeadPixelFound = false;
        DeadPixelCount = 0;
        Texts.Set(nameof(StatusMessage), () => L("display.resetDeadPixels"), v => StatusMessage = v);
    }

    [RelayCommand]
    private void ConfirmPassed()
    {
        var msg = L("quickTest.displayGood");
        var dispVer = BuildDisplayVerification();
        TestResultsStore.Instance.UpdateResult(TestNames.Display, TestStatus.Passed, msg, TestSource.Manual, dispVer);
        _quickTestNav?.ReportTestResult(new QuickTestResult
        {
            TestType = QuickTestType.Display,
            Passed = true,
            Message = msg
        });
    }

    [RelayCommand]
    private void ConfirmFailed()
    {
        var msg = DeadPixelCount > 0 ? string.Format(L("quickTest.deadPixels"), DeadPixelCount) : L("quickTest.hasIssue");
        var dispVer = BuildDisplayVerification();
        TestResultsStore.Instance.UpdateResult(TestNames.Display, TestStatus.Failed, msg, TestSource.Manual, dispVer);
        _quickTestNav?.ReportTestResult(new QuickTestResult
        {
            TestType = QuickTestType.Display,
            Passed = false,
            Message = msg
        });
    }

    [RelayCommand]
    private void SkipTest()
    {
        var msg = L("quickTest.skip");
        TestResultsStore.Instance.UpdateResult(TestNames.Display, TestStatus.Skipped, msg, TestSource.Manual);
        _quickTestNav?.ReportTestResult(new QuickTestResult
        {
            TestType = QuickTestType.Display,
            Skipped = true,
            Message = msg
        });
    }

    [RelayCommand]
    private void SetGridSize(int size)
    {
        GridSize = size;
    }

    private bool _isRefreshing;

    [RelayCommand]
    private async Task RefreshDisplayInfoAsync()
    {
        if (_isRefreshing) return;
        _isRefreshing = true;
        try
        {
            Displays.Clear();
            await LoadDisplayInfoAsync();
            Texts.Set(nameof(StatusMessage), () => string.Format(L("display.refreshed"), Displays.Count), v => StatusMessage = v);
        }
        finally
        {
            _isRefreshing = false;
        }
    }

    private void UpdateColor()
    {
        TestColor = _testColorKeys[CurrentColorIndex].Color;
        Texts.Set(nameof(CurrentColorName), () => L(_testColorKeys[CurrentColorIndex].Key), v => CurrentColorName = v);
    }

    private static string GetResolutionLabel(int width, int height)
    {
        // Common resolution labels based on pixel count
        var pixels = width * height;

        return (width, height) switch
        {
            // 4K / UHD
            (3840, 2160) => "4K UHD",
            (4096, 2160) => "4K DCI",
            (>= 3840, >= 2160) => "4K+",

            // 2K / QHD
            (2560, 1440) => "2K QHD",
            (2560, 1600) => "2K QHD+",
            (2880, 1800) => "2.8K Retina",
            (3024, 1964) => "3K Retina",
            (3456, 2234) => "3.5K Retina",
            (>= 2560, >= 1440) => "2K+",

            // Full HD
            (1920, 1080) => "Full HD",
            (1920, 1200) => "FHD+ (WUXGA)",
            (2160, 1440) => "FHD+ (3:2)",
            (>= 1920, >= 1080) => "FHD+",

            // HD+
            (1600, 900) => "HD+ (900p)",
            (1680, 1050) => "HD+ (WSXGA+)",
            (>= 1600, >= 900) => "HD+",

            // HD
            (1366, 768) => "HD (768p)",
            (1280, 720) => "HD (720p)",
            (1280, 800) => "HD (WXGA)",
            (>= 1280, >= 720) => "HD",

            // Below HD
            _ when pixels >= 921600 => "HD",
            _ => "SD"
        };
    }

    private static string GetAspectRatio(int width, int height)
    {
        if (width <= 0 || height <= 0) return "N/A";
        var gcd = GCD(width, height);
        if (gcd <= 0) return "N/A";
        var w = width / gcd;
        var h = height / gcd;

        // Normalize common ratios
        return (w, h) switch
        {
            (16, 9) => "16:9",
            (16, 10) => "16:10",
            (4, 3) => "4:3",
            (3, 2) => "3:2",
            (21, 9) => "21:9",
            (32, 9) => "32:9",
            // Handle non-standard ratios
            _ when Math.Abs((double)w / h - 16.0 / 9) < 0.05 => "~16:9",
            _ when Math.Abs((double)w / h - 16.0 / 10) < 0.05 => "~16:10",
            _ when Math.Abs((double)w / h - 3.0 / 2) < 0.05 => "~3:2",
            _ => $"{w}:{h}"
        };
    }

    private static int GCD(int a, int b)
    {
        while (b != 0)
        {
            var temp = b;
            b = a % b;
            a = temp;
        }
        return a;
    }
}

public class DisplayInfoDisplay
{
    public string Name { get; }
    public int Width { get; }
    public int Height { get; }
    public int RefreshRate { get; }
    public int BitsPerPixel { get; }
    public bool IsPrimary { get; }

    public string Resolution => $"{Width} x {Height}";
    public string ResolutionLabel => GetResolutionLabel(Width, Height);
    public string AspectRatio => GetAspectRatio(Width, Height);
    public string DisplayInfo => $"{Name} - {Resolution} ({ResolutionLabel}) @ {RefreshRate}Hz";

    public DisplayInfoDisplay(string name, int width, int height, int refreshRate, int bitsPerPixel, bool isPrimary)
    {
        Name = name;
        Width = width;
        Height = height;
        RefreshRate = refreshRate;
        BitsPerPixel = bitsPerPixel;
        IsPrimary = isPrimary;
    }

    public override string ToString() => DisplayInfo;

    private static string GetResolutionLabel(int width, int height)
    {
        return (width, height) switch
        {
            (3840, 2160) => "4K UHD",
            (4096, 2160) => "4K DCI",
            (>= 3840, >= 2160) => "4K+",
            (2560, 1440) => "2K QHD",
            (2560, 1600) => "2K QHD+",
            (2880, 1800) => "2.8K Retina",
            (3024, 1964) => "3K Retina",
            (3456, 2234) => "3.5K Retina",
            (>= 2560, >= 1440) => "2K+",
            (1920, 1080) => "Full HD",
            (1920, 1200) => "FHD+ (WUXGA)",
            (2160, 1440) => "FHD+ (3:2)",
            (>= 1920, >= 1080) => "FHD+",
            (1600, 900) => "HD+ (900p)",
            (1680, 1050) => "HD+ (WSXGA+)",
            (>= 1600, >= 900) => "HD+",
            (1366, 768) => "HD (768p)",
            (1280, 720) => "HD (720p)",
            (1280, 800) => "HD (WXGA)",
            (>= 1280, >= 720) => "HD",
            _ => "SD"
        };
    }

    private static string GetAspectRatio(int width, int height)
    {
        if (width <= 0 || height <= 0) return "N/A";
        var gcd = GCD(width, height);
        if (gcd <= 0) return "N/A";
        var w = width / gcd;
        var h = height / gcd;

        return (w, h) switch
        {
            (16, 9) => "16:9",
            (16, 10) => "16:10",
            (4, 3) => "4:3",
            (3, 2) => "3:2",
            (21, 9) => "21:9",
            (32, 9) => "32:9",
            _ when Math.Abs((double)w / h - 16.0 / 9) < 0.05 => "~16:9",
            _ when Math.Abs((double)w / h - 16.0 / 10) < 0.05 => "~16:10",
            _ when Math.Abs((double)w / h - 3.0 / 2) < 0.05 => "~3:2",
            _ => $"{w}:{h}"
        };
    }

    private static int GCD(int a, int b)
    {
        while (b != 0) { var temp = b; b = a % b; a = temp; }
        return a;
    }
}
