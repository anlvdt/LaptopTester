using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using System.Collections.ObjectModel;
using System.Windows;

namespace LaptopTesterPro.UI.ViewModels;

public partial class ActiveWorkflowViewModel : ObservableObject, IDisposable
{
    private readonly IWorkflowService _workflowService;
    private readonly MainViewModel _mainViewModel;
    private readonly IDialogService _dialogService;
    private readonly HashSet<string> _autoSyncedTestIds = new(StringComparer.OrdinalIgnoreCase);
    private bool _isProcessing;
    private volatile bool _disposed;

    [ObservableProperty]
    private WorkflowProgress? _progress;

    [ObservableProperty]
    private string _workflowName = "";

    [ObservableProperty]
    private string _workflowDescription = "";

    [ObservableProperty]
    private double _progressPercent;

    [ObservableProperty]
    private string _progressText = "";

    [ObservableProperty]
    private string _estimatedTimeRemaining = "";

    [ObservableProperty]
    private ObservableCollection<WorkflowStepDisplayItem> _steps = new();

    [ObservableProperty]
    private WorkflowStep? _currentStep;

    [ObservableProperty]
    private bool _hasActiveWorkflow;

    [ObservableProperty]
    private int _completedCount;

    [ObservableProperty]
    private int _totalStepsCount;

    [ObservableProperty]
    private string _stepCounterText = "0/0";

    [ObservableProperty]
    private bool _isWorkflowComplete;

    [ObservableProperty]
    private bool _hasAutoSyncedSteps;

    [ObservableProperty]
    private string _autoSyncedText = "";

    public ActiveWorkflowViewModel(
        IWorkflowService workflowService,
        MainViewModel mainViewModel,
        IDialogService dialogService)
    {
        _workflowService = workflowService;
        _mainViewModel = mainViewModel;
        _dialogService = dialogService;

        // Don't subscribe to WorkflowCompleted - navigation is handled by WorkflowNavigationBar / ContinueNext
        _workflowService.WorkflowCancelled += OnWorkflowCancelled;
        TestResultsStore.Instance.ResultsChanged += OnStoreResultsChanged;

        RefreshProgress();
    }

