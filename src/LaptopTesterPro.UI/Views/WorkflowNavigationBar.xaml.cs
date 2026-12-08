using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace LaptopTesterPro.UI.Views;

public partial class WorkflowNavigationBar : UserControl
{
    public static readonly DependencyProperty TestIdProperty =
        DependencyProperty.Register(nameof(TestId), typeof(string), typeof(WorkflowNavigationBar),
            new PropertyMetadata(string.Empty, OnTestIdChanged));

    public string TestId
    {
        get => (string)GetValue(TestIdProperty);
        set => SetValue(TestIdProperty, value);
    }

    public static readonly DependencyProperty HasActiveWorkflowProperty =
        DependencyProperty.Register(nameof(HasActiveWorkflow), typeof(bool), typeof(WorkflowNavigationBar),
            new PropertyMetadata(false));

    public bool HasActiveWorkflow
    {
        get => (bool)GetValue(HasActiveWorkflowProperty);
        set => SetValue(HasActiveWorkflowProperty, value);
    }
    
    public static readonly DependencyProperty IsInQuickTestModeProperty =
        DependencyProperty.Register(nameof(IsInQuickTestMode), typeof(bool), typeof(WorkflowNavigationBar),
            new PropertyMetadata(false));

    public bool IsInQuickTestMode
    {
        get => (bool)GetValue(IsInQuickTestModeProperty);
        set => SetValue(IsInQuickTestModeProperty, value);
    }
    
    public static readonly DependencyProperty ShowWorkflowBarProperty =
        DependencyProperty.Register(nameof(ShowWorkflowBar), typeof(bool), typeof(WorkflowNavigationBar),
            new PropertyMetadata(false));

    public bool ShowWorkflowBar
    {
        get => (bool)GetValue(ShowWorkflowBarProperty);
        set => SetValue(ShowWorkflowBarProperty, value);
    }
    
    public static readonly DependencyProperty QuickTestStepNameProperty =
        DependencyProperty.Register(nameof(QuickTestStepName), typeof(string), typeof(WorkflowNavigationBar),
            new PropertyMetadata(string.Empty));

    public string QuickTestStepName
    {
        get => (string)GetValue(QuickTestStepNameProperty);
        set => SetValue(QuickTestStepNameProperty, value);
    }

    public static readonly DependencyProperty WorkflowNameProperty =
        DependencyProperty.Register(nameof(WorkflowName), typeof(string), typeof(WorkflowNavigationBar),
            new PropertyMetadata(string.Empty));

    public string WorkflowName
    {
        get => (string)GetValue(WorkflowNameProperty);
        set => SetValue(WorkflowNameProperty, value);
    }

    public static readonly DependencyProperty CurrentStepNumberProperty =
        DependencyProperty.Register(nameof(CurrentStepNumber), typeof(int), typeof(WorkflowNavigationBar),
            new PropertyMetadata(0));

    public int CurrentStepNumber
    {
        get => (int)GetValue(CurrentStepNumberProperty);
        set => SetValue(CurrentStepNumberProperty, value);
    }

    public static readonly DependencyProperty TotalStepsProperty =
        DependencyProperty.Register(nameof(TotalSteps), typeof(int), typeof(WorkflowNavigationBar),
            new PropertyMetadata(0));

    public int TotalSteps
    {
        get => (int)GetValue(TotalStepsProperty);
        set => SetValue(TotalStepsProperty, value);
    }

    public static readonly DependencyProperty CurrentTestNameProperty =
        DependencyProperty.Register(nameof(CurrentTestName), typeof(string), typeof(WorkflowNavigationBar),
            new PropertyMetadata(string.Empty));

    public string CurrentTestName
    {
        get => (string)GetValue(CurrentTestNameProperty);
        set => SetValue(CurrentTestNameProperty, value);
    }

    public static readonly DependencyProperty CanGoPreviousProperty =
        DependencyProperty.Register(nameof(CanGoPrevious), typeof(bool), typeof(WorkflowNavigationBar),
            new PropertyMetadata(false));

    public bool CanGoPrevious
    {
        get => (bool)GetValue(CanGoPreviousProperty);
        set => SetValue(CanGoPreviousProperty, value);
    }

