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

    public ActiveWorkflowViewModel(
        IWorkflowService workflowService,
        MainViewModel mainViewModel,
        IDialogService dialogService)
    {
        _workflowService = workflowService;
        _mainViewModel = mainViewModel;
        _dialogService = dialogService;

        // Don't subscribe to WorkflowCompleted - navigation is handled by WorkflowNavigationBar
        _workflowService.WorkflowCancelled += OnWorkflowCancelled;

        RefreshProgress();
    }

    public void RefreshProgress()
    {
        // Try to restore workflow if not active
        if (!_workflowService.HasActiveWorkflow)
        {
            _workflowService.RestoreWorkflow();
        }

        Progress = _workflowService.CurrentProgress;
        HasActiveWorkflow = _workflowService.HasActiveWorkflow;

        if (Progress != null)
        {
            WorkflowName = Progress.Definition.Name;
            WorkflowDescription = Progress.Definition.Description;
            ProgressPercent = Progress.ProgressPercent;
            
            var currentIdx = Progress.CompletedSteps + Progress.SkippedSteps + 1;
            var stepLabel = L("Workflow.Steps");
            ProgressText = $"{Math.Min(currentIdx, Progress.TotalSteps)}/{Progress.TotalSteps} {stepLabel}";
            CurrentStep = Progress.CurrentStep;

            // Calculate estimated time remaining
            var remainingSteps = Progress.TotalSteps - Progress.CompletedSteps - Progress.SkippedSteps;
            var avgTimePerStep = Progress.TotalSteps > 0
                ? Progress.Definition.EstimatedDuration.TotalMinutes / Progress.TotalSteps
                : 0;
            var remainingMinutes = (int)(remainingSteps * avgTimePerStep);
            var minLabel = L("Report.Minutes");
            EstimatedTimeRemaining = remainingMinutes > 0 ? $"~{remainingMinutes} {minLabel}" : L("Workflow.AlmostDone");

            // Build step display items
            Steps.Clear();
            foreach (var step in Progress.Definition.Steps)
            {
                var result = Progress.Results.FirstOrDefault(r => r.TestId == step.TestId);
                var status = result?.Status ?? WorkflowStepStatus.Pending;
                var isCurrent = Progress.CurrentStep?.TestId == step.TestId;

                Steps.Add(new WorkflowStepDisplayItem
                {
                    Order = step.Order,
                    TestId = step.TestId,
                    TestName = step.TestName,
                    Description = step.Description,
                    Status = status,
                    IsCurrent = isCurrent,
                    StatusIcon = GetStatusIcon(status, isCurrent),
                    StatusColor = GetStatusColor(status, isCurrent),
                    StatusText = GetStatusText(status),
                    Details = result?.Details ?? ""
                });
            }
        }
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
        if (CurrentStep != null)
        {
            _mainViewModel.NavigateToCommand.Execute(CurrentStep.NavigationTarget);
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
            _workflowService.SkipCurrentTest();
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

    private void OnWorkflowCancelled(object? sender, EventArgs e)
    {
        if (_disposed) return;

        void Apply()
        {
            if (_disposed) return;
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
    public string StatusIcon { get; set; } = "";
    public string StatusColor { get; set; } = "";
    public string StatusText { get; set; } = "";
    public string Details { get; set; } = "";

    public override string ToString() =>
        string.IsNullOrWhiteSpace(StatusText) ? $"{Order}. {TestName}" : $"{Order}. {TestName} ({StatusText})";
}
