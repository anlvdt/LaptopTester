using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.UI.Services;
using System.Collections.ObjectModel;
using LaptopTesterPro.UI;
using LaptopTesterPro.UI.Views;
using Serilog;

namespace LaptopTesterPro.UI.ViewModels;

public partial class BatteryTestViewModel : ObservableObject
{
    [RelayCommand]
    private async Task StartStressTestAsync()
    {
        if (_disposed || IsTesting || IsStressTesting || Interlocked.CompareExchange(ref _isStartingStress, 1, 0) != 0)
            return;

        _deactivated = false;

        try
        {
            // Reload battery info first to get current status
            await LoadBatteryInfoAsync();
            if (_disposed || _deactivated) return;

            // Check if on AC power — must unplug charger for stress test
            if (_batteryService != null && _batteryService.IsOnAcPower())
            {
                ShowInfoDialog(L("battery.unplugCharger"), "LaptopTester Pro", System.Windows.MessageBoxImage.Warning);
                StatusMessage = "[!] " + L("battery.unplugCharger");
                return;
            }

            if (_batteryService == null)
            {
                StatusMessage = L("error.batteryService");
                return;
            }

            // Validate at least one workload is selected
            if (!EnableCpuLoad && !EnableMemoryLoad && !EnableBrowserTest && !EnableOfficeTest && !EnableYouTubeTest)
            {
                ShowInfoDialog(L("battery.selectWorkload"), "LaptopTester Pro", System.Windows.MessageBoxImage.Warning);
                return;
            }

            bool confirmed;
            if (System.Windows.Application.Current == null && _dialogService != null)
            {
                confirmed = _dialogService.ShowConfirmDialog(
                    L("battery.stressConfirmTitle"),
                    L("battery.stressConfirmMessage"));
            }
            else
            {
                var mainWindow = System.Windows.Application.Current?.MainWindow;
                var owner = mainWindow is { IsLoaded: true } ? mainWindow : null;
                confirmed = ConfirmDialog.ShowConfirm(
                    L("battery.stressConfirmTitle"),
                    L("battery.stressConfirmMessage"),
                    L("battery.stressConfirmStart"),
                    L("dialog.no"),
                    owner);
            }
            if (!confirmed || _disposed || _deactivated) return;

            var cts = new CancellationTokenSource();
            var oldCts = Interlocked.Exchange(ref _cts, cts);
            CancelSafe(oldCts);
            IsStressTesting = true;

            // Set immediate rough estimate FIRST so UI shows something useful right away
            {
                double capWh = 50.0;
                if (DesignCapacity > 0) capWh = DesignCapacity;
                else if (CurrentCapacity > 0) capWh = CurrentCapacity;
                var estTotalHours = capWh / STRESS_TEST_TYPICAL_POWER_W; // #10: Use constant
                var estRemainingHours = estTotalHours * Math.Max(CurrentCharge, 1) / 100.0;
                StressTestEstimatedRuntime = $"~{estTotalHours:F1}h ({L("battery.preliminary")})";
                StressTestEstimatedRemaining = $"~{estRemainingHours:F1}h ({L("battery.preliminary")})";
                StressTestAvgWattage = Math.Round(capWh / estTotalHours, 1);
            }

            // Signal View to show floating widget (MVVM-compliant)
            IsStressWidgetVisible = true;

            StressTestLog.Clear();
            StressTestElapsed = "00:00:00";
            StressTestDrainedPercent = 0;
            StressTestCurrentTask = L("battery.starting");
            StatusMessage = "🔄 " + L("battery.stressTestRunning");

            var config = new BatteryStressTestConfig(
                EnableCpuLoad,
                EnableMemoryLoad,
                EnableBrowserTest,
                EnableOfficeTest,
                EnableYouTubeTest,
                CpuLoadPercent,
                5 // Log every 5 seconds
            );

            // Build workloads summary for floating widget
            var workloads = new List<string>();
            if (EnableCpuLoad) workloads.Add($"CPU {CpuLoadPercent}%");
            if (EnableMemoryLoad) workloads.Add("RAM");
            if (EnableBrowserTest) workloads.Add("Web");
            if (EnableOfficeTest) workloads.Add("Office");
            if (EnableYouTubeTest) workloads.Add("YouTube");
            StressTestWorkloads = string.Join(" · ", workloads);

            try
            {
                await _batteryService.StartStressTestAsync(config, progress =>
                {
                    RunOnUi(() =>
                    {
                        StressTestProgress = progress;
                        CurrentCharge = progress.CurrentChargePercent;
                        Wattage = progress.CurrentWattage;
                        StressTestElapsed = progress.ElapsedTime.ToString(@"hh\:mm\:ss");
                        StressTestDrainedPercent = progress.DrainedPercent;
                        StressTestCurrentTask = progress.CurrentTask;

                        // Show real avg wattage, or estimate from capacity/runtime if WMI returns 0
                        if (progress.AverageWattage > 0.1)
                        {
                            StressTestAvgWattage = progress.AverageWattage;
                        }
                        else if (progress.EstimatedTotalRuntime.TotalHours > 0 && DesignCapacity > 0)
                        {
                            // Reverse-calculate: W = Wh / h
                            StressTestAvgWattage = DesignCapacity / progress.EstimatedTotalRuntime.TotalHours;
                        }
                        else if (StressTestAvgWattage < 0.1)
                        {
                            // Fallback: typical laptop ~17.5W
                            StressTestAvgWattage = 17.5;
                        }

                        if (progress.EstimatedTotalRuntime.TotalMinutes > 0)
                        {
                            // Capacity had to be assumed (50Wh/17.5W) — label it so the
                            // number is never mistaken for a measurement.
                            var roughSuffix = progress.RuntimeIsRoughEstimate
                                ? $" ({L("battery.roughEstimate")})" : "";
                            StressTestEstimatedRuntime = FormatTimeSpan(progress.EstimatedTotalRuntime) + roughSuffix;
                            StressTestEstimatedRemaining = FormatTimeSpan(progress.EstimatedRemainingTime) + roughSuffix;
                        }
                        else
                        {
                            // Keep the rough estimate if we already have one, don't overwrite with warmingUp
                            if (!StressTestEstimatedRuntime.StartsWith("~"))
                            {
                                StressTestEstimatedRuntime = L("battery.warmingUp");
                                StressTestEstimatedRemaining = L("battery.warmingUp");
                            }
                        }

                        // Update log
                        foreach (var entry in progress.Log.TakeLast(20))
                        {
                            if (!StressTestLog.Any(e => e.Time == entry.Time))
                            {
                                StressTestLog.Add(entry);
                                if (StressTestLog.Count > 200) StressTestLog.RemoveAt(0);
                            }
                        }

                        StatusMessage = "🔋 " + string.Format(L("battery.stressTestStatus"), progress.DrainedPercent, StressTestEstimatedRemaining);
                    });
                }, cts.Token);
            }
            catch (OperationCanceledException)
            {
                StatusMessage = "⛔ " + L("battery.stressTestStopped");
            }
            catch (Exception ex)
            {
                ShowInfoDialog(string.Format(L("battery.testStartError"), ex.Message), "LaptopTester Pro", System.Windows.MessageBoxImage.Error);
                StatusMessage = $"❌ {L("common.error")}: {ex.Message}";
            }
            finally
            {
                var cleared = Interlocked.CompareExchange(ref _cts, null, cts) == cts;
                cts.Dispose();
                if (cleared)
                    IsStressTesting = false;

                // Signal View to hide floating widget
                IsStressWidgetVisible = false;
                if (StressTestDrainedPercent > 0)
                {
                    StatusMessage = "✅ " + string.Format(L("battery.stressTestComplete"), StressTestDrainedPercent, StressTestElapsed, StressTestEstimatedRuntime);

                    // Update Test Result box
                    HasTestResult = true;
                    TestResultTime = DateTime.Now.ToString("dd/MM/yyyy HH:mm");
                    TestResultRuntime = StressTestEstimatedRuntime;
                    TestResultAvgWattage = StressTestAvgWattage;
                    TestResultSummary = string.Format(L("battery.testResultSummary"),
                        StressTestDrainedPercent, StressTestElapsed, StressTestAvgWattage.ToString("F1"), StressTestEstimatedRuntime);

                    // Determine result quality for dynamic card styling
                    TestResultStatusKey = StressTestAvgWattage switch
                    {
                        > 30 => "Poor",    // High power draw = short battery life
                        > 20 => "Warning", // Moderate
                        _ => "Good"        // Efficient
                    };
                }
            }
        }
        finally
        {
            Interlocked.Exchange(ref _isStartingStress, 0);
        }
    }

