using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI;
using System.Collections.ObjectModel;
using System.IO;
using System.Text;

namespace LaptopTesterPro.UI.ViewModels;

public partial class ReportViewModel : ObservableObject
{
    private readonly IReportService? _reportService;
    private readonly IHardwareService? _hardwareService;
    private readonly IWorkflowService? _workflowService;
    private readonly ISettingsService? _settingsService;
    private readonly TestResultsStore _resultsStore;

    // Localization helper - uses LocalizationService (reliable) with XAML fallback
    private static string L(string key)
    {
        // Primary: LocalizationService via DI
        try
        {
            var locService = App.Services?.GetService(typeof(ILocalizationService)) as ILocalizationService;
            if (locService != null)
            {
                var value = locService.Get(key);
                if (!string.IsNullOrEmpty(value) && value != key)
                    return value;
            }
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[ReportViewModel] Loc DI not ready: {ex.Message}"); }
        
        // Fallback: XAML resources
        var xamlValue = System.Windows.Application.Current?.Resources[key] as string;
        if (!string.IsNullOrEmpty(xamlValue) && xamlValue != key)
            return xamlValue;
        
        return key;
    }

    [ObservableProperty]
    private bool _isGenerating;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResults))]
    private int _totalTests;

    /// <summary>False when no tests captured yet — show empty CTA on Report page.</summary>
    public bool HasResults => TotalTests > 0;

    [ObservableProperty]
    private int _passedTests;

    [ObservableProperty]
    private int _failedTests;

    [ObservableProperty]
    private int _warningTests;

    [ObservableProperty]
    private int _skippedTests;

    [ObservableProperty]
    private string _overallStatus = "";

    [ObservableProperty]
    private string _overallStatusColor = "TextMuted";

    [ObservableProperty]
    private string _reportDate = DateTime.Now.ToString("dd/MM/yyyy HH:mm");

    [ObservableProperty]
    private string _deviceName = "Laptop Test";

    [ObservableProperty]
    private string _deviceModel = "";

    [ObservableProperty]
    private string _statusMessage = "";

    [ObservableProperty]
    private FullTestReport? _currentReport;

    [ObservableProperty]
    private bool _hasWorkflowResults;

    [ObservableProperty]
    private string _workflowName = "";

    [ObservableProperty]
    private string _workflowDuration = "";

    /// <summary>
    /// Selected source filter for report generation
    /// </summary>
    [ObservableProperty]
    private TestSource? _selectedSource;

    /// <summary>
    /// Selected source option for ComboBox binding
    /// </summary>
    [ObservableProperty]
    private SourceFilterOption? _selectedSourceOption;

    /// <summary>
    /// Available source options for filtering
    /// </summary>
    public ObservableCollection<SourceFilterOption> SourceOptions { get; } = new()
    {
        new SourceFilterOption(null, L("report.sourceAll")),
        new SourceFilterOption(TestSource.QuickTest, L("report.sourceQuickTest")),
        new SourceFilterOption(TestSource.Workflow, L("report.sourceWorkflow")),
        new SourceFilterOption(TestSource.Manual, L("report.sourceManual"))
    };

    public ObservableCollection<TestResultDisplay> TestResults { get; } = new();
    public ObservableCollection<TestResultDisplay> HardwareResults { get; } = new();
    public ObservableCollection<TestResultDisplay> DeviceResults { get; } = new();

    [ObservableProperty]
    private string _notes = "";

    [ObservableProperty]
    private string _overallRating = "";

    [ObservableProperty]
    private bool _isBlackAndWhite;

    [ObservableProperty]
    private double _passRate;

    [ObservableProperty]
    private string _passRateColor = "TextMuted";

    [ObservableProperty]
    private bool _showCelebration;

    [ObservableProperty]
    private bool _includeNotesInExport = true;

    public ReportViewModel() : this(null, null, null, null) { }

    public ReportViewModel(IReportService? reportService, IHardwareService? hardwareService, IWorkflowService? workflowService = null, ISettingsService? settingsService = null)
    {
        _reportService = reportService;
        _hardwareService = hardwareService;
        _workflowService = workflowService;
        _settingsService = settingsService;
        _resultsStore = TestResultsStore.Instance;
        
        // Initialize localized strings
        _overallStatus = L("Report.NoData");
        _statusMessage = "";
        _overallRating = L("Report.NotRated");
        
        // Subscribe to result updates
        _resultsStore.ResultUpdated += OnResultUpdated;
        _resultsStore.ResultsCleared += OnResultsCleared;
        
        LoadDefaultResults();
        
        // Load any existing results from store
        LoadFromStore();
        
        // Check for workflow results
        LoadWorkflowResults();
    }
    
    /// <summary>
    /// Called when navigating to Report view - refresh data from store
    /// </summary>
    public async Task RefreshFromStoreAsync()
    {
        await GenerateReportAsync();
    }

    private void LoadWorkflowResults()
    {
        if (_workflowService == null) return;
        
        // Try to restore workflow
        _workflowService.RestoreWorkflow();
        var progress = _workflowService.CurrentProgress;
        
        if (progress != null && progress.IsComplete)
        {
            HasWorkflowResults = true;
            WorkflowName = progress.Definition.Name;
            
            var duration = progress.CompletedAt.HasValue 
                ? progress.CompletedAt.Value - progress.StartedAt 
                : DateTime.Now - progress.StartedAt;
            WorkflowDuration = $"{(int)duration.TotalMinutes} {L("Report.Minutes")}";
            
            // Merge workflow results into the same projections used by manual
            // and Quick Test data. Clearing only TestResults left group rows stale.
            foreach (var step in progress.Definition.Steps)
            {
                var result = progress.Results.FirstOrDefault(r => r.TestId == step.TestId);
                var status = result?.Status ?? WorkflowStepStatus.Pending;
                
                var testStatus = status switch
                {
                    WorkflowStepStatus.Passed => TestStatus.Passed,
                    WorkflowStepStatus.Failed => TestStatus.Failed,
                    WorkflowStepStatus.Warning => TestStatus.Warning,
                    WorkflowStepStatus.Skipped => TestStatus.Skipped,
                    _ => TestStatus.NotStarted
                };
                
                ApplyResultToCollections(step.TestName, testStatus, result?.Details ?? L("Test.NotTested"));
            }
            
            UpdateSummary();
            StatusMessage = $"{L("Report.WorkflowResult")} '{WorkflowName}'";
        }
    }

    private void OnResultUpdated(object? sender, TestResultEntry entry)
    {
        System.Windows.Application.Current?.Dispatcher.Invoke(() =>
        {
            var localizedTestName = L(entry.TestName);
            ApplyResultToCollections(localizedTestName, entry.Status, entry.Details);
            UpdateSummary();
        });
    }

    private void OnResultsCleared(object? sender, EventArgs e)
    {
        System.Windows.Application.Current?.Dispatcher.Invoke(() =>
        {
            LoadDefaultResults();
        });
    }

    private void LoadFromStore(bool includeAllSources = false)
    {
        // Always rebuild the three projections from one canonical baseline. This
        // prevents source changes and page refreshes from leaving stale group rows.
        LoadDefaultResults();

        // Get results filtered by source if selected
        var storedResults = !includeAllSources && SelectedSource.HasValue
            ? _resultsStore.GetResultsBySource(SelectedSource.Value)
            : _resultsStore.GetAllResults();
            
        foreach (var kvp in storedResults)
        {
            // kvp.Key is a localization key like "testName.hardware"
            var localizedTestName = L(kvp.Key);
            ApplyResultToCollections(localizedTestName, kvp.Value.Status, kvp.Value.Details);
        }
        UpdateSummary();
    }

    private void ApplyResultToCollections(string testName, TestStatus status, string? details)
    {
        ReplaceResult(TestResults, testName, status, details, addWhenMissing: true);
        ReplaceResult(HardwareResults, testName, status, details, addWhenMissing: false);
        ReplaceResult(DeviceResults, testName, status, details, addWhenMissing: false);
    }

    private static void ReplaceResult(
        ObservableCollection<TestResultDisplay> collection,
        string testName,
        TestStatus status,
        string? details,
        bool addWhenMissing)
    {
        var existing = collection.FirstOrDefault(r => r.TestName == testName);
        var replacement = new TestResultDisplay(testName, status, details ?? string.Empty)
        {
            Icon = existing?.Icon ?? string.Empty
        };

        if (existing != null)
            collection[collection.IndexOf(existing)] = replacement;
        else if (addWhenMissing)
            collection.Add(replacement);
    }

    private void LoadDefaultResults()
    {
        TestResults.Clear();
        HardwareResults.Clear();
        DeviceResults.Clear();
        
        // Hardware tests - use testName.* keys to match TestResultsStore
        var hwTests = new[]
        {
            new TestResultDisplay(L(TestNames.Hardware), TestStatus.NotStarted, L("status.notTested")) { Icon = "\uE950" },
            new TestResultDisplay(L(TestNames.CPUBenchmark), TestStatus.NotStarted, L("status.notTested")) { Icon = "\uE9D9" },
            new TestResultDisplay(L(TestNames.GPUBenchmark), TestStatus.NotStarted, L("status.notTested")) { Icon = "\uE7F4" },
            new TestResultDisplay(L(TestNames.RAM), TestStatus.NotStarted, L("status.notTested")) { Icon = "\uE964" },
            new TestResultDisplay(L(TestNames.Storage), TestStatus.NotStarted, L("status.notTested")) { Icon = "\uEDA2" },
            new TestResultDisplay(L(TestNames.Battery), TestStatus.NotStarted, L("status.notTested")) { Icon = "\uE83E" },
            new TestResultDisplay(L(TestNames.Temperature), TestStatus.NotStarted, L("status.notTested")) { Icon = "\uE9CA" },
            new TestResultDisplay(L(TestNames.AntiFake), TestStatus.NotStarted, L("status.notTested")) { Icon = "\uE72E" },
        };
        
        // Device tests - use testName.* keys to match TestResultsStore
        var devTests = new[]
        {
            new TestResultDisplay(L(TestNames.Keyboard), TestStatus.NotStarted, L("status.notTested")) { Icon = "\uE92E" },
            new TestResultDisplay(L(TestNames.Touchpad), TestStatus.NotStarted, L("status.notTested")) { Icon = "\uE962" },
            new TestResultDisplay(L(TestNames.Display), TestStatus.NotStarted, L("status.notTested")) { Icon = "\uE7F4" },
            new TestResultDisplay(L(TestNames.Speaker), TestStatus.NotStarted, L("status.notTested")) { Icon = "\uE995" },
            new TestResultDisplay(L(TestNames.Microphone), TestStatus.NotStarted, L("status.notTested")) { Icon = "\uE720" },
            new TestResultDisplay(L(TestNames.Camera), TestStatus.NotStarted, L("status.notTested")) { Icon = "\uE722" },
            new TestResultDisplay(L(TestNames.USB), TestStatus.NotStarted, L("status.notTested")) { Icon = "\uE88E" },
            new TestResultDisplay(L(TestNames.WiFi), TestStatus.NotStarted, L("status.notTested")) { Icon = "\uE701" },
            new TestResultDisplay(L(TestNames.Bluetooth), TestStatus.NotStarted, L("status.notTested")) { Icon = "\uE702" },
        };
        
        foreach (var t in hwTests)
        {
            HardwareResults.Add(t);
            TestResults.Add(t);
        }
        
        foreach (var t in devTests)
        {
            DeviceResults.Add(t);
            TestResults.Add(t);
        }

        UpdateSummary();
    }

    private void UpdateSummary()
    {
        TotalTests = TestResults.Count;
        PassedTests = TestResults.Count(r => r.Status == TestStatus.Passed);
        FailedTests = TestResults.Count(r => r.Status == TestStatus.Failed);
        WarningTests = TestResults.Count(r => r.Status == TestStatus.Warning);
        SkippedTests = TestResults.Count(r => r.Status == TestStatus.Skipped);

        var testedCount = PassedTests + FailedTests + WarningTests;
        var notTestedCount = TestResults.Count(r => r.Status == TestStatus.NotStarted);
        
        // Calculate pass rate based on TESTED items only (not total)
        var completionRate = TotalTests > 0 ? (double)testedCount / TotalTests * 100 : 0;
        PassRate = testedCount > 0 ? (double)PassedTests / testedCount * 100 : 0;
        PassRateColor = PassRate >= VerdictBands.GoodMin ? "Success"
            : PassRate >= VerdictBands.PoorMin ? "Warning" : "Error";
        
        // Show celebration when all tests pass and completion >= 80%
        ShowCelebration = testedCount > 0 && FailedTests == 0 && WarningTests == 0 && completionRate >= VerdictBands.GoodMin;
        
        var hasFailedCritical = TestResults.Any(r =>
            r.Status == TestStatus.Failed && VerdictBands.IsCriticalTestName(r.TestName));
        var criticalNotTested = TestResults
            .Where(r => r.Status == TestStatus.NotStarted)
            .Any(r => VerdictBands.IsCriticalTestName(r.TestName));
        
        // === UNIFIED EVALUATION LOGIC (VerdictBands) ===
        if (hasFailedCritical)
        {
            OverallStatus = L("Report.Failed");
            OverallStatusColor = "Error";
            OverallRating = L("Report.DontBuy");
        }
        else if (completionRate < VerdictBands.InsufficientCompletionPercent)
        {
            OverallStatus = L("Report.Incomplete");
            OverallStatusColor = "TextMuted";
            OverallRating = L("Report.NeedMoreTests");
        }
        else if (FailedTests > 0 || WarningTests > 0 || PassRate < VerdictBands.GoodMin || criticalNotTested)
        {
            OverallStatus = L("Report.PassedWithWarning");
            OverallStatusColor = "Warning";
            if (criticalNotTested)
                OverallRating = L("Report.MissingCriticalTests");
            else if (PassRate < VerdictBands.GoodMin)
                OverallRating = L("Report.Acceptable");
            else
                OverallRating = L("Report.ConsiderCarefully");
        }
        // 3. PASSED: pass rate >= 80%, no Failed/Warning, sufficient tests
        else if (testedCount > 0)
        {
            OverallStatus = L("Report.Passed");
            OverallStatusColor = "Success";
            OverallRating = L("Report.WorthBuying");
        }
        else
        {
            OverallStatus = L("Report.NoData");
            OverallStatusColor = "TextMuted";
            OverallRating = L("Report.NotRated");
        }
    }

    [RelayCommand]
    private async Task GenerateReportAsync()
    {
        IsGenerating = true;
        StatusMessage = L("Report.Collecting");

        try
        {
            // Get system info
            if (_hardwareService != null)
            {
                var systemInfo = await _hardwareService.GetSystemInfoAsync();
                DeviceName = systemInfo.Manufacturer;
                DeviceModel = systemInfo.Model;
            }

            ReportDate = DateTime.Now.ToString("dd/MM/yyyy HH:mm");

            // Refresh every projection from the same store snapshot before export.
            // Export intentionally includes all sources, regardless of the UI filter.
            LoadFromStore(includeAllSources: true);

            // Generate report with full details
            if (_reportService != null)
            {
                // Pass both status and details - use TestName directly (already localized)
                var testData = new Dictionary<string, object>();
                foreach (var r in TestResults)
                {
                    // Ensure TestName is not empty
                    var name = string.IsNullOrWhiteSpace(r.TestName) ? "Unknown" : r.TestName;
                    testData[name] = new { Status = r.Status.ToString(), Details = r.Details ?? "" };
                }

                CurrentReport = await _reportService.GenerateReportAsync(testData);
            }

            UpdateSummary();
            StatusMessage = L("Report.Generated");
        }
        catch (Exception ex)
        {
            StatusMessage = $"{L("Report.Error")}: {ex.Message}";
        }
        finally
        {
            IsGenerating = false;
        }
    }

    [RelayCommand]
    private async Task ExportPdfAsync()
    {
        await ExportPdfInternalAsync(IsBlackAndWhite);
    }

    private async Task ExportPdfInternalAsync(bool blackAndWhite)
    {
        if (_reportService == null)
        {
            StatusMessage = string.Format(L("common.serviceUnavailable"), "Report");
            return;
        }

        var maskSensitive = _settingsService?.Settings.MaskSensitiveData ?? false;
        
        // Auto-generate report if not exists
        if (CurrentReport == null)
        {
            await GenerateReportAsync();
        }
        
        if (CurrentReport == null)
        {
            StatusMessage = L("common.cannotGenerate");
            return;
        }

        IsGenerating = true;
        StatusMessage = blackAndWhite ? L("Report.ExportingPDFBW") : L("Report.ExportingPDF");

        try
        {
            var suffix = blackAndWhite ? "_BW" : "";
            var outputPath = GetExportPath($"LaptopTest_Report_{DateTime.Now:yyyyMMdd_HHmmss}{suffix}.pdf");

            string path;
            var notesToInclude = IncludeNotesInExport && !string.IsNullOrWhiteSpace(Notes) ? Notes : null;
            
            if (notesToInclude != null)
            {
                path = blackAndWhite 
                    ? await _reportService.ExportToPdfBWWithNotesAsync(CurrentReport, outputPath, notesToInclude, false, maskSensitive)
                    : await _reportService.ExportToPdfWithNotesAsync(CurrentReport, outputPath, notesToInclude, false, maskSensitive);
            }
            else
            {
                path = blackAndWhite 
                    ? await _reportService.ExportToPdfBWAsync(CurrentReport, outputPath, false, maskSensitive)
                    : await _reportService.ExportToPdfAsync(CurrentReport, outputPath, false, maskSensitive);
            }
            
            StatusMessage = $"{L("Report.Exported")}: {path}";
            
            OpenExportedFile(path);
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PDF export failed");
            StatusMessage = $"{L("Report.Error")}: {ex.Message}";
        }
        finally
        {
            IsGenerating = false;
        }
    }

    [RelayCommand]
    private async Task ExportHtmlAsync()
    {
        if (_reportService == null)
        {
            StatusMessage = string.Format(L("common.serviceUnavailable"), "Report");
            return;
        }

        var maskSensitive = _settingsService?.Settings.MaskSensitiveData ?? false;
        
        // Auto-generate report if not exists
        if (CurrentReport == null)
        {
            await GenerateReportAsync();
        }
        
        if (CurrentReport == null)
        {
            StatusMessage = L("common.cannotGenerate");
            return;
        }

        IsGenerating = true;
        StatusMessage = L("Report.ExportingHTML");

        try
        {
            var suffix = IsBlackAndWhite ? "_BW" : "";
            var outputPath = GetExportPath($"LaptopTest_Report_{DateTime.Now:yyyyMMdd_HHmmss}{suffix}.html");

            string path;
            var notesToInclude = IncludeNotesInExport && !string.IsNullOrWhiteSpace(Notes) ? Notes : null;
            
            if (notesToInclude != null)
            {
                path = IsBlackAndWhite
                    ? await _reportService.ExportToHtmlBWWithNotesAsync(CurrentReport, outputPath, notesToInclude, false, maskSensitive)
                    : await _reportService.ExportToHtmlWithNotesAsync(CurrentReport, outputPath, notesToInclude, false, maskSensitive);
            }
            else
            {
                path = IsBlackAndWhite
                    ? await _reportService.ExportToHtmlBWAsync(CurrentReport, outputPath, false, maskSensitive)
                    : await _reportService.ExportToHtmlAsync(CurrentReport, outputPath, false, maskSensitive);
            }
            
            StatusMessage = $"{L("Report.Exported")}: {path}";
            
            OpenExportedFile(path);
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "HTML export failed");
            StatusMessage = $"{L("Report.Error")}: {ex.Message}";
        }
        finally
        {
            IsGenerating = false;
        }
    }

    [RelayCommand]
    private async Task ExportBuyerSummaryAsync()
    {
        if (_reportService == null)
        {
            StatusMessage = string.Format(L("common.serviceUnavailable"), "Report");
            return;
        }

        // Auto-generate report if not exists
        if (CurrentReport == null)
        {
            await GenerateReportAsync();
        }

        if (CurrentReport == null)
        {
            StatusMessage = L("common.cannotGenerate");
            return;
        }

        IsGenerating = true;
        StatusMessage = L("Report.ExportingBuyerSummary");

        try
        {
            var outputPath = GetExportPath($"LaptopTest_BuyerSummary_{DateTime.Now:yyyyMMdd_HHmmss}.html");

            // Serial is always masked inside GenerateBuyerSummaryHtml.
            var html = _reportService.GenerateBuyerSummaryHtml(CurrentReport);
            await File.WriteAllTextAsync(outputPath, html);

            StatusMessage = $"{L("Report.Exported")}: {outputPath}";
            OpenExportedFile(outputPath);
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "Buyer summary export failed");
            StatusMessage = $"{L("Report.Error")}: {ex.Message}";
        }
        finally
        {
            IsGenerating = false;
        }
    }

    [RelayCommand]
    private async Task ExportJsonAsync()
    {
        if (_reportService == null)
        {
            StatusMessage = string.Format(L("common.serviceUnavailable"), "Report");
            return;
        }

        // Same as PDF/HTML: build report from current results if needed
        if (CurrentReport == null)
        {
            await GenerateReportAsync();
        }
        
        if (CurrentReport == null)
        {
            StatusMessage = L("common.noReportToExport");
            return;
        }

        IsGenerating = true;
        StatusMessage = L("Report.ExportingJSON");

        try
        {
            var outputPath = GetExportPath($"LaptopTest_Report_{DateTime.Now:yyyyMMdd_HHmmss}.json");

            var maskSensitive = _settingsService?.Settings.MaskSensitiveData ?? false;
            var path = await _reportService.ExportToJsonAsync(CurrentReport, outputPath, maskSensitive);
            StatusMessage = $"{L("Report.Exported")}: {path}";
            OpenExportedFile(path);
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "JSON export failed");
            StatusMessage = $"{L("Report.Error")}: {ex.Message}";
        }
        finally
        {
            IsGenerating = false;
        }
    }

    /// <summary>Desktop if available, else Documents\LaptopTesterReports.</summary>
    private static string GetExportPath(string fileName)
    {
        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        if (string.IsNullOrWhiteSpace(desktop) || !Directory.Exists(desktop))
        {
            var docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            desktop = Path.Combine(docs, "LaptopTesterReports");
        }

        Directory.CreateDirectory(desktop);
        return Path.Combine(desktop, fileName);
    }

    private static void OpenExportedFile(string path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return;
            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = path,
                UseShellExecute = true
            };
            System.Diagnostics.Process.Start(psi);
        }
        catch (Exception ex)
        {
            Serilog.Log.Warning(ex, "Could not open exported file {Path}", path);
        }
    }

    [RelayCommand]
    private async Task PrintReportAsync()
    {
        await PrintReportInternalAsync(IsBlackAndWhite);
    }

    private async Task PrintReportInternalAsync(bool blackAndWhite)
    {
        IsGenerating = true;
        StatusMessage = L("Report.PreparingPrint");

        try
        {
            // Generate report if not exists
            if (CurrentReport == null)
            {
                await GenerateReportAsync();
            }

            if (CurrentReport == null)
            {
                StatusMessage = L("Report.NoReportToPrint");
                return;
            }

            var maskSensitive = _settingsService?.Settings.MaskSensitiveData ?? false;
            var suffix = blackAndWhite ? "_BW" : "";
            var tempPath = Path.Combine(Path.GetTempPath(), $"LaptopTest_Print_{DateTime.Now:yyyyMMdd_HHmmss}{suffix}.html");

            if (_reportService == null)
            {
                StatusMessage = L("report.printUnavailable");
                return;
            }

            await _reportService.ExportToHtmlAsync(CurrentReport, tempPath, false, maskSensitive);

            // Open in default browser - user can print from there
            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = tempPath,
                UseShellExecute = true
            };
            System.Diagnostics.Process.Start(psi);

            StatusMessage = L("Report.OpenedForPrint");
        }
        catch (Exception ex)
        {
            StatusMessage = $"{L("Report.Error")}: {ex.Message}";
        }
        finally
        {
            IsGenerating = false;
        }
    }

    [RelayCommand]
    private void UpdateTestResult(TestResultDisplay result)
    {
        ApplyResultToCollections(result.TestName, result.Status, result.Details);
        UpdateSummary();
    }

    [RelayCommand]
    private void ClearResults()
    {
        TestResults.Clear();
        TotalTests = 0;
        PassedTests = 0;
        FailedTests = 0;
        WarningTests = 0;
        OverallStatus = L("Report.NoData");
        OverallStatusColor = "TextMuted";
        StatusMessage = L("Report.Cleared");
    }

    /// <summary>
    /// Filter results by source and refresh display
    /// </summary>
    [RelayCommand]
    private void FilterBySource(SourceFilterOption? option)
    {
        SelectedSource = option?.Source;
        LoadFromStore();
        StatusMessage = option?.Source == null 
            ? L("Report.ShowingAll") 
            : $"{L("Report.FilteredBy")}: {option.DisplayName}";
    }

    [RelayCommand]
    private void StartShopCheckout()
    {
        if (System.Windows.Application.Current?.MainWindow?.DataContext is MainViewModel mainVm)
            mainVm.NavigateToCommand.Execute("ShopCheckout");
    }

    [RelayCommand]
    private void StartQuickTest()
    {
        if (System.Windows.Application.Current?.MainWindow?.DataContext is MainViewModel mainVm)
            mainVm.NavigateToCommand.Execute("QuickTest");
    }

    partial void OnSelectedSourceChanged(TestSource? value)
    {
        LoadFromStore();
    }

    partial void OnSelectedSourceOptionChanged(SourceFilterOption? value)
    {
        SelectedSource = value?.Source;
    }
}

