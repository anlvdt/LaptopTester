using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Views;
using Serilog;
using System.Collections.ObjectModel;

namespace LaptopTesterPro.UI.ViewModels;

public partial class WorkflowSelectionViewModel : ObservableObject, IDisposable
{
    private readonly IWorkflowService _workflowService;
    private readonly ILocalizationService _localization;
    private readonly MainViewModel _mainViewModel;
    private bool _disposed;

    [ObservableProperty]
    private ObservableCollection<WorkflowDefinition> _workflows = new();

    [ObservableProperty]
    private bool _hasActiveWorkflow;

    [ObservableProperty]
    private WorkflowProgress? _activeProgress;

    // Localized labels
    [ObservableProperty] private string _title = "";
    [ObservableProperty] private string _subtitle = "";
    [ObservableProperty] private string _activeBanner = "";
    [ObservableProperty] private string _continueBtn = "";
    [ObservableProperty] private string _cancelBtn = "";
    [ObservableProperty] private string _startBtn = "";

    // Buy Used Laptop
    [ObservableProperty] private string _buyUsedTitle = "";
    [ObservableProperty] private string _buyUsedDesc = "";
    [ObservableProperty] private string _buyUsedTime = "";
    [ObservableProperty] private string _buyUsedTests = "";
    [ObservableProperty] private string _buyUsedFlow = "";

    // Periodic Check
    [ObservableProperty] private string _periodicTitle = "";
    [ObservableProperty] private string _periodicDesc = "";
    [ObservableProperty] private string _periodicTime = "";
    [ObservableProperty] private string _periodicTests = "";
    [ObservableProperty] private string _periodicFlow = "";

    // Full Test
    [ObservableProperty] private string _fullTitle = "";
    [ObservableProperty] private string _fullDesc = "";
    [ObservableProperty] private string _fullTime = "";
    [ObservableProperty] private string _fullTests = "";
    [ObservableProperty] private string _fullFlow = "";

    // Shop Checkout (v3.6)
    [ObservableProperty] private string _shopCheckoutTitle = "";
    [ObservableProperty] private string _shopCheckoutDesc = "";
    [ObservableProperty] private string _shopCheckoutTime = "";
    [ObservableProperty] private string _shopCheckoutTests = "";
    [ObservableProperty] private string _shopCheckoutFlow = "";

    public WorkflowSelectionViewModel(IWorkflowService workflowService, ILocalizationService localization,
        MainViewModel mainViewModel)
    {
        _workflowService = workflowService;
        _localization = localization;
        _mainViewModel = mainViewModel;

        try
        {
            _localization.LanguageChanged += OnLanguageChanged;
            _workflowService.WorkflowCancelled += OnWorkflowEnded;
            _workflowService.WorkflowCompleted += OnWorkflowCompleted;

            LoadWorkflows();
            CheckActiveWorkflow();
            UpdateLabels();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[WorkflowSelection] Constructor failed");
        }
    }