    [RelayCommand]
    private void StopStressTest()
    {
        // Only confirm if test has been running for more than 5 minutes
        if (StressTestProgress?.ElapsedTime.TotalMinutes >= 5 && _dialogService != null)
        {
            var confirmed = _dialogService.ShowConfirmDialog("LaptopTester Pro", L("battery.confirmStop"));
            if (!confirmed) return;
        }
        CancelSafe(Volatile.Read(ref _cts));
    }


    [RelayCommand]
    private async Task ExportStressTestReportAsync()
    {
        try
        {
            var saved = BatteryTestService.LoadLastStressTestResult();
            if (saved == null || saved.DrainedPercent <= 0)
            {
                StatusMessage = $"⚠️ {L("battery.noResultToExport")}";
                return;
            }

            if (_reportService == null)
            {
                StatusMessage = $"⚠️ {L("battery.reportServiceUnavailable")}";
                return;
            }

            var maskSensitive = _settingsService?.Settings.MaskSensitiveData ?? false;

            var selectedPath = _dialogService?.ShowSaveFileDialog(
                L("battery.exportReport"),
                $"StressTest_{saved.StartTime:yyyyMMdd_HHmm}",
                "HTML Report (*.html)|*.html|PDF Report (*.pdf)|*.pdf",
                ".html");

            if (string.IsNullOrEmpty(selectedPath)) return;

            StatusMessage = $"⏳ {L("battery.exportingReport")}...";

            string outputPath;
            if (selectedPath.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            {
                outputPath = await _reportService.ExportStressTestPdfAsync(saved, selectedPath, false, maskSensitive);
            }
            else // HTML
            {
                outputPath = await _reportService.ExportStressTestHtmlAsync(saved, selectedPath, false, maskSensitive);
            }

            StatusMessage = $"✅ {L("battery.reportExported")}";

            // Open the report
            _dialogService?.OpenUrl(outputPath);
        }
        catch (Exception ex)
        {
            StatusMessage = $"❌ {string.Format(L("battery.exportError"), ex.Message)}";
        }
    }


}