/// <summary>
/// Option for source filter dropdown
/// </summary>
public class SourceFilterOption
{
    public TestSource? Source { get; }
    public string DisplayName { get; }

    public SourceFilterOption(TestSource? source, string displayName)
    {
        Source = source;
        DisplayName = displayName;
    }

    public override string ToString() => DisplayName;
}

public class TestResultDisplay
{
    // Localization helper - uses LocalizationService (reliable) with XAML fallback
    private static string L(string key)
    {
        try
        {
            var locService = App.Services?.GetService(typeof(ILocalizationService)) as ILocalizationService;
            if (locService != null)
            {
                var value = locService.Get(key);
                if (!string.IsNullOrEmpty(value) && value != key)
                    return value;
            }
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[ReportViewModel] Nested loc failed: {ex.Message}"); }
        return System.Windows.Application.Current?.Resources[key] as string ?? key;
    }
        
    public string TestName { get; }
    public TestStatus Status { get; set; }
    public string Details { get; }
    public string Icon { get; set; } = "\uE9D9";
    
    public string StatusIcon => Status switch
    {
        TestStatus.Passed => "✓",
        TestStatus.Failed => "✗",
        TestStatus.Warning => "⚠",
        TestStatus.Running => "⟳",
        TestStatus.NotStarted => "○",
        _ => "○"
    };

    public string StatusColor => Status switch
    {
        TestStatus.Passed => "Success",
        TestStatus.Failed => "Error",
        TestStatus.Warning => "Warning",
        TestStatus.Running => "Info",
        _ => "TextMuted"
    };

    public string StatusText => Status switch
    {
        TestStatus.Passed => L("Status.Passed"),
        TestStatus.Failed => L("Status.Failed"),
        TestStatus.Warning => L("Status.Warning"),
        TestStatus.Running => L("Status.Testing"),
        TestStatus.NotStarted => L("Status.NotTested"),
        TestStatus.Skipped => L("Btn.Skip"),
        _ => "N/A"
    };

    public TestResultDisplay(string testName, TestStatus status, string details)
    {
        TestName = testName;
        Status = status;
        Details = details;
    }
}
