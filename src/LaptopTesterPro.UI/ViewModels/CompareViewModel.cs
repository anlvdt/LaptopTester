using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Services;
using System.Collections.ObjectModel;
using System.Windows;

namespace LaptopTesterPro.UI.ViewModels;

public partial class CompareViewModel : ObservableObject
{
    [ObservableProperty]
    private ObservableCollection<TestSession> _sessions = new();

    [ObservableProperty]
    private ObservableCollection<CompareRow> _compareRows = new();

    [ObservableProperty]
    private bool _hasSessions;

    public CompareViewModel()
    {
        LoadCompareData();
    }

    [RelayCommand]
    public void Refresh() => LoadCompareData();

    private void LoadCompareData()
    {
        Sessions.Clear();
        CompareRows.Clear();

        foreach (var session in CompareData.Sessions)
        {
            Sessions.Add(session);
        }

        HasSessions = Sessions.Count >= 2;

        if (!HasSessions) return;

        // Build comparison rows
        var allTestNames = Sessions
            .SelectMany(s => s.Results.Select(r => r.TestName))
            .Distinct()
            .ToList();

        foreach (var testName in allTestNames)
        {
            var row = new CompareRow { TestName = testName };
            
            foreach (var session in Sessions)
            {
                var result = session.Results.FirstOrDefault(r => r.TestName == testName);
                row.Results.Add(new CompareResult
                {
                    SessionId = session.Id,
                    Status = result?.Status ?? "N/A",
                    Details = result?.Details ?? ""
                });
            }
            
            CompareRows.Add(row);
        }
    }

    [RelayCommand]
    private void GoBack()
    {
        var mainWindow = Application.Current?.MainWindow;
        if (mainWindow?.DataContext is MainViewModel mainVm)
        {
            mainVm.GoBackCommand.Execute(null);
        }
    }
}

public class CompareRow
{
    public string TestName { get; set; } = "";
    public ObservableCollection<CompareResult> Results { get; set; } = new();

    public override string ToString() => TestName;
}

public class CompareResult
{
    public string SessionId { get; set; } = "";
    public string Status { get; set; } = "";
    public string Details { get; set; } = "";

    public override string ToString() =>
        string.IsNullOrWhiteSpace(Details) ? Status : $"{Status}: {Details}";
}
