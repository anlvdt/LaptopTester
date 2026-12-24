using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using System.Collections.ObjectModel;
using System.IO;
using SmartDataService = LaptopTesterPro.Core.Services.SmartDataService;

namespace LaptopTesterPro.UI.ViewModels;

public partial class StorageTestViewModel : ObservableObject, IDisposable
{
    private readonly IStorageTestService? _storageService;
    private readonly IExpertAdvisorService? _expertAdvisor;
    private readonly ILocalizationService? _localization;
    private readonly IAIAdvisorService? _aiAdvisor;
    private readonly Func<string, SmartData?> _smartDataReader;
    private bool _lastSpeedTestSucceeded;
    private bool _lastSpeedTestSlow;
    private bool _disposed;

    private CancellationTokenSource? _cts;

    private string L(string key) => _localization?.Get(key) ?? key;
    // Rebuilds code-built text when the language changes (P2-04).
    private LocalizedTextTracker? _texts;
    private LocalizedTextTracker Texts => _texts ??= new LocalizedTextTracker(_localization);

    private static void CancelSafe(CancellationTokenSource? cts)
    {
        if (cts == null) return;
        try { cts.Cancel(); }
        catch (ObjectDisposedException) { }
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

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _isTesting;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _isLoading;

    /// <summary>True while drive list/SMART load or full speed test is running (TestStateBanner).</summary>
    public bool IsBusy => IsLoading || IsTesting;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ReadSpeedVerdictLevel))]
    [NotifyPropertyChangedFor(nameof(WriteSpeedVerdictLevel))]
    private StorageDriveDisplay? _selectedDrive;

    partial void OnSelectedDriveChanged(StorageDriveDisplay? oldValue, StorageDriveDisplay? newValue)
    {
        if (_disposed || newValue == null)
            return;
        if (string.Equals(oldValue?.Letter, newValue.Letter, StringComparison.OrdinalIgnoreCase))
            return;

        IsNVMe = newValue.Type.Contains("NVMe", StringComparison.OrdinalIgnoreCase);
        IsHDD = newValue.Type.Contains("HDD", StringComparison.OrdinalIgnoreCase);
        ReadSpeed = 0;
        WriteSpeed = 0;
        RandomReadIOPS = 0;
        RandomWriteIOPS = 0;
        StorageAssessment = null;

        if (!IsLoading && !IsTesting)
        {
            _ = ReloadSelectedDriveSmartAsync(newValue);
        }
    }

    private async Task ReloadSelectedDriveSmartAsync(StorageDriveDisplay drive)
    {
        if (_disposed || _storageService == null) return;
        try
        {
            await ReadRealSMARTDataAsync();
        }
        catch (Exception ex)
        {
            Serilog.Log.Debug(ex, "[Storage] Reload SMART on drive switch failed for {Letter}", drive.Letter);
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ReadSpeedVerdictLevel))]
    private double _readSpeed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WriteSpeedVerdictLevel))]
    private double _writeSpeed;

    [ObservableProperty]
    private double _randomReadIOPS;

    [ObservableProperty]
    private double _randomWriteIOPS;

    [ObservableProperty]
    private int _healthPercent = 100;

    [ObservableProperty]
    private string _healthStatus = "Good";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TemperatureC))]
    [NotifyPropertyChangedFor(nameof(HasValidTemperature))]
    [NotifyPropertyChangedFor(nameof(TemperatureDisplay))]
    private int _temperature;

    public int? TemperatureC => Temperature > 0 && Temperature <= 120 ? Temperature : null;
    public bool HasValidTemperature => TemperatureC.HasValue;
    public string TemperatureDisplay => HasValidTemperature ? $"{Temperature}°C" : "N/A";

    [ObservableProperty]
    private string _failureRiskLevel = "Low";

    [ObservableProperty]
    private int _testProgress;

    // SMART Data - CrystalDiskInfo style
    [ObservableProperty]
    private string _firmwareVersion = "---";

    [ObservableProperty]
    private string _serialNumber = "---";

    [ObservableProperty]
    private string _powerOnHours = "---";

    [ObservableProperty]
    private string _powerOnCount = "---";

    [ObservableProperty]
    private string _totalBytesWritten = "---";

    [ObservableProperty]
    private string _totalBytesRead = "---";

    [ObservableProperty]
    private int _reallocatedSectors;

    [ObservableProperty]
    private int _pendingSectors;

    [ObservableProperty]
    private int _uncorrectableSectors;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ReadSpeedVerdictLevel))]
    [NotifyPropertyChangedFor(nameof(WriteSpeedVerdictLevel))]
    private string _interfaceType = "---";

    [ObservableProperty]
    private string _transferMode = "---";

    [ObservableProperty]
    private string _rotationRate = "---";

    [ObservableProperty]
    private bool _hasSMARTData;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ReadSpeedVerdictLevel))]
    [NotifyPropertyChangedFor(nameof(WriteSpeedVerdictLevel))]
    private bool _isNVMe;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ReadSpeedVerdictLevel))]
    [NotifyPropertyChangedFor(nameof(WriteSpeedVerdictLevel))]
    private bool _isHDD;

    public string ReadSpeedVerdictLevel =>
        EvaluateSpeedVerdictLevel(ReadSpeed, isRead: true, InterfaceType, IsNVMe, IsHDD, SelectedDrive?.Type);

    public string WriteSpeedVerdictLevel =>
        EvaluateSpeedVerdictLevel(WriteSpeed, isRead: false, InterfaceType, IsNVMe, IsHDD, SelectedDrive?.Type);

    /// <summary>
    /// Interface-aware storage throughput classification ("None" | "Slow" | "Good" | "Fast")
    /// so healthy ~380–550 MB/s SATA SSDs are rated Good instead of mislabeled Slow against NVMe thresholds.
    /// </summary>
    internal static string EvaluateSpeedVerdictLevel(
        double speedMbPerSec,
        bool isRead,
        string? interfaceType,
        bool isNvme,
        bool isHdd,
        string? driveType = null) =>
        StorageSpeedGrading.EvaluateSpeedVerdictLevel(speedMbPerSec, isRead, interfaceType, isNvme, isHdd, driveType);
    

    // Visibility flags for SMART data fields that may not be available
    public bool HasPowerOnHours => PowerOnHours != "---" && PowerOnHours != "N/A";
    public bool HasPowerOnCount => PowerOnCount != "---" && PowerOnCount != "N/A";
    public bool HasTotalBytesWritten => TotalBytesWritten != "---" && TotalBytesWritten != "N/A";
    public bool HasTotalBytesRead => TotalBytesRead != "---" && TotalBytesRead != "N/A";

    [ObservableProperty]
    private int _nvmeAvailableSpare = 100;

    [ObservableProperty]
    private int _nvmePercentageUsed;

    [ObservableProperty]
    private string _nvmeWarningTemp = "---";

    [ObservableProperty]
    private string _nvmeCriticalTemp = "---";

    [ObservableProperty]
    private string _statusMessage = "";

    // Multi-source SMART cross-verification
    [ObservableProperty]
    private SmartVerificationConfidence _verificationConfidence = SmartVerificationConfidence.Unavailable;

    [ObservableProperty]
    private string _verificationSummary = "";

    [ObservableProperty]
    private string _verificationBadgeText = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasConflictWarning))]
    private string _conflictWarning = "";

    public bool HasConflictWarning => !string.IsNullOrWhiteSpace(ConflictWarning);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSmartResetWarning))]
    private string _smartResetWarning = "";

    public bool HasSmartResetWarning => !string.IsNullOrWhiteSpace(SmartResetWarning);

    public bool HasSourceReadings => SourceReadingsDisplay.Count > 0;

    public ObservableCollection<SmartSourceReading> SourceReadingsDisplay { get; } = new();

    // VM Detection
    public bool IsVirtualMachine => VmDetectionService.IsVirtualMachine;
    public string VmWarningMessage => VmDetectionService.WarningMessage;

    // Expert Advisor
    [ObservableProperty]
    private StorageAssessment? _storageAssessment;

    // AI vs Expert Advice visibility
    public bool IsAiConfigured => _aiAdvisor?.IsConfigured ?? false;
    public bool ShowExpertAdvice => !IsAiConfigured;

    // AI Advisor
    [ObservableProperty]
    private string _aiAdvice = "";

    [ObservableProperty]
    private bool _hasAiAdvice;

    [ObservableProperty]
    private bool _isAiAnalyzing;

    [ObservableProperty]
    private List<AiAdviceSection> _aiSections = new();

    public bool HasAiSections => AiSections?.Count > 0;

    partial void OnAiSectionsChanged(List<AiAdviceSection> value) => OnPropertyChanged(nameof(HasAiSections));
    
    // Notify visibility properties when source values change
    partial void OnPowerOnHoursChanged(string value) => OnPropertyChanged(nameof(HasPowerOnHours));
    partial void OnPowerOnCountChanged(string value) => OnPropertyChanged(nameof(HasPowerOnCount));
    partial void OnTotalBytesWrittenChanged(string value) => OnPropertyChanged(nameof(HasTotalBytesWritten));
    partial void OnTotalBytesReadChanged(string value) => OnPropertyChanged(nameof(HasTotalBytesRead));


    public ObservableCollection<StorageDriveDisplay> Drives { get; } = new();

    public StorageTestViewModel() : this(null, null, null, null) { }

    public StorageTestViewModel(IStorageTestService? storageService, IExpertAdvisorService? expertAdvisor = null, 
        ILocalizationService? localization = null, IAIAdvisorService? aiAdvisor = null,
        Func<string, SmartData?>? smartDataReader = null)
    {
        _storageService = storageService;
        _expertAdvisor = expertAdvisor;
        _localization = localization;
        _aiAdvisor = aiAdvisor;
        _smartDataReader = smartDataReader ?? SmartDataService.GetSmartData;
        Texts.Set(nameof(StatusMessage), () => L("storage.clickTest"), v => StatusMessage = v);
        
        // Don't auto-load in constructor - let the view trigger it
        // This prevents blocking during navigation
    }

    private async Task LoadDrivesInternalAsync()
    {
        if (IsLoading) return; // Prevent re-entry
        
        IsLoading = true;
        Texts.Set(nameof(StatusMessage), () => L("storage.scanning"), v => StatusMessage = v);

        try
        {
            if (_storageService == null)
            {
                Texts.Set(nameof(StatusMessage), () => L("storage.serviceError"), v => StatusMessage = v);
                return;
            }

            // Add timeout wrapper
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var drivesTask = _storageService.GetDrivesAsync();
            var completedTask = await Task.WhenAny(drivesTask, Task.Delay(10000, cts.Token));
            
            List<StorageDriveDisplay> driveList;
            if (completedTask == drivesTask)
            {
                var drives = await drivesTask;
                driveList = drives.Select(d => new StorageDriveDisplay(
                    d.Letter,
                    d.Model,
                    d.Type,
                    d.TotalBytes,
                    d.FreeBytes,
                    d.FileSystem
                )).ToList();
            }
            else
            {
                Texts.Set(nameof(StatusMessage), () => L("storage.scanTimeout"), v => StatusMessage = v);
                return;
            }

            // Update UI - await marshalling before clearing IsLoading
            await RunOnUiAsync(() => UpdateDrivesUI(driveList));

            // Immediately populate SMART metadata (FW, S/N, PowerOnHours, Temperature) for the selected drive
            if (SelectedDrive != null && !_disposed)
            {
                try
                {
                    IsNVMe = SelectedDrive.Type.Contains("NVMe", StringComparison.OrdinalIgnoreCase);
                    IsHDD = SelectedDrive.Type.Contains("HDD", StringComparison.OrdinalIgnoreCase);
                    await ReadRealSMARTDataAsync();
                    if (!_disposed && (FirmwareVersion != "---" || PowerOnHours != "---" || HealthPercent > 0) && HasSMARTData)
                        HasSMARTData = true;
                }
                catch { /* Keep basic drive info if SMART read unavailable */ }
            }
        }
        catch (Exception ex)
        {
            Texts.Set(nameof(StatusMessage), () => string.Format(L("common.errorFormat"), ex.Message), v => StatusMessage = v);
        }
        finally
        {
            IsLoading = false;
        }
    }
    
    private void UpdateDrivesUI(List<StorageDriveDisplay> driveList)
    {
        try
        {
            // Store current selection
            var currentSelection = SelectedDrive?.Letter;
            
            // Clear and repopulate - wrap in try-catch
            Drives.Clear();
            foreach (var drive in driveList)
            {
                Drives.Add(drive);
            }
            
            // Restore selection or select first
            SelectedDrive = Drives.FirstOrDefault(d => d.Letter == currentSelection) ?? Drives.FirstOrDefault();
            
            Texts.Set(nameof(StatusMessage), () => Drives.Count > 0 
                ? string.Format(L("storage.foundDrives"), Drives.Count)
                : L("storage.noDrives"), v => StatusMessage = v);
        }
        catch (Exception ex)
        {
            Texts.Set(nameof(StatusMessage), () => string.Format(L("storage.updateError"), ex.Message), v => StatusMessage = v);
        }
    }

    [RelayCommand]
    private async Task RunFullTestAsync()
    {
        if (_disposed || IsTesting || IsLoading) return;

        // Run speed test first
        await RunSpeedTestAsync();

        // Abort if speed test was cancelled/failed or drive deselected
        if (_disposed || !_lastSpeedTestSucceeded || SelectedDrive == null)
            return;

        // Then run health check
        await CheckHealthAsync();
    }

    [RelayCommand]
    private async Task RunSpeedTestAsync()
    {
        if (_disposed || IsTesting || IsLoading) return;

        _lastSpeedTestSucceeded = false;
        _lastSpeedTestSlow = false;

        if (SelectedDrive == null)
        {
            Texts.Set(nameof(StatusMessage), () => L("storage.selectDrive"), v => StatusMessage = v);
            return;
        }

        if (_storageService == null)
        {
            Texts.Set(nameof(StatusMessage), () => L("storage.serviceError"), v => StatusMessage = v);
            return;
        }

        var cts = new CancellationTokenSource();
        var oldCts = Interlocked.Exchange(ref _cts, cts);
        CancelSafe(oldCts);
        IsTesting = true;
        TestProgress = 0;
        ReadSpeed = 0;
        WriteSpeed = 0;
        RandomReadIOPS = 0;
        RandomWriteIOPS = 0;
        Texts.Set(nameof(StatusMessage), () => L("storage.testingSpeed"), v => StatusMessage = v);

        try
        {
            // Progress indicator while actual test runs
            _ = UpdateProgressAsync(cts.Token);
            var result = await _storageService.RunSpeedTestAsync(SelectedDrive.Letter, cts.Token);
            if (_disposed || cts.IsCancellationRequested) return;
            cts.Cancel(); // Stop progress indicator

            ReadSpeed = result.ReadMBps;
            WriteSpeed = result.WriteMBps;
            RandomReadIOPS = result.RandomReadIOPS;
            RandomWriteIOPS = result.RandomWriteIOPS;
            TestProgress = 100;

            Texts.Set(nameof(StatusMessage), () => string.Format(L("storage.testComplete"), ReadSpeed, WriteSpeed), v => StatusMessage = v);

            // Update TestResultsStore using interface-aware speed grading
            var readVerdict = EvaluateSpeedVerdictLevel(ReadSpeed, isRead: true, InterfaceType, IsNVMe, IsHDD, SelectedDrive?.Type);
            var writeVerdict = EvaluateSpeedVerdictLevel(WriteSpeed, isRead: false, InterfaceType, IsNVMe, IsHDD, SelectedDrive?.Type);

            bool isSlow = readVerdict == "Slow" || writeVerdict == "Slow";
            bool isNone = readVerdict == "None";
            _lastSpeedTestSlow = isSlow || isNone;

            TestStatus status;
            if (isNone)
            {
                status = TestStatus.Warning;
            }
            else if (isSlow)
            {
                var driveTypeText = $"{InterfaceType} {SelectedDrive?.Type}";
                bool isUsbOrHdd = IsHDD ||
                                  driveTypeText.Contains("HDD", StringComparison.OrdinalIgnoreCase) ||
                                  driveTypeText.Contains("USB", StringComparison.OrdinalIgnoreCase);
                status = (!isUsbOrHdd && ReadSpeed > 0 && ReadSpeed < 50)
                    ? TestStatus.Failed
                    : TestStatus.Warning;
            }
            else
            {
                status = TestStatus.Passed;
            }

            var details = $"R:{ReadSpeed:F0} W:{WriteSpeed:F0} MB/s";
            TestResultsStore.Instance.UpdateContext(ctx =>
            {
                ctx.StorageSeqReadMBps = ReadSpeed;
                ctx.StorageSeqWriteMBps = WriteSpeed;
            });
            TestResultsStore.Instance.UpdateResult(TestNames.Storage, status, details, TestSource.Manual, _lastCrossVerification);
            _lastSpeedTestSucceeded = true;
        }
        catch (UnauthorizedAccessException)
        {
            Texts.Set(nameof(StatusMessage), () => L("storage.accessDenied"), v => StatusMessage = v);
        }
        catch (IOException ex)
        {
            Texts.Set(nameof(StatusMessage), () => string.Format(L("storage.ioError"), ex.Message), v => StatusMessage = v);
        }
        catch (OperationCanceledException)
        {
            Texts.Set(nameof(StatusMessage), () => L("storage.testStopped"), v => StatusMessage = v);
        }
        catch (Exception ex)
        {
            Texts.Set(nameof(StatusMessage), () => string.Format(L("common.errorFormat"), ex.Message), v => StatusMessage = v);
        }
        finally
        {
            var cleared = Interlocked.CompareExchange(ref _cts, null, cts) == cts;
            cts.Dispose();
            if (cleared)
                IsTesting = false;
        }
    }

    private async Task UpdateProgressAsync(CancellationToken ct)
    {
        try
        {
            for (int i = 0; i <= 95 && !ct.IsCancellationRequested; i++)
            {
                TestProgress = i;
                await Task.Delay(500, ct);
            }
        }
        catch (OperationCanceledException) {
                    // Intentionally empty - exception swallowed
                }
    }

    [RelayCommand]
    private async Task CheckHealthAsync()
    {
        if (_disposed || SelectedDrive == null || IsTesting || IsLoading) return;

        var cts = new CancellationTokenSource();
        var oldCts = Interlocked.Exchange(ref _cts, cts);
        CancelSafe(oldCts);

        IsTesting = true;
        Texts.Set(nameof(StatusMessage), () => L("storage.readingSmart"), v => StatusMessage = v);
        HasSMARTData = false;

        try
        {
            // Determine if NVMe or HDD based on drive type
            IsNVMe = SelectedDrive.Type.Contains("NVMe", StringComparison.OrdinalIgnoreCase);
            IsHDD = SelectedDrive.Type.Contains("HDD", StringComparison.OrdinalIgnoreCase);

            // Read real SMART data using SmartDataService
            await ReadRealSMARTDataAsync(cts.Token);
            cts.Token.ThrowIfCancellationRequested();
            if (_disposed) return;

            var isConflict = VerificationConfidence == SmartVerificationConfidence.Conflict
                || VerdictBands.IsStorageConflictStatus(HealthStatus);
            var smartUnavailable = !isConflict && IsSmartUnavailable();

            // Generate Expert Assessment — never tell the user to replace a drive on an unverified SMART conflict
            if (isConflict)
            {
                StorageAssessment = null;
                Texts.Set(nameof(StatusMessage), () => L("storage.verify.needsVerificationStatus"), v => StatusMessage = v);
            }
            else if (smartUnavailable)
            {
                StorageAssessment = null;
                Texts.Set(nameof(StatusMessage), () => string.IsNullOrWhiteSpace(HealthStatus)
                    ? L("storage.smartUnavailable")
                    : HealthStatus, v => StatusMessage = v);
            }
            else if (_expertAdvisor != null && SelectedDrive != null)
            {
                var (model, bytes, type, read, write, health) = (SelectedDrive.Model, SelectedDrive.TotalBytes,
                    SelectedDrive.Type, ReadSpeed, WriteSpeed, HealthPercent);
                var advisor = _expertAdvisor;
                Texts.Set(nameof(StatusMessage), () =>
                {
                    // Re-run the (pure) advisor so tier text and warnings follow the current language.
                    StorageAssessment = advisor.AnalyzeStorage(model, bytes, type, read, write, health);
                    return string.Format(L("storage.healthResult"), health, StorageAssessment.Recommendation);
                }, v => StatusMessage = v);
            }
            else
            {
                Texts.Set(nameof(StatusMessage), () => string.Format(L("storage.driveHealth"), HealthPercent, HealthStatus), v => StatusMessage = v);
            }

            UpdateStoreFromSmartHealth();

            // Get AI Advice asynchronously
            _ = GetAiAdviceAsync();
        }
        catch (OperationCanceledException)
        {
            Texts.Set(nameof(StatusMessage), () => L("storage.testStopped"), v => StatusMessage = v);
        }
        catch (Exception ex)
        {
            Texts.Set(nameof(StatusMessage), () => string.Format(L("common.errorFormat"), ex.Message), v => StatusMessage = v);
        }
        finally
        {
            var cleared = Interlocked.CompareExchange(ref _cts, null, cts) == cts;
            cts.Dispose();
            if (cleared)
                IsTesting = false;
        }
    }

    private bool IsSmartUnavailable()
    {
        var status = HealthStatus ?? string.Empty;
        return string.Equals(status, L("storage.smartUnavailable"), StringComparison.OrdinalIgnoreCase)
            || status.Contains("Unavailable", StringComparison.OrdinalIgnoreCase)
            || status.Contains("Cannot read", StringComparison.OrdinalIgnoreCase)
            || (HealthPercent <= 0 && !HasSMARTData);
    }

    private SmartData? _lastSmartData;
    private CrossVerificationResult? _lastCrossVerification;

    private void UpdateStoreFromSmartHealth()
    {
        var isConflict = VerificationConfidence == SmartVerificationConfidence.Conflict
            || VerdictBands.IsStorageConflictStatus(HealthStatus);
        if (isConflict)
        {
            var conflictSpeedPart = ReadSpeed > 0 ? $"R:{ReadSpeed:F0} W:{WriteSpeed:F0} MB/s | " : "";
            TestResultsStore.Instance.UpdateResult(
                TestNames.Storage,
                TestStatus.Warning,
                $"{conflictSpeedPart}{L("storage.verify.storeConflict")}",
                TestSource.Manual,
                _lastCrossVerification);
            return;
        }

        var smartUnavailable = IsSmartUnavailable();

        var isCritical = UncorrectableSectors > 0
                         || PendingSectors > 0
                         || ReallocatedSectors > 10
                         || (HasSMARTData && HealthPercent < 50)
                         || (HealthPercent > 0 && HealthPercent < 50)
                         || string.Equals(FailureRiskLevel, "Critical", StringComparison.OrdinalIgnoreCase)
                         || string.Equals(FailureRiskLevel, "High", StringComparison.OrdinalIgnoreCase);

        var isWarning = (HealthPercent > 0 && HealthPercent < 80)
                        || ReallocatedSectors > 0
                        || (IsNVMe && (NvmePercentageUsed >= 80 || NvmeAvailableSpare <= 20))
                        || string.Equals(FailureRiskLevel, "Medium", StringComparison.OrdinalIgnoreCase);

        TestStatus status;
        if (isCritical)
        {
            status = TestStatus.Failed;
        }
        else if (smartUnavailable)
        {
            status = TestStatus.Warning;
        }
        else if (isWarning || _lastSpeedTestSlow)
        {
            status = TestStatus.Warning;
        }
        else
        {
            status = TestStatus.Passed;
        }

        var speedPart = ReadSpeed > 0 ? $"R:{ReadSpeed:F0} W:{WriteSpeed:F0} MB/s | " : "";
        var healthPart = smartUnavailable
            ? (string.IsNullOrWhiteSpace(HealthStatus) ? L("storage.smartUnavailable") : HealthStatus)
            : $"SMART {HealthPercent}% ({FailureRiskLevel})";
        TestResultsStore.Instance.UpdateResult(TestNames.Storage, status, $"{speedPart}{healthPart}", TestSource.Manual, _lastCrossVerification);
    }

    private async Task ReadRealSMARTDataAsync(CancellationToken ct = default)
    {
        if (SelectedDrive == null) return;
        ct.ThrowIfCancellationRequested();
        var driveLetter = SelectedDrive.Letter;
        
        // Use WMI-based SmartDataService (no third-party install required)
        var smartData = await Task.Run(() => _smartDataReader(driveLetter), ct);
        ct.ThrowIfCancellationRequested();
        if (_disposed) return;
        
        if (smartData != null)
        {
            ApplyWmiSmartData(smartData);
        }
        else
        {
            ApplyNoSmartData();
        }
    }

    private void ApplyWmiSmartData(SmartData smartData)
    {
        // Update drive type detection from SMART data
        if (smartData.IsNVMe)
        {
            IsNVMe = true;
            IsHDD = false;
        }
        else if (smartData.IsHdd || string.Equals(smartData.InterfaceType, "SATA", StringComparison.OrdinalIgnoreCase))
        {
            IsNVMe = false;
            IsHDD = smartData.IsHdd;
        }
        
        // Basic info
        FirmwareVersion = smartData.FirmwareRevision != "Unknown" ? smartData.FirmwareRevision : "---";
        SerialNumber = smartData.SerialNumber != "Unknown" ? smartData.SerialNumber : "---";
        
        // Health & cross-verification
        HealthPercent = smartData.HealthPercent;
        Texts.Set(nameof(HealthStatus), () => smartData.HealthStatus, v => HealthStatus = v);
        FailureRiskLevel = smartData.FailureRiskLevel;
        Temperature = smartData.Temperature;
        _lastSmartData = smartData;
        _lastCrossVerification = PerTestCrossVerifier.FromSmartData(smartData);
        TestResultsStore.Instance.UpdateContext(ctx => ctx.SmartData = smartData);
        VerificationConfidence = smartData.VerificationConfidence;
        Texts.Set(nameof(VerificationSummary), () => SmartDataService.FormatVerificationSummary(smartData, L), v => VerificationSummary = v);
        Texts.Set(nameof(VerificationBadgeText), () => smartData.VerificationConfidence switch
        {
            SmartVerificationConfidence.High => L("storage.verify.high"),
            SmartVerificationConfidence.Medium => L("storage.verify.medium"),
            SmartVerificationConfidence.Low => L("storage.verify.low"),
            SmartVerificationConfidence.Conflict => L("storage.verify.conflict"),
            _ => L("storage.verify.unavailable")
        }, v => VerificationBadgeText = v);
        ConflictWarning = smartData.ConflictWarning ?? "";
        SmartResetWarning = smartData.SmartResetWarning ?? "";
        SourceReadingsDisplay.Clear();
        foreach (var sr in smartData.SourceReadings)
            SourceReadingsDisplay.Add(sr);
        OnPropertyChanged(nameof(HasSourceReadings));

        var isConflictStatus = smartData.VerificationConfidence == SmartVerificationConfidence.Conflict
            || VerdictBands.IsStorageConflictStatus(smartData.HealthStatus);
        var statusUnavailable = !isConflictStatus && (string.IsNullOrWhiteSpace(smartData.HealthStatus)
            || smartData.HealthStatus.Contains("Unavailable", StringComparison.OrdinalIgnoreCase)
            || smartData.HealthStatus.Contains("Cannot read", StringComparison.OrdinalIgnoreCase)
            || string.Equals(smartData.HealthStatus, L("storage.smartUnavailable"), StringComparison.OrdinalIgnoreCase));
        var hasTelemetry = smartData.HasSmartData
            || smartData.HealthPercent > 0
            || smartData.PercentageUsed > 0
            || smartData.Temperature > 0
            || smartData.PowerOnHours > 0
            || smartData.PowerCycleCount > 0
            || smartData.TotalBytesWritten > 0
            || smartData.TotalBytesRead > 0
            || smartData.ReallocatedSectors > 0
            || smartData.PendingSectors > 0
            || smartData.UncorrectableSectors > 0
            || smartData.SourceReadings.Count > 0;
        HasSMARTData = !statusUnavailable && hasTelemetry;
        
        // Power on stats
        if (smartData.PowerOnHours > 0)
        {
            var hours = smartData.PowerOnHours;
            Texts.Set(nameof(PowerOnHours), () => string.Format(L("storage.hours"), hours, hours / 24), v => PowerOnHours = v);
        }
        else
        {
            Texts.Set(nameof(PowerOnHours), () => "---", v => PowerOnHours = v);
        }
        
        Texts.Set(nameof(PowerOnCount), () => smartData.PowerCycleCount > 0 ? string.Format(L("storage.times"), smartData.PowerCycleCount) : "---", v => PowerOnCount = v);
        
        // Data written/read (convert bytes to TB)
        if (smartData.TotalBytesWritten > 0)
        {
            var tbWritten = smartData.TotalBytesWritten / (1024.0 * 1024.0 * 1024.0 * 1024.0);
            TotalBytesWritten = tbWritten >= 1 ? $"{tbWritten:F2} TB" : $"{tbWritten * 1024:F0} GB";
        }
        else
        {
            TotalBytesWritten = "---";
        }
        
        if (smartData.TotalBytesRead > 0)
        {
            var tbRead = smartData.TotalBytesRead / (1024.0 * 1024.0 * 1024.0 * 1024.0);
            TotalBytesRead = tbRead >= 1 ? $"{tbRead:F2} TB" : $"{tbRead * 1024:F0} GB";
        }
        else
        {
            TotalBytesRead = "---";
        }
        
        // Interface type
        InterfaceType = smartData.InterfaceType != "Unknown" ? smartData.InterfaceType : "---";
        
        if (IsNVMe)
        {
            // NVMe specific
            TransferMode = InterfaceType.Contains("NVMe") ? "PCIe" : InterfaceType;
            RotationRate = ""; // No rotation - flash memory
            NvmeAvailableSpare = smartData.AvailableSpare;
            NvmePercentageUsed = smartData.PercentageUsed;
            NvmeWarningTemp = $"{smartData.WarningTemp}°C";
            NvmeCriticalTemp = $"{smartData.CriticalTemp}°C";
            
            // NVMe doesn't have these traditional SMART attributes
            ReallocatedSectors = 0;
            PendingSectors = 0;
            UncorrectableSectors = 0;
        }
        else if (!IsHDD)
        {
            // SATA SSD
            TransferMode = "SATA 600";
            RotationRate = ""; // No rotation - flash memory
            ReallocatedSectors = smartData.ReallocatedSectors;
            PendingSectors = smartData.PendingSectors;
            UncorrectableSectors = smartData.UncorrectableSectors;
        }
        else
        {
            // HDD - only HDD has rotation rate
            TransferMode = "SATA 600";
            RotationRate = "N/A"; // Would need additional WMI query for actual RPM value
            ReallocatedSectors = smartData.ReallocatedSectors;
            PendingSectors = smartData.PendingSectors;
            UncorrectableSectors = smartData.UncorrectableSectors;
        }
    }

    private void ApplyNoSmartData()
    {
        if (SelectedDrive == null) return;
        
        // Could not read SMART data - show unavailable
        FirmwareVersion = "N/A";
        SerialNumber = "N/A";
        Texts.Set(nameof(PowerOnHours), () => "N/A", v => PowerOnHours = v);
        Texts.Set(nameof(PowerOnCount), () => "N/A", v => PowerOnCount = v);
        TotalBytesWritten = "N/A";
        TotalBytesRead = "N/A";
        InterfaceType = SelectedDrive.Type.Contains("NVMe") ? "NVMe" : "SATA";
        TransferMode = "---";
        RotationRate = IsHDD ? "---" : "";
        HealthPercent = 0;
        Texts.Set(nameof(HealthStatus), () => L("storage.smartUnavailable"), v => HealthStatus = v);
        HasSMARTData = false;
        FailureRiskLevel = "Unknown";
        VerificationConfidence = SmartVerificationConfidence.Unavailable;
        VerificationSummary = "";
        Texts.Set(nameof(VerificationBadgeText), () => L("storage.verify.unavailable"), v => VerificationBadgeText = v);
        ConflictWarning = "";
        SmartResetWarning = "";
        SourceReadingsDisplay.Clear();
        OnPropertyChanged(nameof(HasSourceReadings));
        Temperature = 0;
        ReallocatedSectors = 0;
        PendingSectors = 0;
        UncorrectableSectors = 0;
    }

    [RelayCommand]
    private void StopTest()
    {
        CancelSafe(Volatile.Read(ref _cts));
    }

    private async Task GetAiAdviceAsync()
    {
        if (_aiAdvisor == null)
        {
            AiAdvice = L("ai.serviceNotAvailable");
            HasAiAdvice = false;
            return;
        }
        
        if (!_aiAdvisor.IsConfigured)
        {
            AiAdvice = L("ai.notConfigured");
            HasAiAdvice = false;
            return;
        }

        if (SelectedDrive == null) return;

        IsAiAnalyzing = true;
        AiAdvice = L("ai.analyzing");
        AiSections = new List<AiAdviceSection>();

        try
        {
            var result = await _aiAdvisor.AnalyzeStorageAsync(
                SelectedDrive.Model,
                SelectedDrive.TotalSpace,
                SelectedDrive.Type,
                ReadSpeed,
                WriteSpeed,
                HealthPercent);

            if (result.Success)
            {
                AiAdvice = result.RawResponse;
                AiSections = ParseAiSections(result.RawResponse);
                HasAiAdvice = true;
            }
            else
            {
                AiAdvice = string.Format(L("common.errorFormat"), result.ErrorMessage);
                HasAiAdvice = false;
            }
        }
        catch (Exception ex)
        {
            AiAdvice = string.Format(L("common.errorFormat"), ex.Message);
            HasAiAdvice = false;
        }
        finally
        {
            IsAiAnalyzing = false;
        }
    }

    private static List<AiAdviceSection> ParseAiSections(string rawResponse)
    {
        return AiResponseParser.Parse(rawResponse)
            .Select(s => new AiAdviceSection
            {
                Icon = s.Icon,
                Title = s.Title,
                Content = s.Content,
                IconColor = s.IconColor
            }).ToList();
    }

    [RelayCommand]
    private async Task RefreshDrivesAsync()
    {
        if (_disposed || IsLoading) return; // Prevent multiple loads
        
        try
        {
            await LoadDrivesInternalAsync();
        }
        catch (Exception ex)
        {
            Texts.Set(nameof(StatusMessage), () => string.Format(L("storage.scanError"), ex.Message), v => StatusMessage = v);
            IsLoading = false;
        }
    }

    public void Dispose()
    {
        _texts?.Dispose();
        if (_disposed) return;
        _disposed = true;
        var cts = Interlocked.Exchange(ref _cts, null);
        CancelSafe(cts);
        GC.SuppressFinalize(this);
    }
}