    public void RefreshProgress()
    {
        // Try to restore workflow if not active
        if (!_workflowService.HasActiveWorkflow && _workflowService.CurrentProgress == null)
        {
            _workflowService.RestoreWorkflow();
        }

        if (_workflowService.HasActiveWorkflow)
        {
            SyncWorkflowWithStore(_workflowService, TestResultsStore.Instance, _autoSyncedTestIds);
        }

        Progress = _workflowService.CurrentProgress;
        HasActiveWorkflow = _workflowService.HasActiveWorkflow || (Progress != null && Progress.IsComplete);

        if (Progress != null)
        {
            WorkflowName = Progress.Definition.Name;
            WorkflowDescription = Progress.Definition.Description;
            ProgressPercent = Progress.ProgressPercent;
            CompletedCount = Progress.CompletedSteps + Progress.SkippedSteps;
            TotalStepsCount = Progress.TotalSteps;
            StepCounterText = $"{CompletedCount}/{TotalStepsCount}";
            IsWorkflowComplete = Progress.IsComplete;

            var currentIdx = CompletedCount + 1;
            var stepLabel = L("Workflow.Steps");
            ProgressText = $"{Math.Min(currentIdx, Progress.TotalSteps)}/{Progress.TotalSteps} {stepLabel}";
            CurrentStep = Progress.IsComplete ? null : (FindNextIncompleteStep(Progress) ?? Progress.CurrentStep);

            // Calculate estimated time remaining
            var remainingSteps = Math.Max(0, Progress.TotalSteps - CompletedCount);
            var avgTimePerStep = Progress.TotalSteps > 0
                ? Progress.Definition.EstimatedDuration.TotalMinutes / Progress.TotalSteps
                : 0;
            var remainingMinutes = (int)(remainingSteps * avgTimePerStep);
            var minLabel = L("Report.Minutes");
            EstimatedTimeRemaining = remainingMinutes > 0 ? $"~{remainingMinutes} {minLabel}" : L("Workflow.AlmostDone");

            var autoSyncedLabel = LOr("workflow.autoSynced", "Auto-synced");
            AutoSyncedText = autoSyncedLabel;

            // Build step display items
            var anyAutoSynced = false;
            Steps.Clear();
            foreach (var step in Progress.Definition.Steps)
            {
                var result = Progress.Results.FirstOrDefault(r => r.TestId == step.TestId);
                var status = result?.Status ?? WorkflowStepStatus.Pending;
                var isCurrent = CurrentStep?.TestId == step.TestId;
                var isAutoSynced = status != WorkflowStepStatus.Pending
                    && status != WorkflowStepStatus.InProgress
                    && (_autoSyncedTestIds.Contains(step.TestId) || HasMatchingStoreResult(TestResultsStore.Instance, step.TestId));
                if (isAutoSynced)
                    anyAutoSynced = true;

                Steps.Add(new WorkflowStepDisplayItem
                {
                    Order = step.Order,
                    TestId = step.TestId,
                    TestName = step.TestName,
                    Description = step.Description,
                    Status = status,
                    IsCurrent = isCurrent,
                    IsAutoSynced = isAutoSynced,
                    AutoSyncedLabel = isAutoSynced ? autoSyncedLabel : "",
                    StatusIcon = GetStatusIcon(status, isCurrent),
                    StatusColor = GetStatusColor(status, isCurrent),
                    StatusText = GetStatusText(status),
                    Details = result?.Details ?? ""
                });
            }

            HasAutoSyncedSteps = anyAutoSynced;
        }
        else
        {
            CompletedCount = 0;
            TotalStepsCount = 0;
            StepCounterText = "0/0";
            ProgressPercent = 0;
            IsWorkflowComplete = false;
            HasAutoSyncedSteps = false;
            AutoSyncedText = "";
            CurrentStep = null;
        }
    }

    /// <summary>
    /// Syncs pending or previously auto-synced workflow steps with completed results in <see cref="TestResultsStore"/>.
    /// </summary>
    internal static bool SyncWorkflowWithStore(
        IWorkflowService workflowService,
        TestResultsStore store,
        ISet<string>? autoSyncedTestIds = null)
    {
        var progress = workflowService.CurrentProgress;
        if (progress == null) return false;

        var changed = false;
        foreach (var step in progress.Definition.Steps)
        {
            var entry = ResolveStoreResultForStep(store, step.TestId);
            if (entry == null || entry.Status is TestStatus.NotStarted or TestStatus.Running)
                continue;

            var mappedStatus = MapTestStatus(entry.Status);
            var existing = progress.GetResultForStep(step.TestId);
            var isPending = existing == null || existing.Status is WorkflowStepStatus.Pending or WorkflowStepStatus.InProgress;
            var isPreviouslyAutoSynced = autoSyncedTestIds?.Contains(step.TestId) == true;

            if (isPending || (isPreviouslyAutoSynced && existing != null &&
                (existing.Status != mappedStatus || !string.Equals(existing.Details, entry.Details, StringComparison.Ordinal))))
            {
                var details = string.IsNullOrWhiteSpace(entry.Details)
                    ? entry.Status.ToString()
                    : entry.Details;
                workflowService.UpdateTestStatus(step.TestId, mappedStatus, details);
                autoSyncedTestIds?.Add(step.TestId);
                changed = true;
            }
        }

        return changed;
    }

