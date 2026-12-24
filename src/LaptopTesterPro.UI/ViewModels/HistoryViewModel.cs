using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Services;
using Microsoft.Win32;
using System.Collections.ObjectModel;
using System.Windows;

namespace LaptopTesterPro.UI.ViewModels;

public partial class HistoryViewModel : ObservableObject, IDisposable
{
    private readonly ITestHistoryService _historyService;
    private readonly ILocalizationService? _localization;
    private readonly IReportService? _reportService;
    private readonly ISettingsService? _settingsService;

    private string L(string key) => _localization?.Get(key) ?? key;

    private List<TestSession> _allSessions = new();

    [ObservableProperty]
    private ObservableCollection<TestSession> _sessions = new();

    [ObservableProperty]
    private TestSession? _selectedSession;

    [ObservableProperty]
    private bool _hasHistory;

    public bool CanCompareLatest => _allSessions.Count >= 2;

    /// <summary>True when history exists but current filters match nothing.</summary>
    [ObservableProperty]
    private bool _hasNoFilteredResults;

    [ObservableProperty]
    private bool _isCompareMode;

    /// <summary>Empty-state CTA: jump to unified Guided Check wizard.</summary>
    [RelayCommand]
    private void StartGuidedCheck()
    {
        var mainWindow = Application.Current is { Dispatcher: var d } app && d.CheckAccess()
            ? app.MainWindow
            : null;
        if (mainWindow?.DataContext is MainViewModel mainVm)
            mainVm.NavigateToCommand.Execute(NavigationPages.GuidedCheck);
    }

    /// <summary>Empty-state CTA: jump to Shop Checkout wizard (UX-03).</summary>
    [RelayCommand]
    private void StartShopCheckout()
    {
        var mainWindow = Application.Current is { Dispatcher: var d } app && d.CheckAccess()
            ? app.MainWindow
            : null;
        if (mainWindow?.DataContext is MainViewModel mainVm)
            mainVm.NavigateToCommand.Execute("ShopCheckout");
    }

    /// <summary>Empty-state secondary CTA: Quick Test (UX-03).</summary>
    [RelayCommand]
    private void StartQuickTest()
    {
        var mainWindow = Application.Current is { Dispatcher: var d } app && d.CheckAccess()
            ? app.MainWindow
            : null;
        if (mainWindow?.DataContext is MainViewModel mainVm)
            mainVm.NavigateToCommand.Execute("QuickTest");
    }

    [ObservableProperty]
    private ObservableCollection<TestSession> _selectedForCompare = new();

    // === Search, Filter, Sort properties ===
    
    [ObservableProperty]
    private string _searchText = "";

    [ObservableProperty]
    private string _filterStatus = "All";

    [ObservableProperty]
    private DateTime? _filterDateFrom;

    [ObservableProperty]
    private DateTime? _filterDateTo;

    [ObservableProperty]
    private string _activeQuickFilter = "";

    [ObservableProperty]
    private string _currentSort = "DateDesc";

    [ObservableProperty]
    private ObservableCollection<string> _activeFilters = new();

    public HistoryViewModel(
        ITestHistoryService historyService,
        ILocalizationService? localization = null,
        IReportService? reportService = null,
        ISettingsService? settingsService = null)
    {
        _historyService = historyService;
        _localization = localization;
        _reportService = reportService;
        _settingsService = settingsService;
        _historyService.HistoryChanged += OnHistoryChanged;
        // Filter chips are built with localized labels; rebuild them on language change (P2-04).
        _texts = new LocalizedTextTracker(localization, afterRelocalize: ApplyFilters);
        LoadHistory();
    }

    private readonly LocalizedTextTracker _texts;