    private void OnLanguageChanged()
    {
        if (_disposed) return;
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher != null &&
            !dispatcher.HasShutdownStarted &&
            !dispatcher.HasShutdownFinished &&
            !dispatcher.CheckAccess())
            dispatcher.BeginInvoke(() => { if (!_disposed) UpdateLabels(); });
        else if (dispatcher == null || dispatcher.CheckAccess())
            UpdateLabels();
    }

    private void OnWorkflowEnded(object? sender, EventArgs e)
    {
        if (_disposed) return;
        void Clear()
        {
            if (_disposed) return;
            HasActiveWorkflow = false;
            ActiveProgress = null;
        }
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher != null &&
            !dispatcher.HasShutdownStarted &&
            !dispatcher.HasShutdownFinished &&
            !dispatcher.CheckAccess())
            dispatcher.BeginInvoke(Clear);
        else if (dispatcher == null || dispatcher.CheckAccess())
            Clear();
    }

    private void OnWorkflowCompleted(object? sender, WorkflowCompletedEventArgs e)
    {
        OnWorkflowEnded(sender, e);
    }

    private void UpdateLabels()
    {
        Title = _localization.Get("workflow.title");
        Subtitle = _localization.Get("workflow.subtitle");
        ActiveBanner = _localization.Get("workflow.activeBanner");
        ContinueBtn = _localization.Get("workflow.continue");
        CancelBtn = _localization.Get("workflow.cancel");
        StartBtn = _localization.Get("workflow.start");

        // Buy Used Laptop
        BuyUsedTitle = _localization.Get("workflow.buyUsedTitle");
        BuyUsedDesc = _localization.Get("workflow.buyUsedDescFull");
        BuyUsedTime = _localization.Get("workflow.buyUsedTime");
        BuyUsedTests = _localization.Get("workflow.buyUsedTests");
        BuyUsedFlow = _localization.Get("workflow.buyUsedFlow");

        // Periodic Check
        PeriodicTitle = _localization.Get("workflow.periodicTitle");
        PeriodicDesc = _localization.Get("workflow.periodicDescFull");
        PeriodicTime = _localization.Get("workflow.periodicTime");
        PeriodicTests = _localization.Get("workflow.periodicTests");
        PeriodicFlow = _localization.Get("workflow.periodicFlow");

        // Full Test
        FullTitle = _localization.Get("workflow.fullTitle");
        FullDesc = _localization.Get("workflow.fullDescFull");
        FullTime = _localization.Get("workflow.fullTime");
        FullTests = _localization.Get("workflow.fullTests");
        FullFlow = _localization.Get("workflow.fullFlow");

        // Shop Checkout
        ShopCheckoutTitle = _localization.Get("workflow.shopCheckoutTitle");
        ShopCheckoutDesc = _localization.Get("workflow.shopCheckoutDesc");
        ShopCheckoutTime = _localization.Get("workflow.shopCheckoutTime");
        ShopCheckoutTests = _localization.Get("workflow.shopCheckoutTests");
        ShopCheckoutFlow = _localization.Get("workflow.shopCheckoutFlow");
    }

    private void LoadWorkflows()
    {
        Workflows.Clear();
        foreach (var workflow in _workflowService.GetAllWorkflows())
        {
            Workflows.Add(workflow);
        }
    }

    private void CheckActiveWorkflow()
    {
        if (_workflowService.RestoreWorkflow())
        {
            HasActiveWorkflow = _workflowService.HasActiveWorkflow;
            ActiveProgress = _workflowService.CurrentProgress;
        }
    }

    [RelayCommand]
    private Task StartWorkflowAsync(WorkflowType type)
    {
        var progress = _workflowService.StartWorkflow(type);
        HasActiveWorkflow = true;
        ActiveProgress = progress;

        // Navigate to ActiveWorkflow view
        _mainViewModel.NavigateToCommand.Execute("ActiveWorkflow");
        return Task.CompletedTask;
    }

    [RelayCommand]
    private void ContinueWorkflow()
    {
        // Navigate to ActiveWorkflow view
        _mainViewModel.NavigateToCommand.Execute("ActiveWorkflow");
    }

    /// <summary>Open Shop Checkout wizard (not premium-gated — Free can run suite).</summary>
    [RelayCommand]
    private void StartShopCheckout()
    {
        _mainViewModel.NavigateToCommand.Execute("ShopCheckout");
    }

    [RelayCommand]
    private void CancelWorkflow()
    {
        _workflowService.CancelWorkflow();
        HasActiveWorkflow = false;
        ActiveProgress = null;
    }

    public string GetWorkflowIcon(WorkflowType type)
    {
        return type switch
        {
            WorkflowType.UsedLaptopBuying => "\uE7BF",    // Shopping cart
            WorkflowType.PeriodicMaintenance => "\uE90F", // Wrench
            WorkflowType.FullTest => "\uE73E",            // Checkmark
            _ => "\uE9D5"
        };
    }

    public string GetEstimatedTime(TimeSpan duration)
    {
        return string.Format(_localization.Get("workflow.estimatedMin"), (int)duration.TotalMinutes);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _localization.LanguageChanged -= OnLanguageChanged;
        _workflowService.WorkflowCancelled -= OnWorkflowEnded;
        _workflowService.WorkflowCompleted -= OnWorkflowCompleted;
        GC.SuppressFinalize(this);
    }
}