    internal static WorkflowStep? FindNextIncompleteStep(
        WorkflowProgress progress,
        string? excludeTestId = null,
        int? preferredStartIndex = null)
    {
        var steps = progress.Definition.Steps;
        if (steps.Count == 0) return null;

        bool IsIncomplete(WorkflowStep s)
        {
            if (!string.IsNullOrEmpty(excludeTestId) &&
                string.Equals(s.TestId, excludeTestId, StringComparison.OrdinalIgnoreCase))
                return false;
            var result = progress.GetResultForStep(s.TestId);
            return result == null || result.Status is WorkflowStepStatus.Pending or WorkflowStepStatus.InProgress;
        }

        var startIdx = Math.Clamp(preferredStartIndex ?? progress.CurrentStepIndex, 0, steps.Count - 1);
        for (int i = startIdx; i < steps.Count; i++)
        {
            if (IsIncomplete(steps[i]))
                return steps[i];
        }
        for (int i = 0; i < startIdx; i++)
        {
            if (IsIncomplete(steps[i]))
                return steps[i];
        }
        return null;
    }

    internal static bool HasMatchingStoreResult(TestResultsStore store, string testId)
    {
        var entry = ResolveStoreResultForStep(store, testId);
        return entry != null && entry.Status is not TestStatus.NotStarted and not TestStatus.Running;
    }

    internal static TestResultEntry? ResolveStoreResultForStep(TestResultsStore store, string testId)
    {
        var keys = GetStoreTestNamesForStep(testId);
        TestResultEntry? fallback = null;
        foreach (var key in keys)
        {
            var entry = store.GetResult(key);
            if (entry == null || entry.Status is TestStatus.NotStarted or TestStatus.Running)
                continue;
            if (entry.Status == TestStatus.Failed)
                return entry;
            fallback ??= entry;
        }
        return fallback;
    }

    /// <summary>
    /// Computes the synchronized workflow navigation bar state for a given test view without requiring XAML instantiation.
    /// </summary>
    public static WorkflowNavBarState ComputeWorkflowNavBarState(
        IWorkflowService workflowService,
        TestResultsStore store,
        string testId,
        ILocalizationService? localization = null,
        ISet<string>? autoSyncedTestIds = null,
        WorkflowProgress? completedBarProgress = null)
    {
        var hadActive = workflowService.HasActiveWorkflow;
        if (hadActive)
        {
            SyncWorkflowWithStore(workflowService, store, autoSyncedTestIds);
        }

        var progress = workflowService.CurrentProgress;
        if (progress != null && hadActive && progress.IsComplete)
        {
            completedBarProgress = progress;
        }
        else if (progress == null || !ReferenceEquals(completedBarProgress, progress))
        {
            completedBarProgress = null;
        }

        if (progress != null && (workflowService.HasActiveWorkflow || ReferenceEquals(completedBarProgress, progress)))
        {
            var stepIndex = progress.Definition.Steps.FindIndex(s => s.TestId == testId);
            if (stepIndex >= 0)
            {
                var doneSteps = progress.CompletedSteps + progress.SkippedSteps;
                var stepResult = progress.GetResultForStep(testId);
                var isAutoSynced = stepResult != null &&
                                   stepResult.Status != WorkflowStepStatus.Pending &&
                                   stepResult.Status != WorkflowStepStatus.InProgress &&
                                   (autoSyncedTestIds?.Contains(testId) == true ||
                                    HasMatchingStoreResult(store, testId));
                var syncedLoc = localization?.Get("workflow.autoSynced");
                var autoSyncedText = !string.IsNullOrEmpty(syncedLoc) && syncedLoc != "workflow.autoSynced"
                    ? syncedLoc
                    : "Auto-synced";

                return new WorkflowNavBarState(
                    ShowBar: true,
                    StepIndex: stepIndex,
                    WorkflowName: progress.Definition.Name,
                    CurrentStepNumber: stepIndex + 1,
                    TotalSteps: progress.TotalSteps,
                    CompletedSteps: doneSteps,
                    StepCounterText: $"{doneSteps}/{progress.TotalSteps}",
                    ProgressPercent: progress.ProgressPercent,
                    CurrentTestName: progress.Definition.Steps[stepIndex].TestName,
                    IsAutoSynced: isAutoSynced,
                    AutoSyncedText: autoSyncedText,
                    IsWorkflowComplete: progress.IsComplete,
                    CanGoPrevious: stepIndex > 0,
                    CanGoNext: stepIndex < progress.TotalSteps - 1,
                    CompletedProgressRef: completedBarProgress);
            }
        }

        return new WorkflowNavBarState(
            ShowBar: false,
            StepIndex: 0,
            WorkflowName: string.Empty,
            CurrentStepNumber: 0,
            TotalSteps: 0,
            CompletedSteps: 0,
            StepCounterText: "0/0",
            ProgressPercent: 0,
            CurrentTestName: string.Empty,
            IsAutoSynced: false,
            AutoSyncedText: "Auto-synced",
            IsWorkflowComplete: false,
            CanGoPrevious: false,
            CanGoNext: false,
            CompletedProgressRef: completedBarProgress);
    }