    public static readonly DependencyProperty CanGoNextProperty =
        DependencyProperty.Register(nameof(CanGoNext), typeof(bool), typeof(WorkflowNavigationBar),
            new PropertyMetadata(false));

    public bool CanGoNext
    {
        get => (bool)GetValue(CanGoNextProperty);
        set => SetValue(CanGoNextProperty, value);
    }

    private IWorkflowService? _workflowService;
    private IQuickTestNavigationService? _quickTestNav;
    private ILocalizationService? _localization;
    private MainViewModel? _mainViewModel;
    private int _currentStepIndex;
    private bool _isProcessing;

    public WorkflowNavigationBar()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _workflowService = App.Services.GetService<IWorkflowService>();
        _quickTestNav = App.Services.GetService<IQuickTestNavigationService>();
        _localization = App.Services.GetService<ILocalizationService>();
        _mainViewModel = App.Services.GetService<MainViewModel>();
        RefreshWorkflowState();
    }

    private static void OnTestIdChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is WorkflowNavigationBar bar)
        {
            bar.RefreshWorkflowState();
        }
    }

    public void RefreshWorkflowState()
    {
        // Check Quick Test mode first
        if (_quickTestNav?.IsInQuickTestMode == true && _quickTestNav.CurrentTestType != null)
        {
            var testType = _quickTestNav.CurrentTestType.Value;
            var testIdMatch = testType switch
            {
                QuickTestType.Keyboard => "keyboard",
                QuickTestType.Touchpad => "touchpad",
                QuickTestType.Speaker => "speaker",
                QuickTestType.Camera => "camera",
                _ => ""
            };
            
            if (TestId.Equals(testIdMatch, StringComparison.OrdinalIgnoreCase))
            {
                IsInQuickTestMode = true;
                ShowWorkflowBar = false;
                QuickTestStepName = testType switch
                {
                    QuickTestType.Keyboard => _localization?.Get("quicktest.keyboardStep") ?? "Keyboard Test",
                    QuickTestType.Touchpad => _localization?.Get("quicktest.touchpadStep") ?? "Touchpad Test",
                    QuickTestType.Speaker => _localization?.Get("quicktest.speakerStep") ?? "Speaker Test",
                    QuickTestType.Camera => _localization?.Get("quicktest.cameraStep") ?? "Camera Test",
                    _ => ""
                };
                return;
            }
        }
        
        IsInQuickTestMode = false;
        
        // Check normal workflow
        if (_workflowService == null)
        {
            ShowWorkflowBar = false;
            return;
        }

        var progress = _workflowService.CurrentProgress;
        
        if (progress != null && _workflowService.HasActiveWorkflow)
        {
            var stepIndex = progress.Definition.Steps.FindIndex(s => s.TestId == TestId);
            if (stepIndex >= 0)
            {
                HasActiveWorkflow = true;
                ShowWorkflowBar = true;
                _currentStepIndex = stepIndex;
                WorkflowName = progress.Definition.Name;
                CurrentStepNumber = stepIndex + 1;
                TotalSteps = progress.TotalSteps;
                CurrentTestName = progress.Definition.Steps[stepIndex].TestName;
                
                CanGoPrevious = stepIndex > 0;
                CanGoNext = stepIndex < progress.TotalSteps - 1;
                return;
            }
        }
        
        HasActiveWorkflow = false;
        ShowWorkflowBar = false;
    }

    // Quick Test handlers
    private void OnQuickTestPassed(object sender, RoutedEventArgs e)
    {
        if (_quickTestNav == null || _quickTestNav.CurrentTestType == null) return;
        
        _quickTestNav.ReportTestResult(new QuickTestResult
        {
            TestType = _quickTestNav.CurrentTestType.Value,
            Passed = true,
            Skipped = false,
            Message = GetPassedMessage(_quickTestNav.CurrentTestType.Value)
        });
    }

    private void OnQuickTestFailed(object sender, RoutedEventArgs e)
    {
        if (_quickTestNav == null || _quickTestNav.CurrentTestType == null) return;
        
        _quickTestNav.ReportTestResult(new QuickTestResult
        {
            TestType = _quickTestNav.CurrentTestType.Value,
            Passed = false,
            Skipped = false,
            Message = GetFailedMessage(_quickTestNav.CurrentTestType.Value)
        });
    }

    private void OnQuickTestSkipped(object sender, RoutedEventArgs e)
    {
        if (_quickTestNav == null || _quickTestNav.CurrentTestType == null) return;
        
        _quickTestNav.ReportTestResult(new QuickTestResult
        {
            TestType = _quickTestNav.CurrentTestType.Value,
            Passed = false,
            Skipped = true,
            Message = _localization?.Get("quicktest.skipped") ?? "Skipped"
        });
    }

    private string GetPassedMessage(QuickTestType type) => type switch
    {
        QuickTestType.Keyboard => _localization?.Get("quicktest.keyboardPassed") ?? "Keyboard works well",
        QuickTestType.Touchpad => _localization?.Get("quicktest.touchpadPassed") ?? "Touchpad works well",
        QuickTestType.Speaker => _localization?.Get("quicktest.speakerPassed") ?? "Speaker works well, clear sound",
        QuickTestType.Camera => _localization?.Get("quicktest.cameraPassed") ?? "Camera works well, clear image",
        _ => _localization?.Get("quicktest.passed") ?? "Passed"
    };

    private string GetFailedMessage(QuickTestType type) => type switch
    {
        QuickTestType.Keyboard => _localization?.Get("quicktest.keyboardFailed") ?? "Keyboard has non-working keys",
        QuickTestType.Touchpad => _localization?.Get("quicktest.touchpadFailed") ?? "Touchpad has issues",
        QuickTestType.Speaker => _localization?.Get("quicktest.speakerFailed") ?? "Speaker has issues",
        QuickTestType.Camera => _localization?.Get("quicktest.cameraFailed") ?? "Camera has issues",
        _ => _localization?.Get("quicktest.failed") ?? "Failed"
    };

    // Normal workflow handlers
    private void OnPreviousTest(object sender, RoutedEventArgs e)
    {
        if (_workflowService == null || _mainViewModel == null) return;
        
        var progress = _workflowService.CurrentProgress;
        if (progress == null || _currentStepIndex <= 0) return;

        var prevStep = progress.Definition.Steps[_currentStepIndex - 1];
        _mainViewModel.NavigateToCommand.Execute(prevStep.NavigationTarget);
    }

    private void OnNextTest(object sender, RoutedEventArgs e)
    {
        if (_workflowService == null || _mainViewModel == null) return;
        
        var progress = _workflowService.CurrentProgress;
        if (progress == null || _currentStepIndex >= progress.TotalSteps - 1) return;

        var nextStep = progress.Definition.Steps[_currentStepIndex + 1];
        _mainViewModel.NavigateToCommand.Execute(nextStep.NavigationTarget);
    }

    private async void OnMarkPassed(object sender, RoutedEventArgs e)
    {
        if (_isProcessing || _workflowService == null || _mainViewModel == null) return;
        _isProcessing = true;
        var btn = sender as Button;

        try
        {
            if (btn != null) btn.IsEnabled = false;

            var testId = TestId;
            var passedText = _localization?.Get("Status.Passed") ?? "Passed";
            _workflowService.UpdateTestStatus(testId, WorkflowStepStatus.Passed, passedText);

            var progress = _workflowService.CurrentProgress;
            string target;
            if (progress?.IsComplete == true)
                target = "Report";
            else if (progress?.CurrentStep != null)
                target = progress.CurrentStep.NavigationTarget;
            else
                target = "ActiveWorkflow";

            await Task.Delay(50).ConfigureAwait(true);

            if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;
            var vm = _mainViewModel;
            _ = Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!Dispatcher.HasShutdownStarted && !Dispatcher.HasShutdownFinished)
                    vm.NavigateToCommand.Execute(target);
            }), System.Windows.Threading.DispatcherPriority.Background);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error in MarkPassed: {ex.Message}");
            ShowWorkflowError(ex);
        }
        finally
        {
            if (btn != null) btn.IsEnabled = true;
            _isProcessing = false;
        }
    }

    private async void OnMarkFailed(object sender, RoutedEventArgs e)
    {
        if (_isProcessing || _workflowService == null || _mainViewModel == null) return;
        if (!ConfirmDialog.ShowConfirm(
                _localization?.Get("workflow.confirmTitle") ?? "Confirm result",
                _localization?.Get("workflow.confirmFail") ?? "Mark this test as failed?",
                _localization?.Get("workflow.failed") ?? "Fail",
                _localization?.Get("dialog.no") ?? "No",
                Window.GetWindow(this)))
            return;
        _isProcessing = true;
        var btn = sender as Button;

        try
        {
            if (btn != null) btn.IsEnabled = false;

            var testId = TestId;
            var failedText = _localization?.Get("Status.Failed") ?? "Failed";
            _workflowService.UpdateTestStatus(testId, WorkflowStepStatus.Failed, failedText);

            var progress = _workflowService.CurrentProgress;
            string target;
            if (progress?.IsComplete == true)
                target = "Report";
            else if (progress?.CurrentStep != null)
                target = progress.CurrentStep.NavigationTarget;
            else
                target = "ActiveWorkflow";

            await Task.Delay(50).ConfigureAwait(true);

            if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;
            var vm = _mainViewModel;
            _ = Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!Dispatcher.HasShutdownStarted && !Dispatcher.HasShutdownFinished)
                    vm.NavigateToCommand.Execute(target);
            }), System.Windows.Threading.DispatcherPriority.Background);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error in MarkFailed: {ex.Message}");
            ShowWorkflowError(ex);
        }
        finally
        {
            if (btn != null) btn.IsEnabled = true;
            _isProcessing = false;
        }
    }

    private async void OnSkip(object sender, RoutedEventArgs e)
    {
        if (_isProcessing || _workflowService == null || _mainViewModel == null) return;
        if (!ConfirmDialog.ShowConfirm(
                _localization?.Get("workflow.confirmTitle") ?? "Confirm result",
                _localization?.Get("workflow.confirmSkip") ?? "Skip this test?",
                _localization?.Get("workflow.skip") ?? "Skip",
                _localization?.Get("dialog.no") ?? "No",
                Window.GetWindow(this)))
            return;
        _isProcessing = true;
        var btn = sender as Button;

        try
        {
            if (btn != null) btn.IsEnabled = false;

            var testId = TestId;
            var skippedText = _localization?.Get("quicktest.skipped") ?? "Skipped";
            _workflowService.UpdateTestStatus(testId, WorkflowStepStatus.Skipped, skippedText);

            var progress = _workflowService.CurrentProgress;
            string target;
            if (progress?.IsComplete == true)
                target = "Report";
            else if (progress?.CurrentStep != null)
                target = progress.CurrentStep.NavigationTarget;
            else
                target = "ActiveWorkflow";

            await Task.Delay(50).ConfigureAwait(true);

            if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;
            var vm = _mainViewModel;
            _ = Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!Dispatcher.HasShutdownStarted && !Dispatcher.HasShutdownFinished)
                    vm.NavigateToCommand.Execute(target);
            }), System.Windows.Threading.DispatcherPriority.Background);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error in Skip: {ex.Message}");
            ShowWorkflowError(ex);
        }
        finally
        {
            if (btn != null) btn.IsEnabled = true;
            _isProcessing = false;
        }
    }

    /// <summary>
    /// Surface workflow mark/skip failures to the user. MainViewModel has no
    /// StatusMessage property, so a MessageBox is the visible fallback.
    /// </summary>
    private void ShowWorkflowError(Exception ex)
    {
        try
        {
            var title = TryFindResource("Common.ErrorTitle") as string
                ?? _localization?.Get("Common.ErrorTitle");
            if (string.IsNullOrEmpty(title) || title == "Common.ErrorTitle") title = "Error";
            InfoDialog.ShowDialog(title, ex.Message, MessageBoxImage.Error, Window.GetWindow(this), MessageBoxButton.OK);
        }
        catch
        {
            // Never let error reporting crash the workflow bar
        }
    }

    private void OnBackToWorkflow(object sender, RoutedEventArgs e)
    {
        _mainViewModel?.NavigateToCommand.Execute("ActiveWorkflow");
    }
}