    private void OnHistoryChanged(object? sender, EventArgs e)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher != null &&
            !dispatcher.HasShutdownStarted &&
            !dispatcher.HasShutdownFinished &&
            !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(LoadHistory);
        }
        else
        {
            LoadHistory();
        }
    }

    private void LoadHistory()
    {
        _allSessions = _historyService.GetAllSessions();
        if (SelectedSession != null && _allSessions.All(s => s.Id != SelectedSession.Id))
        {
            SelectedSession = null;
        }
        ApplyFilters();
    }

    private void ApplyFilters()
    {
        IEnumerable<TestSession> filtered = _allSessions;

        // Search by machine name
        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            var search = SearchText.Trim();
            filtered = filtered.Where(s =>
                s.MachineName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                s.MachineModel.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                s.WorkflowType.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        // Filter by status
        if (!string.IsNullOrEmpty(FilterStatus) && FilterStatus != "All")
        {
            filtered = FilterStatus switch
            {
                "Passed" => filtered.Where(s => s.FailedTests == 0 && s.WarningTests == 0 && s.PassedTests > 0),
                "Warning" => filtered.Where(s => s.WarningTests > 0),
                "Failed" => filtered.Where(s => s.FailedTests > 0),
                _ => filtered
            };
        }

        // Filter by date range
        if (FilterDateFrom.HasValue)
        {
            filtered = filtered.Where(s => s.Date.Date >= FilterDateFrom.Value.Date);
        }
        if (FilterDateTo.HasValue)
        {
            filtered = filtered.Where(s => s.Date.Date <= FilterDateTo.Value.Date);
        }

        // Sort
        filtered = CurrentSort switch
        {
            "DateAsc" => filtered.OrderBy(s => s.Date),
            "StatusDesc" => filtered.OrderByDescending(s => s.FailedTests).ThenByDescending(s => s.WarningTests).ThenByDescending(s => s.Date),
            "MachineName" => filtered.OrderBy(s => s.MachineName).ThenByDescending(s => s.Date),
            _ => filtered.OrderByDescending(s => s.Date) // DateDesc (default)
        };

        Sessions.Clear();
        foreach (var session in filtered)
        {
            Sessions.Add(session);
        }
        HasHistory = _allSessions.Count > 0;
        HasNoFilteredResults = HasHistory && Sessions.Count == 0;
        OnPropertyChanged(nameof(CanCompareLatest));

        // Update active filter tags
        UpdateActiveFilterTags();
    }

    private void UpdateActiveFilterTags()
    {
        ActiveFilters.Clear();

        if (!string.IsNullOrWhiteSpace(SearchText))
            ActiveFilters.Add($"{L("History.SearchLabel")}: \"{SearchText}\"");

        if (!string.IsNullOrEmpty(FilterStatus) && FilterStatus != "All")
            ActiveFilters.Add($"{L("History.StatusLabel")}: {FilterStatus}");

        if (FilterDateFrom.HasValue)
            ActiveFilters.Add($"{L("History.DateFrom")}: {FilterDateFrom.Value:dd/MM/yyyy}");

        if (FilterDateTo.HasValue)
            ActiveFilters.Add($"{L("History.DateToLabel")}: {FilterDateTo.Value:dd/MM/yyyy}");

        if (!string.IsNullOrEmpty(ActiveQuickFilter))
            ActiveFilters.Add(ActiveQuickFilter);
    }

    // === Property change handlers ===
    
    partial void OnSearchTextChanged(string value) => ApplyFilters();
    partial void OnFilterStatusChanged(string value) => ApplyFilters();
    partial void OnFilterDateFromChanged(DateTime? value) => ApplyFilters();
    partial void OnFilterDateToChanged(DateTime? value) => ApplyFilters();
    partial void OnCurrentSortChanged(string value) => ApplyFilters();

    // === Commands ===

    [RelayCommand]
    private void Refresh()
    {
        // Don't call _allSessions.Clear() — it shares reference with service cache
        // and would destroy all history data
        LoadHistory();
    }

    private static void RunDialog(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null || dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished)
            return;

        if (dispatcher.CheckAccess()) action();
        else dispatcher.Invoke(action);
    }

    private static Window? GetLoadedOwner()
    {
        var mainWindow = Application.Current is { Dispatcher: var d } app && d.CheckAccess()
            ? app.MainWindow
            : null;
        return mainWindow is { IsLoaded: true } ? mainWindow : null;
    }

    [RelayCommand]
    private void ClearAllHistory()
    {
        if (_allSessions.Count == 0) return;

        bool? result = false;
        RunDialog(() =>
        {
            result = Views.InfoDialog.ShowDialog(
                L("dialog.clearHistoryTitle"),
                L("dialog.clearHistoryConfirm"),
                MessageBoxImage.Warning,
                GetLoadedOwner(),
                MessageBoxButton.YesNo);
        });

        if (result == true)
        {
            _historyService.ClearAllSessions();
            _allSessions = new List<TestSession>();
            Sessions.Clear();
            SelectedForCompare.Clear();
            SelectedSession = null;
            HasHistory = false;
            HasNoFilteredResults = false;
            OnPropertyChanged(nameof(CanCompareLatest));
        }
    }

    [RelayCommand]
    private void QuickFilter(string? period)
    {
        if (string.IsNullOrEmpty(period)) return;

        // Toggle off if same filter clicked again
        if (ActiveQuickFilter == period)
        {
            ActiveQuickFilter = "";
            FilterDateFrom = null;
            FilterDateTo = null;
            return;
        }

        ActiveQuickFilter = period;
        var now = DateTime.Now;
        FilterDateTo = now;

        FilterDateFrom = period switch
        {
            "Today" => now.Date,
            "Week" => now.Date.AddDays(-(int)now.DayOfWeek),
            "Month" => new DateTime(now.Year, now.Month, 1),
            _ => null
        };
    }

    [RelayCommand]
    private void ClearFilters()
    {
        SearchText = "";
        FilterStatus = "All";
        FilterDateFrom = null;
        FilterDateTo = null;
        ActiveQuickFilter = "";
        CurrentSort = "DateDesc";
    }

    [RelayCommand]
    private void RemoveFilter(string? filterTag)
    {
        if (string.IsNullOrEmpty(filterTag)) return;

        if (filterTag.StartsWith(L("History.SearchLabel")))
            SearchText = "";
        else if (filterTag.StartsWith(L("History.StatusLabel")))
            FilterStatus = "All";
        else if (filterTag.StartsWith(L("History.DateFrom")))
            FilterDateFrom = null;
        else if (filterTag.StartsWith(L("History.DateToLabel")))
            FilterDateTo = null;
        else
        {
            // Quick filter tag
            ActiveQuickFilter = "";
            FilterDateFrom = null;
            FilterDateTo = null;
        }
    }

    [RelayCommand]
    private void ViewDetails(TestSession? session)
    {
        if (session == null) return;
        SelectedSession = session;
    }

    [RelayCommand]
    private void DeleteSession(TestSession? session)
    {
        if (session == null) return;

        bool? result = false;
        RunDialog(() =>
        {
            result = Views.InfoDialog.ShowDialog(
                L("history.confirmDeleteTitle"),
                string.Format(L("history.confirmDelete"), session.Date.ToString("dd/MM/yyyy HH:mm")),
                MessageBoxImage.Warning,
                GetLoadedOwner(),
                MessageBoxButton.YesNo);
        });

        if (result == true)
        {
            _historyService.DeleteSession(session.Id);
            _allSessions.Remove(session);
            Sessions.Remove(session);
            SelectedForCompare.Remove(session);
            if (SelectedSession?.Id == session.Id)
            {
                SelectedSession = null;
            }
            HasHistory = _allSessions.Count > 0;
            HasNoFilteredResults = HasHistory && Sessions.Count == 0;
            OnPropertyChanged(nameof(CanCompareLatest));
        }
    }

    [RelayCommand]
    private void ToggleCompareMode()
    {
        IsCompareMode = !IsCompareMode;
        if (!IsCompareMode)
        {
            SelectedForCompare.Clear();
        }
    }

    [RelayCommand]
    private void ToggleSelectForCompare(TestSession? session)
    {
        if (session == null) return;

        if (SelectedForCompare.Contains(session))
        {
            SelectedForCompare.Remove(session);
        }
        else if (SelectedForCompare.Count < 3) // Max 3 sessions to compare
        {
            SelectedForCompare.Add(session);
        }
        else
        {
            RunDialog(() =>
            {
                Views.InfoDialog.ShowDialog(L("history.maxCompareTitle"), L("history.maxCompare"), MessageBoxImage.Information, GetLoadedOwner());
            });
        }
    }

    [RelayCommand]
    private void CompareSelected()
    {
        if (SelectedForCompare.Count < 2)
        {
            RunDialog(() =>
            {
                Views.InfoDialog.ShowDialog(L("history.notice"), L("history.selectAtLeast2"), MessageBoxImage.Information, GetLoadedOwner());
            });
            return;
        }

        // Navigate to compare view with selected sessions
        var mainWindow = Application.Current is { Dispatcher: var d } app && d.CheckAccess()
            ? app.MainWindow
            : null;
        if (mainWindow?.DataContext is MainViewModel mainVm)
        {
            CompareData.Sessions = SelectedForCompare.ToList();
            mainVm.NavigateToCommand.Execute("Compare");
        }
    }

    [RelayCommand]
    private void CompareLatest()
    {
        var latest = (_historyService.GetSessionsForComparison(2) ?? new List<TestSession>())
            .Where(s => s != null)
            .OrderByDescending(s => s.Date)
            .Take(2)
            .ToList();

        if (latest.Count < 2)
        {
            latest = _allSessions
                .OrderByDescending(s => s.Date)
                .Take(2)
                .ToList();
        }

        if (latest.Count < 2)
        {
            RunDialog(() =>
            {
                Views.InfoDialog.ShowDialog(L("history.notice"), L("history.selectAtLeast2"), MessageBoxImage.Information, GetLoadedOwner());
            });
            return;
        }

        var orderedForCompare = latest.OrderBy(s => s.Date).ToList();
        SelectedForCompare.Clear();
        foreach (var session in orderedForCompare)
        {
            SelectedForCompare.Add(session);
        }

        CompareData.Sessions = orderedForCompare;

        var mainWindow = Application.Current is { Dispatcher: var d } app && d.CheckAccess()
            ? app.MainWindow
            : null;
        if (mainWindow?.DataContext is MainViewModel mainVm)
        {
            mainVm.NavigateToCommand.Execute("Compare");
        }
    }

    [RelayCommand]
    private void CloseDetails()
    {
        SelectedSession = null;
    }

    [RelayCommand]
    private async Task ExportSession(TestSession? session)
    {
        if (session == null || _reportService == null) return;

        var maskSensitive = _settingsService?.Settings.MaskSensitiveData ?? false;

        var resolver = AppDataPathResolver.Current;
        var winPe = WinPeEnvironment.Current;
        var initialDir = winPe.IsWinPe
            ? resolver.GetReportsDirectory()
            : Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        if (string.IsNullOrWhiteSpace(initialDir) || !System.IO.Directory.Exists(initialDir))
            initialDir = resolver.GetReportsDirectory();

        var dialog = new SaveFileDialog
        {
            Filter = "PDF Files (*.pdf)|*.pdf|HTML Files (*.html)|*.html",
            DefaultExt = ".pdf",
            FileName = $"Session_{session.Date:yyyyMMdd_HHmmss}",
            InitialDirectory = string.IsNullOrWhiteSpace(initialDir) ? string.Empty : initialDir
        };

        if (dialog.ShowDialog() != true) return;

        string path;
        try
        {
            var quickSession = TestSessionReportMapper.ToQuickTestSession(session);
            var isHtml = dialog.FileName.EndsWith(".html", StringComparison.OrdinalIgnoreCase);
            path = isHtml
                ? await _reportService.GenerateQuickReportHtmlAsync(quickSession, dialog.FileName, false, maskSensitive)
                : await _reportService.GenerateQuickReportPdfAsync(quickSession, dialog.FileName, false, maskSensitive);
        }
        catch (Exception ex)
        {
            RunDialog(() =>
            {
                Views.InfoDialog.ShowDialog(L("history.notice"), ex.Message, MessageBoxImage.Error, GetLoadedOwner());
            });
            return;
        }

        if (winPe.IsWinPe || !winPe.Capabilities.HasShell)
        {
            var savedFmt = L("Report.SavedWinPeNoPreview");
            var msg = !string.IsNullOrEmpty(savedFmt) && savedFmt != "Report.SavedWinPeNoPreview"
                ? string.Format(savedFmt, path)
                : path;
            RunDialog(() =>
            {
                Views.InfoDialog.ShowDialog(L("history.notice"), msg, MessageBoxImage.Information, GetLoadedOwner());
            });
            return;
        }

        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = path,
                UseShellExecute = true
            });
        }
        catch
        {
            // Report file was saved cleanly; fail soft if no PDF/HTML shell association exists
            RunDialog(() =>
            {
                Views.InfoDialog.ShowDialog(L("history.notice"), path, MessageBoxImage.Information, GetLoadedOwner());
            });
        }
    }

    public void Dispose()
    {
        _historyService.HistoryChanged -= OnHistoryChanged;
        _texts.Dispose();
        GC.SuppressFinalize(this);
    }
}

// Static class to pass data between views
public static class CompareData
{
    public static List<TestSession> Sessions { get; set; } = new();
}