    /// <summary>
    /// Resolves the navigation target for <c>ContinueNext</c> from a test view or overview.
    /// </summary>
    public static string ResolveContinueNextTarget(
        IWorkflowService workflowService,
        TestResultsStore store,
        string? currentTestId,
        int currentStepIndex = 0,
        ISet<string>? autoSyncedTestIds = null)
    {
        if (workflowService.HasActiveWorkflow)
        {
            SyncWorkflowWithStore(workflowService, store, autoSyncedTestIds);
        }

        var progress = workflowService.CurrentProgress;
        if (progress == null) return "WorkflowSelection";
        if (progress.IsComplete) return "Report";

        string? excludeId = null;
        if (!string.IsNullOrEmpty(currentTestId))
        {
            var currentResult = progress.GetResultForStep(currentTestId);
            var currentDone = currentResult != null &&
                              currentResult.Status is not WorkflowStepStatus.Pending and not WorkflowStepStatus.InProgress;
            excludeId = currentDone ? null : currentTestId;
        }

        var nextStep = FindNextIncompleteStep(progress, excludeId, currentStepIndex);
        if (nextStep != null)
            return nextStep.NavigationTarget;

        return progress.IsComplete ? "Report" : "ActiveWorkflow";
    }

    internal static IReadOnlyList<string> GetStoreTestNamesForStep(string testId) =>
        (testId ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "antifake" => new[] { TestNames.AntiFake },
            "physical" => new[] { TestNames.Physical },
            "display" => new[] { TestNames.Display },
            "keyboard" => new[] { TestNames.Keyboard },
            "battery" => new[] { TestNames.Battery },
            "storage" => new[] { TestNames.Storage },
            "temperature" => new[] { TestNames.Temperature },
            "benchmark" => new[] { TestNames.CPUBenchmark, TestNames.GPUBenchmark },
            "hardware" => new[] { TestNames.Hardware },
            "speaker" => new[] { TestNames.Speaker },
            "touchpad" => new[] { TestNames.Touchpad },
            "camera" => new[] { TestNames.Camera },
            "microphone" => new[] { TestNames.Microphone },
            "wifi" => new[] { TestNames.WiFi },
            "bluetooth" => new[] { TestNames.Bluetooth },
            "connectivity" => new[] { TestNames.WiFi, TestNames.Bluetooth },
            "usb" => new[] { TestNames.USB },
            "charger" => new[] { TestNames.Charger },
            "driverhealth" => new[] { TestNames.DriverHealth },
            "startupaudit" => new[] { TestNames.StartupAudit },
            "license" => new[] { TestNames.License },
            "ram" => new[] { TestNames.RAM },
            _ => Array.Empty<string>()
        };

    private static WorkflowStepStatus MapTestStatus(TestStatus status) => status switch
    {
        TestStatus.Passed => WorkflowStepStatus.Passed,
        TestStatus.Failed => WorkflowStepStatus.Failed,
        TestStatus.Warning => WorkflowStepStatus.Warning,
        TestStatus.Skipped => WorkflowStepStatus.Skipped,
        _ => WorkflowStepStatus.Pending
    };