public class StorageDriveDisplay
{
    public string Letter { get; }
    public string Label { get; }
    public string Model { get; }
    public string Type { get; }
    public long TotalBytes { get; }
    public long FreeBytes { get; }
    public long UsedBytes => TotalBytes - FreeBytes;
    public string FileSystem { get; }

    public double TotalSpace => TotalBytes / 1024.0 / 1024.0 / 1024.0;
    public double FreeSpace => FreeBytes / 1024.0 / 1024.0 / 1024.0;
    public double UsedSpace => UsedBytes / 1024.0 / 1024.0 / 1024.0;
    
    // UsedPercent needs a setter (even if empty) to avoid WPF TwoWay binding error
    public int UsedPercent 
    { 
        get => TotalBytes > 0 ? (int)(UsedBytes * 100 / TotalBytes) : 0;
        set { } // Empty setter to satisfy WPF binding - value is always calculated
    }

    public string DisplayName => $"{Letter} ({Model})";
    public string SizeInfo => $"{UsedSpace:F0} / {TotalSpace:F0} GB ({UsedPercent}%)";
    public override string ToString() => DisplayName;

    public StorageDriveDisplay(string letter, string model, string type, long totalBytes, long freeBytes, string fileSystem)
    {
        Letter = letter;
        Label = model;
        Model = model;
        Type = type;
        TotalBytes = totalBytes;
        FreeBytes = freeBytes;
        FileSystem = fileSystem;
    }
}