    private static string LOr(string key, string fallback)
    {
        var value = L(key);
        return !string.IsNullOrEmpty(value) && !string.Equals(value, key, StringComparison.Ordinal)
            ? value
            : fallback;
    }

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
        catch (Exception ex) { Serilog.Log.Debug(ex, "[ActiveWorkflow] L() fallback for key: {Key}", key); }
        return Application.Current?.Resources[key] as string ?? key;
    }

    private string GetStatusText(WorkflowStepStatus status)
    {
        return status switch
        {
            WorkflowStepStatus.Passed => L("Workflow.StatusPassed"),
            WorkflowStepStatus.Failed => L("Workflow.StatusFailed"),
            WorkflowStepStatus.Warning => L("Workflow.StatusWarning"),
            WorkflowStepStatus.Skipped => L("Workflow.StatusSkipped"),
            _ => ""
        };
    }

    private string GetStatusIcon(WorkflowStepStatus status, bool isCurrent)
    {
        if (isCurrent) return "\uE768"; // Play icon
        return status switch
        {
            WorkflowStepStatus.Passed => "\uE73E",   // Checkmark
            WorkflowStepStatus.Failed => "\uE711",   // X
            WorkflowStepStatus.Warning => "\uE7BA",  // Warning
            WorkflowStepStatus.Skipped => "\uE72B",  // Skip
            _ => "\uE916"                             // Clock/Pending
        };
    }

    private string GetStatusColor(WorkflowStepStatus status, bool isCurrent)
    {
        if (isCurrent) return "Accent";
        return status switch
        {
            WorkflowStepStatus.Passed => "Success",
            WorkflowStepStatus.Failed => "Error",
            WorkflowStepStatus.Warning => "Warning",
            WorkflowStepStatus.Skipped => "TextMuted",
            _ => "TextMuted"
        };
    }

    [RelayCommand]
    private void GoToCurrentTest()
    {
        var target = CurrentStep ?? (Progress != null ? FindNextIncompleteStep(Progress) : null);
        if (target != null)
        {
            _mainViewModel.NavigateToCommand.Execute(target.NavigationTarget);
        }
    }

    [RelayCommand]
    private void ContinueNext()
    {
        if (_isProcessing) return;

        RefreshProgress();
        if (Progress == null) return;

        var nextStep = FindNextIncompleteStep(Progress);
        if (nextStep != null)
        {
            _mainViewModel.NavigateToCommand.Execute(nextStep.NavigationTarget);
        }
        else
        {
            _mainViewModel.NavigateToCommand.Execute("Report");
        }
    }

    [RelayCommand]
    private void SkipCurrentTest()
    {
        if (_isProcessing) return;
        if (!_dialogService.ShowConfirmDialog(
                L("workflow.confirmTitle"),
                L("workflow.confirmSkip")))
            return;
        _isProcessing = true;
        
        try
        {
            var currentId = CurrentStep?.TestId ?? _workflowService.CurrentProgress?.CurrentStep?.TestId;
            if (!string.IsNullOrEmpty(currentId))
            {
                _autoSyncedTestIds.Remove(currentId);
                _workflowService.UpdateTestStatus(currentId, WorkflowStepStatus.Skipped, L("quicktest.skipped"));
            }
            else
            {
                _workflowService.SkipCurrentTest();
            }
            RefreshProgress();

            // Check if workflow is complete
            if (Progress?.IsComplete == true)
            {
                _mainViewModel.NavigateToCommand.Execute("Report");
            }
        }
        finally
        {
            _isProcessing = false;
        }
    }

    [RelayCommand]
    private void CancelWorkflow()
    {
        if (_isProcessing) return;
        if (!_dialogService.ShowConfirmDialog(
                L("workflow.confirmTitle"),
                L("workflow.confirmCancel")))
            return;
        _isProcessing = true;
        try
        {
            _workflowService.CancelWorkflow();
            _autoSyncedTestIds.Clear();
            HasActiveWorkflow = false;
            Progress = null;
            Steps.Clear();
            _mainViewModel.NavigateToCommand.Execute("WorkflowSelection");
        }
        finally
        {
            _isProcessing = false;
        }
    }

    [RelayCommand]
    private void MarkCurrentAsPassed()
    {
        if (_isProcessing || CurrentStep == null) return;
        _isProcessing = true;
        
        try
        {
            var testId = CurrentStep.TestId;
            _autoSyncedTestIds.Remove(testId);
            var passedText = L("Status.Passed");
            _workflowService.UpdateTestStatus(testId, WorkflowStepStatus.Passed, passedText);
            RefreshProgress();
            
            // Check if workflow is complete
            if (Progress?.IsComplete == true)
            {
                _mainViewModel.NavigateToCommand.Execute("Report");
            }
        }
        finally
        {
            _isProcessing = false;
        }
    }

    [RelayCommand]
    private void MarkCurrentAsFailed()
    {
        if (_isProcessing || CurrentStep == null) return;
        if (!_dialogService.ShowConfirmDialog(
                L("workflow.confirmTitle"),
                L("workflow.confirmFail")))
            return;
        _isProcessing = true;
        
        try
        {
            var testId = CurrentStep.TestId;
            _autoSyncedTestIds.Remove(testId);
            var failedText = L("Status.Failed");
            _workflowService.UpdateTestStatus(testId, WorkflowStepStatus.Failed, failedText);
            RefreshProgress();
            
            // Check if workflow is complete
            if (Progress?.IsComplete == true)
            {
                _mainViewModel.NavigateToCommand.Execute("Report");
            }
        }
        finally
        {
            _isProcessing = false;
        }
    }

    private void OnStoreResultsChanged(object? sender, EventArgs e)
    {
        if (_disposed) return;

        void Apply()
        {
            if (_disposed) return;
            RefreshProgress();
        }

        var dispatcher = Application.Current?.Dispatcher;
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

    private void OnWorkflowCancelled(object? sender, EventArgs e)
    {
        if (_disposed) return;

        void Apply()
        {
            if (_disposed) return;
            _autoSyncedTestIds.Clear();
            HasActiveWorkflow = false;
            Progress = null;
            Steps.Clear();
        }

        var dispatcher = Application.Current?.Dispatcher;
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

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _workflowService.WorkflowCancelled -= OnWorkflowCancelled;
        TestResultsStore.Instance.ResultsChanged -= OnStoreResultsChanged;
        GC.SuppressFinalize(this);
    }
}

public class WorkflowStepDisplayItem
{
    public int Order { get; set; }
    public string TestId { get; set; } = "";
    public string TestName { get; set; } = "";
    public string Description { get; set; } = "";
    public WorkflowStepStatus Status { get; set; }
    public bool IsCurrent { get; set; }
    public bool IsAutoSynced { get; set; }
    public string AutoSyncedLabel { get; set; } = "";
    public string StatusIcon { get; set; } = "";
    public string StatusColor { get; set; } = "";
    public string StatusText { get; set; } = "";
    public string Details { get; set; } = "";

    public override string ToString() =>
        string.IsNullOrWhiteSpace(StatusText) ? $"{Order}. {TestName}" : $"{Order}. {TestName} ({StatusText})";
}

public record WorkflowNavBarState(
    bool ShowBar,
    int StepIndex,
    string WorkflowName,
    int CurrentStepNumber,
    int TotalSteps,
    int CompletedSteps,
    string StepCounterText,
    double ProgressPercent,
    string CurrentTestName,
    bool IsAutoSynced,
    string AutoSyncedText,
    bool IsWorkflowComplete,
    bool CanGoPrevious,
    bool CanGoNext,
    WorkflowProgress? CompletedProgressRef);
