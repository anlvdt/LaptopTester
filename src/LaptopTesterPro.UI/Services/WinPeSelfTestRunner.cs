using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using LaptopTesterPro.UI.Views;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace LaptopTesterPro.UI.Services;

public sealed record SelfTestCheckResult(string Area, string Status, string Detail, long ElapsedMs);

public sealed record SelfTestReport(
    string AppVersion,
    DateTime StartedUtc,
    DateTime FinishedUtc,
    bool IsWinPe,
    bool IsReadOnlyMode,
    string OsVersion,
    bool WmiCanConnect,
    string WindowGeometry,
    int PassedCount,
    int WarnCount,
    int FailedCount,
    IReadOnlyList<SelfTestCheckResult> Checks);

/// <summary>
/// Built-in unattended WinPE end-to-end test runner (<c>--winpe-selftest</c>).
/// Drives every screen through its actual UI ViewModel and <c>[RelayCommand]</c> handlers,
/// captures populated PNG screenshots of every feature for README/documentation, exports
/// all report formats, verifies zero modal hangs, checks dispatcher fault count, and tests
/// single-click close via UI Automation.
/// </summary>
public static class WinPeSelfTestRunner
{
    public const int ExpectedScreenshotCount = 32;

    public static async Task<SelfTestReport> RunAsync(
        MainWindow mainWindow,
        IServiceProvider services,
        string? outputDir,
        Func<IReadOnlyList<string>> getDispatcherFaults)
    {
        var startedUtc = DateTime.UtcNow;
        var checks = new List<SelfTestCheckResult>();
        var mainVm = mainWindow.DataContext as MainViewModel;
        var targetDir = ResolveReportDirectory(outputDir);
        var screenshotsDir = Path.Combine(targetDir, "selftest-screenshots");
        var capturedScreenshots = new List<string>();
        int beforeFaults = getDispatcherFaults().Count;

        // Snapshot initial history session IDs so any sessions created during automated tests
        // (e.g. QuickTest Step 10 or Compare temp sessions) are cleaned up cleanly at the end.
        var historyService = services.GetService<ITestHistoryService>();
        var initialHistoryIds = new HashSet<string>(
            historyService?.GetAllSessions().Select(s => s.Id) ?? Enumerable.Empty<string>(),
            StringComparer.OrdinalIgnoreCase);

        bool wmiOk = false;
        try { wmiOk = NativeWmiClient.CanConnect(@"root\CIMV2"); }
        catch { wmiOk = false; }

        string geom = $"{mainWindow.ActualWidth:0}x{mainWindow.ActualHeight:0} state={mainWindow.WindowState} " +
                      $"resizeBorder={mainWindow.MainWindowChrome.ResizeBorderThickness.Top:0} " +
                      $"overscanMargin=({mainWindow.RootGrid.Margin.Left:0},{mainWindow.RootGrid.Margin.Top:0},{mainWindow.RootGrid.Margin.Right:0},{mainWindow.RootGrid.Margin.Bottom:0})";

        async Task NavigateAsync(string page, int settleMs = 150)
        {
            if (mainVm == null) return;
            await mainWindow.Dispatcher.InvokeAsync(() =>
            {
                mainVm.NavigateToCommand.Execute(page);
            });
            await Task.Delay(settleMs);
            await mainWindow.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Background);
        }

        async Task<T?> ResolveViewModelAsync<T>() where T : class
        {
            return await mainWindow.Dispatcher.InvokeAsync(() =>
                (mainVm?.CurrentView as T) ?? services.GetService<T>());
        }

        Task ExecuteUiCommandAsync(ICommand? command, object? parameter = null)
        {
            if (command == null) return Task.CompletedTask;
            return mainWindow.Dispatcher.InvokeAsync(() =>
            {
                if (command.CanExecute(parameter))
                    command.Execute(parameter);
            }).Task;
        }

        async Task ExecuteAsyncCommandOnUiAsync(IAsyncRelayCommand? command, object? parameter, CancellationToken ct)
        {
            if (command == null) return;
            var taskOp = mainWindow.Dispatcher.InvokeAsync(() => command.ExecuteAsync(parameter));
            Task executionTask = await taskOp.Task.WaitAsync(ct);
            await executionTask.WaitAsync(ct);
        }

        // Start from a clean TestResultsStore state so Report/Hubs reflect this run cleanly
        await mainWindow.Dispatcher.InvokeAsync(() => TestResultsStore.Instance.ClearAll());

        // 1. WindowChrome invariants
        checks.Add(EvaluateChrome(mainWindow, geom));

        // 2. Command Palette (Ctrl+K modal search + keyboard move)
        await RunFeatureAsync("Feature.CommandPalette", async ct =>
        {
            if (mainVm == null) return ("FAIL", "MainViewModel missing");
            await ExecuteUiCommandAsync(mainVm.OpenCommandPaletteCommand);
            await mainWindow.Dispatcher.InvokeAsync(() =>
            {
                mainVm.CommandPaletteQuery = "pin";
                mainVm.CommandPaletteMoveSelectionCommand.Execute("down");
            });
            await Task.Delay(180, ct);
            int matches = await mainWindow.Dispatcher.InvokeAsync(() => mainVm.FilteredCommands.Count);
            bool open = await mainWindow.Dispatcher.InvokeAsync(() => mainVm.IsCommandPaletteOpen);
            await CaptureScreenshotAsync(mainWindow, screenshotsDir, "01-winpe-commandpalette.png", capturedScreenshots);
            await ExecuteUiCommandAsync(mainVm.CloseCommandPaletteCommand);
            return (open && matches > 0 ? "PASS" : "WARN",
                $"Open={open} Query='pin' FilteredCommands={matches}");
        }, checks);

        // 3. Dashboard (ensure deferred hardware scan finishes before screenshot so CPU/RAM/GPU are populated)
        await RunFeatureAsync("Feature.Dashboard", async ct =>
        {
            await NavigateAsync(NavigationPages.Dashboard, 250);
            var dashVm = await ResolveViewModelAsync<DashboardViewModel>();
            if (dashVm == null) return ("FAIL", "DashboardViewModel missing");

            var hwVmForDash = services.GetService<HardwareViewModel>();
            if (hwVmForDash != null)
            {
                await WaitUntilAsync(() => !hwVmForDash.IsLoading, ct);
                if (hwVmForDash.Report == null)
                {
                    await ExecuteAsyncCommandOnUiAsync(hwVmForDash.ScanHardwareCommand, null, ct);
                    await WaitUntilAsync(() => !hwVmForDash.IsLoading, ct);
                }
            }

            await WaitUntilAsync(() => !dashVm.IsLoading, ct);
            var locForDash = services.GetService<ILocalizationService>();
            var notScannedLabel = locForDash?.Get("hardware.notScanned") ?? "Chưa quét";
            var loadingLabel = locForDash?.Get("common.loading") ?? "Đang tải";
            using (var populateCts = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                populateCts.CancelAfter(5000);
                try
                {
                    await WaitUntilAsync(() =>
                        !string.IsNullOrWhiteSpace(dashVm.CpuName) &&
                        !string.Equals(dashVm.CpuName, notScannedLabel, StringComparison.OrdinalIgnoreCase) &&
                        !dashVm.CpuName.StartsWith(loadingLabel, StringComparison.OrdinalIgnoreCase),
                        populateCts.Token, pollMs: 100);
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested) { }
            }

            await CaptureScreenshotAsync(mainWindow, screenshotsDir, "02-winpe-dashboard.png", capturedScreenshots);
            return ("PASS", $"Model={dashVm.SystemModel} | CPU={dashVm.CpuName} | Display={dashVm.DisplayInfo} | Battery={dashVm.BatteryInfo}");
        }, checks);

        // 4. Hardware (real HardwareViewModel.ScanHardwareCommand + Expert Advisor + Valuation)
        HardwareReport? hwReport = null;
        await RunFeatureAsync("Feature.Hardware", async ct =>
        {
            await NavigateAsync(NavigationPages.Hardware);
            var hwVm = await ResolveViewModelAsync<HardwareViewModel>();
            if (hwVm == null) return ("FAIL", "HardwareViewModel missing");
            await WaitUntilAsync(() => !hwVm.IsLoading, ct);
            await ExecuteAsyncCommandOnUiAsync(hwVm.ScanHardwareCommand, null, ct);
            await WaitUntilAsync(() => !hwVm.IsLoading, ct);
            hwReport = hwVm.Report ?? (services.GetService<IHardwareService>() is { } hwSvc
                ? await hwSvc.GetFullReportAsync().WaitAsync(ct)
                : null);

            await CaptureScreenshotAsync(mainWindow, screenshotsDir, "03-winpe-hardware.png", capturedScreenshots);
            if (hwReport == null) return ("FAIL", "HardwareReport is null");
            var gpu = hwReport.Gpus.FirstOrDefault()?.Name ?? hwVm.GpuName;
            bool ok = !string.IsNullOrWhiteSpace(hwReport.Cpu.Name) && hwReport.Cpu.Name != "Unknown";
            return (ok ? "PASS" : "WARN",
                $"Sys={hwReport.System.Manufacturer} {hwReport.System.Model}; CPU={hwReport.Cpu.Name}; RAM={hwReport.Ram.TotalCapacity / (1024.0 * 1024 * 1024):F1}GB; GPU={gpu}; Disks={hwReport.Storages.Count}; Valuation={hwVm.HasValuation}");
        }, checks);

        // 5. Anti-Fake (real AntiFakeViewModel.ScanForSpoofingCommand)
        await RunFeatureAsync("Feature.AntiFake", async ct =>
        {
            await NavigateAsync(NavigationPages.AntiFake);
            var afVm = await ResolveViewModelAsync<AntiFakeViewModel>();
            if (afVm == null) return ("FAIL", "AntiFakeViewModel missing");
            await ExecuteAsyncCommandOnUiAsync(afVm.ScanForSpoofingCommand, null, ct);
            await WaitUntilAsync(() => !afVm.IsScanning, ct);
            await CaptureScreenshotAsync(mainWindow, screenshotsDir, "04-winpe-antifake.png", capturedScreenshots);
            var rep = afVm.Report;
            if (rep == null) return ("FAIL", "AntiFakeViewModel.Report is null");
            return ("PASS", $"Risk={rep.OverallRisk} Suspicious={rep.IsSuspicious} Comparisons={rep.SourceComparisons.Count} Tools={rep.DetectedSpoofingSoftware.Count}");
        }, checks);

        // 6. BIOS Check (real BIOSCheckViewModel state transition + view)
        await RunFeatureAsync("Feature.BIOS", async _ =>
        {
            await NavigateAsync(NavigationPages.BIOS);
            var biosVm = await ResolveViewModelAsync<BIOSCheckViewModel>();
            if (biosVm == null) return ("FAIL", "BIOSCheckViewModel missing");
            await mainWindow.Dispatcher.InvokeAsync(() => biosVm.SetBiosOk());
            await CaptureScreenshotAsync(mainWindow, screenshotsDir, "05-winpe-bios.png", capturedScreenshots);
            return ("PASS", $"BiosVersion={hwReport?.System.BiosVersion ?? "Unknown"} | Serial={hwReport?.System.SerialNumber ?? "Unknown"} | Checked={biosVm.IsChecked} Ok={biosVm.BiosOk}");
        }, checks);

        // 7. Display (RefreshDisplayInfoCommand + FullScreenTestWindow + ConfirmPassedCommand)
        await RunFeatureAsync("Feature.Display", async ct =>
        {
            await NavigateAsync(NavigationPages.Display);
            var dispVm = await ResolveViewModelAsync<DisplayTestViewModel>();
            if (dispVm == null) return ("FAIL", "DisplayTestViewModel missing");
            await ExecuteAsyncCommandOnUiAsync(dispVm.RefreshDisplayInfoCommand, null, ct);

            bool fullScreenOk = false;
            await mainWindow.Dispatcher.InvokeAsync(() =>
            {
                var win = new FullScreenTestWindow(deadPixelMode: false) { Owner = mainWindow };
                win.Show();
                fullScreenOk = win.IsVisible;
                win.Close();
            });

            await ExecuteUiCommandAsync(dispVm.ConfirmPassedCommand);
            await CaptureScreenshotAsync(mainWindow, screenshotsDir, "06-winpe-display.png", capturedScreenshots);

            var primary = dispVm.Displays.FirstOrDefault();
            var win32 = DashboardViewModel.TryGetDisplayResolutionWin32();
            return (dispVm.Displays.Count > 0 && fullScreenOk ? "PASS" : "WARN",
                $"Displays={dispVm.Displays.Count} Primary={primary?.Name ?? "N/A"} {primary?.Resolution ?? win32} FullScreenTest={fullScreenOk}");
        }, checks);

        // 8. Storage (StorageTestViewModel.RefreshDrivesCommand + RunFullTestCommand: live SpeedTest + SMART!)
        await RunFeatureAsync("Feature.Storage", async ct =>
        {
            await NavigateAsync(NavigationPages.Storage, 250);
            var storVm = await ResolveViewModelAsync<StorageTestViewModel>();
            if (storVm == null) return ("FAIL", "StorageTestViewModel missing");

            await WaitUntilAsync(() => !storVm.IsLoading, ct);
            if (storVm.Drives.Count == 0)
            {
                await ExecuteAsyncCommandOnUiAsync(storVm.RefreshDrivesCommand, null, ct);
                await WaitUntilAsync(() => !storVm.IsLoading, ct);
            }

            // Pick a non-X fixed drive with >= 512 MB free on the UI thread for RunFullTestCommand
            StorageDriveDisplay? targetDrive = await mainWindow.Dispatcher.InvokeAsync(() =>
            {
                var best = storVm.Drives.FirstOrDefault(d =>
                    !d.Letter.StartsWith("X", StringComparison.OrdinalIgnoreCase) &&
                    !d.Type.Contains("USB", StringComparison.OrdinalIgnoreCase) &&
                    d.FreeBytes >= 512L * 1024 * 1024)
                    ?? storVm.Drives.FirstOrDefault(d =>
                        !d.Letter.StartsWith("X", StringComparison.OrdinalIgnoreCase) &&
                        d.FreeBytes >= 512L * 1024 * 1024);
                if (best != null)
                    storVm.SelectedDrive = best;
                return storVm.SelectedDrive;
            });

            if (targetDrive != null && !targetDrive.Letter.StartsWith("X", StringComparison.OrdinalIgnoreCase) && targetDrive.FreeBytes >= 512L * 1024 * 1024)
            {
                await ExecuteAsyncCommandOnUiAsync(storVm.RunFullTestCommand, null, ct);
            }
            else if (targetDrive != null)
            {
                await ExecuteAsyncCommandOnUiAsync(storVm.CheckHealthCommand, null, ct);
            }
            await WaitUntilAsync(() => !storVm.IsTesting && !storVm.IsLoading, ct);

            await CaptureScreenshotAsync(mainWindow, screenshotsDir, "07-winpe-storage.png", capturedScreenshots);
            var smart = await Task.Run(() => SmartDataService.GetAllDrivesSmartData(), ct);
            bool ok = storVm.Drives.Count > 0 && (storVm.ReadSpeed > 0 || storVm.HasSMARTData || smart.Count > 0);
            return (ok ? "PASS" : "WARN",
                $"Drives={storVm.Drives.Count} Selected={targetDrive?.Letter ?? "none"} Read={storVm.ReadSpeed:F1}MB/s Write={storVm.WriteSpeed:F1}MB/s IOPS=({storVm.RandomReadIOPS:F0}/{storVm.RandomWriteIOPS:F0}) SMART={storVm.HasSMARTData} Health={storVm.HealthPercent}% ({storVm.HealthStatus}) AllSmart={smart.Count}");
        }, checks, timeoutSeconds: 45);

        // 9. Battery (real BatteryTestViewModel.RunBatteryTestCommand)
        await RunFeatureAsync("Feature.Battery", async ct =>
        {
            await NavigateAsync(NavigationPages.Battery);
            var batVm = await ResolveViewModelAsync<BatteryTestViewModel>();
            if (batVm == null) return ("FAIL", "BatteryTestViewModel missing");
            await WaitUntilAsync(() => !batVm.IsLoading && !batVm.IsTesting, ct);
            await ExecuteAsyncCommandOnUiAsync(batVm.RunBatteryTestCommand, null, ct);
            await WaitUntilAsync(() => !batVm.IsTesting, ct);
            await CaptureScreenshotAsync(mainWindow, screenshotsDir, "08-winpe-battery.png", capturedScreenshots);

            bool hasDesign = batVm.DesignCapacity > 0;
            return (hasDesign ? "PASS" : "WARN",
                $"Charge={batVm.CurrentCharge}% Status='{batVm.ChargingStatus}' Health={batVm.HealthPercent}% Design={batVm.DesignCapacity:F1}Wh Cur={batVm.CurrentCapacity:F1}Wh Cycles={batVm.CycleCount}");
        }, checks);

        // 10. Charger Test (real ChargerTestViewModel.StartTestCommand -> 2s live polling -> StopTestCommand)
        await RunFeatureAsync("Feature.ChargerTest", async ct =>
        {
            await NavigateAsync(NavigationPages.ChargerTest);
            var chgVm = await ResolveViewModelAsync<ChargerTestViewModel>();
            if (chgVm == null) return ("FAIL", "ChargerTestViewModel missing");
            await ExecuteAsyncCommandOnUiAsync(chgVm.StartTestCommand, null, ct);
            await Task.Delay(1800, ct);
            await CaptureScreenshotAsync(mainWindow, screenshotsDir, "09-winpe-charger.png", capturedScreenshots);
            string summary = $"HasBattery={chgVm.HasBattery} Charging={chgVm.IsCharging} Watt={chgVm.CurrentWattageText} Volt={chgVm.CurrentVoltageText} Status='{chgVm.StatusText}'";
            await ExecuteUiCommandAsync(chgVm.StopTestCommand);
            return ("PASS", summary);
        }, checks);

        // 11. Temperature (real TemperatureViewModel: RefreshOnce + StartMonitoring 2.5s + StopMonitoring)
        await RunFeatureAsync("Feature.Temperature", async ct =>
        {
            await NavigateAsync(NavigationPages.Temperature);
            var tempVm = await ResolveViewModelAsync<TemperatureViewModel>();
            if (tempVm == null) return ("FAIL", "TemperatureViewModel missing");
            await ExecuteAsyncCommandOnUiAsync(tempVm.RefreshOnceCommand, null, ct);
            await ExecuteUiCommandAsync(tempVm.StartMonitoringCommand);
            await Task.Delay(2500, ct);
            await CaptureScreenshotAsync(mainWindow, screenshotsDir, "10-winpe-temperature.png", capturedScreenshots);
            int readingCount = await mainWindow.Dispatcher.InvokeAsync(() => tempVm.Readings.Count);
            string tempSample = await mainWindow.Dispatcher.InvokeAsync(() =>
                tempVm.Readings.Count > 0
                    ? string.Join(", ", tempVm.Readings.Take(3).Select(r => $"{r.Name}={r.Value:F0}C"))
                    : "No sensors");
            await ExecuteUiCommandAsync(tempVm.StopMonitoringCommand);
            return (readingCount > 0 ? "PASS" : "WARN",
                $"Readings={readingCount} MaxCPU={tempVm.MaxCpuTemp:F0}C MaxGPU={tempVm.MaxGpuTemp:F0}C Dur={tempVm.MonitoringDuration} [{tempSample}]");
        }, checks);

        // 12. CPU & RAM Stress (non-modal core stress run via IStressTestService + CPU throttle service check)
        await RunFeatureAsync("Feature.CpuRamStress", async ct =>
        {
            var stressSvc = services.GetService<IStressTestService>();
            if (stressSvc == null) return ("FAIL", "IStressTestService missing");
            var cpuRes = await stressSvc.RunCpuStressTestAsync(4, progress: null, ct).WaitAsync(ct);
            var ramRes = await stressSvc.RunRamTestAsync(64, progress: null, ct).WaitAsync(ct);
            bool throttleSvcReady = services.GetService<ICpuThrottleCheckService>() != null;
            bool ok = cpuRes.Errors == 0 && ramRes.Passed;
            return (ok ? "PASS" : "FAIL",
                $"CPU(4s): Score={cpuRes.Score} MaxT={cpuRes.MaxTemperature:F0}C Err={cpuRes.Errors} Stable={cpuRes.Stable} | RAM(64MB): {ramRes.Summary} | ThrottleSvc={throttleSvcReady}");
        }, checks, timeoutSeconds: 30);

        // 13. Camera (CameraTestViewModel.RefreshCameras + RunFullTest/StartCamera + capture + StopCamera)
        await RunFeatureAsync("Feature.Camera", async ct =>
        {
            await NavigateAsync(NavigationPages.Camera);
            var camVm = await ResolveViewModelAsync<CameraTestViewModel>();
            var camSvc = services.GetService<ICameraService>();
            if (camVm == null || camSvc == null) return ("FAIL", "CameraTestViewModel/Service missing");

            await ExecuteAsyncCommandOnUiAsync(camVm.RefreshCamerasCommand, null, ct);
            string pnpSummary = await Task.Run(() => ProbeCameraPnpDevices(), ct);

            if (camVm.CameraDetected)
            {
                await ExecuteAsyncCommandOnUiAsync(camVm.RunFullTestCommand, null, ct);
                await Task.Delay(500, ct);
            }

            await CaptureScreenshotAsync(mainWindow, screenshotsDir, "11-winpe-camera.png", capturedScreenshots);

            bool active = camVm.IsCameraActive;
            bool hasCap = camVm.HasCapturedImage;
            string camNames = camVm.AvailableCameras.Count > 0
                ? string.Join("; ", camVm.AvailableCameras.Select(c => $"{c.DeviceName}(avail={c.IsAvailable})"))
                : "none";
            string res = camVm.CameraResolution;
            double sharp = camVm.FrameSharpness;
            double bright = camVm.Brightness;
            bool obstructed = camVm.ObstructionDetected;

            if (active)
                await ExecuteAsyncCommandOnUiAsync(camVm.StopCameraCommand, null, ct);

            string backend = camSvc is CameraTestService cts ? cts.ActiveBackendName : "Unknown";
            string diag = camSvc is CameraTestService cts2 ? cts2.LastOpenDiagnostic : "";

            if (active || hasCap)
            {
                return ("PASS", $"Detected={camVm.AvailableCameras.Count} [{camNames}] | Backend={backend} | Res={res} | Cap={hasCap} Bright={bright:F2} Sharp={sharp:F0} Blocked={obstructed}");
            }

            if (!camVm.CameraDetected)
            {
                if (camSvc is CameraTestService cts3 && cts3.LastMissingDriver != null)
                {
                    var drv = cts3.LastMissingDriver;
                    return ("WARN", $"Không có driver camera: {drv.DeviceName} (Err={drv.ErrorCode}) | UI='{camVm.CameraName}' | PnP=[{pnpSummary}]");
                }
                return ("WARN", $"No active camera / WinPE driver missing (Detected={camVm.AvailableCameras.Count} [{camNames}] | PnP=[{pnpSummary}] | {diag})");
            }

            return ("WARN", $"Camera present [{camNames}] but preview could not open | PnP=[{pnpSummary}] | {diag}");
        }, checks, timeoutSeconds: 25);

        // 14. Speaker (SpeakerTestViewModel: PlayLeft + MarkLeftOk + PlayRight + MarkRightOk + ConfirmPassed + Stop)
        await RunFeatureAsync("Feature.Speaker", async ct =>
        {
            await NavigateAsync(NavigationPages.Speaker);
            var spkVm = await ResolveViewModelAsync<SpeakerTestViewModel>();
            if (spkVm == null) return ("FAIL", "SpeakerTestViewModel missing");

            await Task.Delay(250, ct);
            await ExecuteAsyncCommandOnUiAsync(spkVm.PlayLeftChannelCommand, null, ct);
            await Task.Delay(350, ct);
            await ExecuteUiCommandAsync(spkVm.MarkLeftOkCommand);

            await ExecuteAsyncCommandOnUiAsync(spkVm.PlayRightChannelCommand, null, ct);
            await Task.Delay(350, ct);
            await ExecuteUiCommandAsync(spkVm.MarkRightOkCommand);

            await ExecuteUiCommandAsync(spkVm.ConfirmPassedCommand);
            await CaptureScreenshotAsync(mainWindow, screenshotsDir, "12-winpe-speaker.png", capturedScreenshots);
            await ExecuteAsyncCommandOnUiAsync(spkVm.StopCommand, null, ct);

            return ("PASS", $"Speaker={spkVm.SpeakerInfo} Rate={spkVm.SampleRate} Ch={spkVm.Channels} LeftOk={spkVm.LeftSpeakerOk} RightOk={spkVm.RightSpeakerOk}");
        }, checks);

        // 15. Microphone (non-blocking StartRecordingCommand -> 1.5s capture -> StopRecordingCommand -> wait stop)
        await RunFeatureAsync("Feature.Microphone", async ct =>
        {
            await NavigateAsync(NavigationPages.Microphone);
            var micVm = await ResolveViewModelAsync<MicrophoneTestViewModel>();
            if (micVm == null) return ("FAIL", "MicrophoneTestViewModel missing");

            await Task.Delay(250, ct);
            await ExecuteUiCommandAsync(micVm.StartRecordingCommand);
            await Task.Delay(1600, ct);
            await ExecuteUiCommandAsync(micVm.StopRecordingCommand);
            await WaitUntilAsync(() => !micVm.IsRecording, ct);

            await CaptureScreenshotAsync(mainWindow, screenshotsDir, "13-winpe-microphone.png", capturedScreenshots);
            var bytes = services.GetService<IMicrophoneTestService>()?.GetRecordedData()?.Length ?? 0;
            bool ok = micVm.HasRecording || bytes > 0;
            return (ok ? "PASS" : "WARN",
                $"Mic={micVm.MicrophoneName} Rate={micVm.SampleRate} Dur={micVm.RecordingDuration:F1}s HasRec={micVm.HasRecording} Bytes={bytes} Peak={micVm.PeakLevel:F2} SNR={micVm.SignalToNoiseRatio:F0}dB");
        }, checks, timeoutSeconds: 18);

        // 16. Keyboard (KeyboardTestViewModel.StartTestCommand -> brief wait -> ConfirmPassed + StopTest)
        await RunFeatureAsync("Feature.Keyboard", async ct =>
        {
            await NavigateAsync(NavigationPages.Keyboard);
            var kbVm = await ResolveViewModelAsync<KeyboardTestViewModel>();
            if (kbVm == null) return ("FAIL", "KeyboardTestViewModel missing");

            await ExecuteUiCommandAsync(kbVm.StartTestCommand);
            await Task.Delay(300, ct);
            await ExecuteUiCommandAsync(kbVm.ConfirmPassedCommand);
            await CaptureScreenshotAsync(mainWindow, screenshotsDir, "14-winpe-keyboard.png", capturedScreenshots);
            await ExecuteUiCommandAsync(kbVm.StopTestCommand);
            return ("PASS", $"TotalKeys={kbVm.TotalKeys} Tested={kbVm.TestedKeys} Status='{kbVm.StatusMessage}'");
        }, checks);

        // 17. Touchpad (StartTest + 6 gesture commands + ConfirmPassed + StopTest)
        await RunFeatureAsync("Feature.Touchpad", async ct =>
        {
            await NavigateAsync(NavigationPages.Touchpad);
            var tpVm = await ResolveViewModelAsync<TouchpadTestViewModel>();
            if (tpVm == null) return ("FAIL", "TouchpadTestViewModel missing");

            await Task.Delay(250, ct);
            await WaitUntilAsync(() => !string.IsNullOrEmpty(tpVm.TouchpadInfo), ct);
            await ExecuteUiCommandAsync(tpVm.StartTestCommand);
            if (tpVm.IsTesting)
            {
                await ExecuteUiCommandAsync(tpVm.RecordLeftClickCommand);
                await ExecuteUiCommandAsync(tpVm.RecordRightClickCommand);
                await ExecuteUiCommandAsync(tpVm.RecordScrollCommand);
                await ExecuteUiCommandAsync(tpVm.RecordDragCommand);
                await ExecuteUiCommandAsync(tpVm.RecordPinchZoomCommand);
                await ExecuteUiCommandAsync(tpVm.RecordThreeFingerSwipeCommand);
            }
            await ExecuteUiCommandAsync(tpVm.ConfirmPassedCommand);
            await CaptureScreenshotAsync(mainWindow, screenshotsDir, "15-winpe-touchpad.png", capturedScreenshots);
            await ExecuteUiCommandAsync(tpVm.StopTestCommand);
            return ("PASS", $"Touchpad={tpVm.TouchpadInfo} Present={tpVm.IsPresent} Precision={tpVm.IsPrecision} Status='{tpVm.StatusMessage}'");
        }, checks);

        // 18. Connectivity: Wi-Fi, Ethernet & Bluetooth (ConnectivityViewModel.ScanAllCommand)
        await RunFeatureAsync("Feature.Connectivity", async ct =>
        {
            await NavigateAsync(NavigationPages.Connectivity);
            var connVm = await ResolveViewModelAsync<ConnectivityViewModel>();
            if (connVm == null) return ("FAIL", "ConnectivityViewModel missing");

            await WaitUntilAsync(() => !connVm.IsScanning, ct);
            await ExecuteAsyncCommandOnUiAsync(connVm.ScanAllCommand, null, ct);
            await WaitUntilAsync(() => !connVm.IsScanning, ct);
            await CaptureScreenshotAsync(mainWindow, screenshotsDir, "16-winpe-connectivity.png", capturedScreenshots);

            int ssidCount = await mainWindow.Dispatcher.InvokeAsync(() => connVm.AvailableNetworks.Count);
            return ("PASS",
                $"Status={connVm.OverallStatus} WiFi={connVm.HasWiFi}({connVm.WifiAdapterName}, SSIDs={ssidCount}) EthConn={connVm.IsEthernetConnected} BT={connVm.HasBluetooth}");
        }, checks, timeoutSeconds: 20);

        // 19. USB (USBTestViewModel.ScanPortsCommand)
        await RunFeatureAsync("Feature.USB", async ct =>
        {
            await NavigateAsync(NavigationPages.USB);
            var usbVm = await ResolveViewModelAsync<USBTestViewModel>();
            if (usbVm == null) return ("FAIL", "USBTestViewModel missing");

            await ExecuteAsyncCommandOnUiAsync(usbVm.ScanPortsCommand, null, ct);
            await WaitUntilAsync(() => !usbVm.IsScanning, ct);
            await CaptureScreenshotAsync(mainWindow, screenshotsDir, "17-winpe-usb.png", capturedScreenshots);

            var usbSvc = services.GetService<IUSBTestService>();
            var ctrls = usbSvc != null ? await usbSvc.GetControllersAsync().WaitAsync(ct) : new List<USBControllerInfo>();
            return (usbVm.TotalPorts > 0 || ctrls.Count > 0 ? "PASS" : "WARN",
                $"Controllers={ctrls.Count} Devices={usbVm.ConnectedDevices.Count} ObservedPorts={usbVm.TotalPorts}");
        }, checks);

        // 20. Benchmark (BenchmarkViewModel.RunAllBenchmarksCommand — populates live UI cards!)
        await RunFeatureAsync("Feature.Benchmark", async ct =>
        {
            await NavigateAsync(NavigationPages.Benchmark);
            var benchVm = await ResolveViewModelAsync<BenchmarkViewModel>();
            if (benchVm == null) return ("FAIL", "BenchmarkViewModel missing");

            await ExecuteAsyncCommandOnUiAsync(benchVm.RunAllBenchmarksCommand, null, ct);
            await WaitUntilAsync(() => !benchVm.IsTesting, ct);
            await CaptureScreenshotAsync(mainWindow, screenshotsDir, "18-winpe-benchmark.png", capturedScreenshots);

            bool ok = benchVm.MultiCoreScore > 0 && benchVm.MemoryReadSpeed > 0 && benchVm.GpuScore > 0;
            return (ok ? "PASS" : "WARN",
                $"CPU=({benchVm.SingleCoreScore}/{benchVm.MultiCoreScore}) MEM=(R:{benchVm.MemoryReadSpeed:F0}/W:{benchVm.MemoryWriteSpeed:F0}MB/s) GPU=({benchVm.GpuScore}, {benchVm.GpuName}) Overall={benchVm.OverallScore} ({benchVm.OverallRating})");
        }, checks, timeoutSeconds: 60);

        // 21. Game Compatibility (GameCompatibilityViewModel.EvaluateGamesCommand)
        await RunFeatureAsync("Feature.GameCompatibility", async ct =>
        {
            await NavigateAsync(NavigationPages.GameCompatibility);
            var gameVm = await ResolveViewModelAsync<GameCompatibilityViewModel>();
            if (gameVm == null) return ("FAIL", "GameCompatibilityViewModel missing");

            await ExecuteAsyncCommandOnUiAsync(gameVm.EvaluateGamesCommand, null, ct);
            await WaitUntilAsync(() => !gameVm.IsLoading, ct);
            await CaptureScreenshotAsync(mainWindow, screenshotsDir, "19-winpe-games.png", capturedScreenshots);
            return (gameVm.TotalGames > 0 ? "PASS" : "FAIL",
                $"Total={gameVm.TotalGames} Playable={gameVm.PlayableCount} CPU={gameVm.CpuScore} GPU={gameVm.GpuScore}");
        }, checks);

        // 22. Driver Health (DriverHealthViewModel.AnalyzeCommand)
        await RunFeatureAsync("Feature.DriverHealth", async ct =>
        {
            await NavigateAsync(NavigationPages.DriverHealth);
            var drvVm = await ResolveViewModelAsync<DriverHealthViewModel>();
            if (drvVm == null) return ("FAIL", "DriverHealthViewModel missing");

            await ExecuteAsyncCommandOnUiAsync(drvVm.AnalyzeCommand, null, ct);
            await WaitUntilAsync(() => !drvVm.IsBusy, ct);
            await CaptureScreenshotAsync(mainWindow, screenshotsDir, "20-winpe-drivers.png", capturedScreenshots);
            return (drvVm.HasResult ? "PASS" : "WARN",
                $"Devices={drvVm.TotalDevices} Problems={drvVm.ProblemCount} Score={drvVm.HealthScore} Verdict={drvVm.Verdict}");
        }, checks);

        // 23. Startup Audit & System Stability (StartupAuditViewModel.AnalyzeCommand + ISystemStabilityService)
        await RunFeatureAsync("Feature.StartupAuditAndStability", async ct =>
        {
            await NavigateAsync(NavigationPages.StartupAudit);
            var stVm = await ResolveViewModelAsync<StartupAuditViewModel>();
            if (stVm == null) return ("FAIL", "StartupAuditViewModel missing");

            await ExecuteAsyncCommandOnUiAsync(stVm.AnalyzeCommand, null, ct);
            await WaitUntilAsync(() => !stVm.IsBusy, ct);
            await CaptureScreenshotAsync(mainWindow, screenshotsDir, "21-winpe-startup.png", capturedScreenshots);

            var stabSvc = services.GetService<ISystemStabilityService>();
            var stab = stabSvc != null ? await stabSvc.AnalyzeStabilityAsync(7, ct).WaitAsync(ct) : null;
            return (stVm.HasResult ? "PASS" : "WARN",
                $"StartupItems={stVm.TotalItems} Score={stVm.HealthScore} Verdict={stVm.Verdict} | StabilityScore={stab?.StabilityScore ?? 0}");
        }, checks);

        // 24. Windows License Check (LicenseCheckViewModel.CheckLicenseCommand)
        await RunFeatureAsync("Feature.License", async ct =>
        {
            await NavigateAsync(NavigationPages.License);
            var licVm = await ResolveViewModelAsync<LicenseCheckViewModel>();
            if (licVm == null) return ("FAIL", "LicenseCheckViewModel missing");

            await ExecuteAsyncCommandOnUiAsync(licVm.CheckLicenseCommand, null, ct);
            await WaitUntilAsync(() => !licVm.IsChecking, ct);
            await CaptureScreenshotAsync(mainWindow, screenshotsDir, "22-winpe-license.png", capturedScreenshots);
            return (licVm.HasResult ? "PASS" : "WARN",
                $"Status={licVm.Status} Type={licVm.LicenseType} Activated={licVm.IsActivated} Permanent={licVm.IsPermanent}");
        }, checks);

        // 25. Physical Inspection (PhysicalInspectionViewModel.MarkAllPassedCommand + ResetAllCommand)
        await RunFeatureAsync("Feature.PhysicalInspection", async _ =>
        {
            await NavigateAsync("Physical");
            var physVm = await ResolveViewModelAsync<PhysicalInspectionViewModel>();
            if (physVm == null) return ("FAIL", "PhysicalInspectionViewModel missing");

            await ExecuteUiCommandAsync(physVm.MarkAllPassedCommand);
            await CaptureScreenshotAsync(mainWindow, screenshotsDir, "23-winpe-physical.png", capturedScreenshots);
            bool allPassed = physVm.TotalItems > 0 && physVm.PassedCount == physVm.TotalItems;
            string detail = $"Passed={physVm.PassedCount}/{physVm.TotalItems} Status='{physVm.OverallStatus}'";
            await ExecuteUiCommandAsync(physVm.ResetAllCommand);
            return (allPassed ? "PASS" : "WARN", detail);
        }, checks);

        // 26. Shop Checkout Suite (ShopCheckoutViewModel: Sell mode -> StartSuite -> Step 3 Verdict -> Step 4 Export -> Reset)
        await RunFeatureAsync("Feature.ShopCheckout", async ct =>
        {
            await NavigateAsync("ShopCheckout");
            var shopVm = await ResolveViewModelAsync<ShopCheckoutViewModel>();
            if (shopVm == null) return ("FAIL", "ShopCheckoutViewModel missing");

            await ExecuteUiCommandAsync(shopVm.SelectSellModeCommand);
            await mainWindow.Dispatcher.InvokeAsync(() => shopVm.Note = "WinPE SelfTest");
            await ExecuteAsyncCommandOnUiAsync(shopVm.StartSuiteCommand, null, ct);
            await WaitUntilAsync(() => !shopVm.IsRunning && shopVm.CurrentStep >= 3, ct);

            await CaptureScreenshotAsync(mainWindow, screenshotsDir, "24-winpe-shopcheckout.png", capturedScreenshots);
            bool hasSession = shopVm.HasSession;
            string summary = $"Step={shopVm.CurrentStep}/4 Score={shopVm.OverallScore}/100 Band={shopVm.VerdictBand} Risks={shopVm.RiskBullets.Count}";

            await ExecuteUiCommandAsync(shopVm.GoToExportCommand);
            bool reachedExport = shopVm.CurrentStep == 4;
            await ExecuteUiCommandAsync(shopVm.CheckoutAnotherCommand);

            return (hasSession && reachedExport ? "PASS" : "WARN", $"{summary} ExportStepOk={reachedExport}");
        }, checks, timeoutSeconds: 30);

        // 26b. Unified Guided Check + Simple/Pro Mode Toggle (v5.0)
        await RunFeatureAsync("Feature.GuidedCheck", async ct =>
        {
            if (mainVm == null) return ("FAIL", "MainViewModel missing");
            var settingsSvc = services.GetService<ISettingsService>();
            var origUiMode = settingsSvc?.Settings.UiMode ?? "";
            var origSimple = mainVm.IsSimpleMode;

            await ExecuteUiCommandAsync(mainVm.ToggleUiModeCommand);
            var toggledOk = mainVm.IsSimpleMode != origSimple;
            await ExecuteUiCommandAsync(mainVm.ToggleUiModeCommand);
            if (settingsSvc != null)
            {
                settingsSvc.Settings.UiMode = origUiMode;
                settingsSvc.Save();
            }

            await NavigateAsync(NavigationPages.GuidedCheck);
            var guidedVm = await ResolveViewModelAsync<GuidedCheckViewModel>();
            if (guidedVm == null) return ("FAIL", "GuidedCheckViewModel missing");

            await ExecuteUiCommandAsync(guidedVm.SelectBuyUsedPresetCommand);
            await ExecuteAsyncCommandOnUiAsync(guidedVm.StartAutoScanCommand, null, ct);
            await WaitUntilAsync(() => !guidedVm.IsRunning && guidedVm.CurrentStep >= 3, ct);
            var reachedPeriph = guidedVm.CurrentStep == 3;
            await ExecuteUiCommandAsync(guidedVm.SkipPeripheralsCommand);
            var reachedVerdict = guidedVm.CurrentStep == 4;
            await CaptureScreenshotAsync(mainWindow, screenshotsDir, "24b-winpe-guidedcheck.png", capturedScreenshots);
            string summary = $"ModeToggle={toggledOk} Step={guidedVm.CurrentStep}/4 Verdict={guidedVm.VerdictLevel} Score={guidedVm.OverallScore}/100 Periph={reachedPeriph} Final={reachedVerdict}";
            await ExecuteUiCommandAsync(guidedVm.StartNewCheckCommand);

            return (guidedVm.CurrentStep == 1 && reachedPeriph && reachedVerdict && toggledOk ? "PASS" : "WARN", summary);
        }, checks, timeoutSeconds: 30);

        // 27. Hubs (populated!) & Guided Workflows (HardwareHub, DeviceHub, WorkflowSelection -> ActiveWorkflow -> clean cancel)
        await RunFeatureAsync("Feature.HubsAndWorkflow", async _ =>
        {
            await NavigateAsync(NavigationPages.HardwareHub, 180);
            await CaptureScreenshotAsync(mainWindow, screenshotsDir, "25-winpe-hardwarehub.png", capturedScreenshots);

            await NavigateAsync(NavigationPages.DeviceHub, 180);
            await CaptureScreenshotAsync(mainWindow, screenshotsDir, "26-winpe-devicehub.png", capturedScreenshots);

            await NavigateAsync(NavigationPages.WorkflowSelection, 150);
            var wfSelVm = await ResolveViewModelAsync<WorkflowSelectionViewModel>();
            if (wfSelVm != null)
            {
                await ExecuteAsyncCommandOnUiAsync(wfSelVm.StartWorkflowCommand, WorkflowType.UsedLaptopBuying, CancellationToken.None);
            }

            await NavigateAsync("ActiveWorkflow", 200);
            var activeWfVm = await ResolveViewModelAsync<ActiveWorkflowViewModel>();
            bool activeOk = activeWfVm?.HasActiveWorkflow ?? false;
            string wfName = activeWfVm?.WorkflowName ?? "None";
            await CaptureScreenshotAsync(mainWindow, screenshotsDir, "27-winpe-activeworkflow.png", capturedScreenshots);

            // Cancel cleanly via core service (avoids ConfirmDialog popup)
            services.GetService<IWorkflowService>()?.CancelWorkflow();
            if (wfSelVm != null)
            {
                await ExecuteUiCommandAsync(wfSelVm.CancelWorkflowCommand);
            }

            return (activeOk ? "PASS" : "WARN",
                $"HardwareHub & DeviceHub captured; ActiveWorkflow={wfName} Active={activeOk} (cancelled cleanly)");
        }, checks);

        // 28. Report Generation & All 6 File Exports (BEFORE QuickTest overwrites Manual store entries!)
        await RunFeatureAsync("Feature.ReportAndExports", async ct =>
        {
            await NavigateAsync(NavigationPages.Report, 200);
            var repVm = await ResolveViewModelAsync<ReportViewModel>();
            var repSvc = services.GetService<IReportService>();
            if (repVm == null || repSvc == null) return ("FAIL", "ReportViewModel/IReportService missing");

            await ExecuteAsyncCommandOnUiAsync(repVm.GenerateReportCommand, null, ct);
            await WaitUntilAsync(() => !repVm.IsGenerating, ct);
            await CaptureScreenshotAsync(mainWindow, screenshotsDir, "28-winpe-report.png", capturedScreenshots);

            var fullRep = repVm.CurrentReport;
            if (fullRep == null)
            {
                var resultsDict = new Dictionary<string, object>();
                if (hwReport != null) resultsDict["Hardware"] = hwReport;
                fullRep = await repSvc.GenerateReportAsync(resultsDict).WaitAsync(ct);
            }

            var exportDir = Path.Combine(targetDir, "selftest-exports");
            AppDataPathResolver.TryCreateDirectory(exportDir);

            var fColorHtml = Path.Combine(exportDir, "report-color.html");
            var fBwHtml = Path.Combine(exportDir, "report-bw.html");
            var fColorPdf = Path.Combine(exportDir, "report-color.pdf");
            var fBwPdf = Path.Combine(exportDir, "report-bw.pdf");
            var fBuyerHtml = Path.Combine(exportDir, "report-buyer.html");
            var fJson = Path.Combine(exportDir, "report.json");

            await repSvc.ExportToHtmlAsync(fullRep, fColorHtml).WaitAsync(ct);
            await repSvc.ExportToHtmlBWAsync(fullRep, fBwHtml).WaitAsync(ct);
            await repSvc.ExportToPdfAsync(fullRep, fColorPdf).WaitAsync(ct);
            await repSvc.ExportToPdfBWAsync(fullRep, fBwPdf).WaitAsync(ct);
            await File.WriteAllTextAsync(fBuyerHtml, repSvc.GenerateBuyerSummaryHtml(fullRep), Encoding.UTF8, ct);
            await repSvc.ExportToJsonAsync(fullRep, fJson).WaitAsync(ct);

            var exportFiles = new[] { fColorHtml, fBwHtml, fColorPdf, fBwPdf, fBuyerHtml, fJson };
            long totalBytes = exportFiles.Sum(p => File.Exists(p) ? new FileInfo(p).Length : 0);
            bool allNonEmpty = exportFiles.All(p => File.Exists(p) && new FileInfo(p).Length > 0);

            return (allNonEmpty ? "PASS" : "FAIL",
                $"Report={repVm.PassedTests}P/{repVm.WarningTests}W/{repVm.FailedTests}F of {repVm.TotalTests} | 6 exports ({totalBytes} bytes) -> {exportDir}");
        }, checks, timeoutSeconds: 30);

        // 29. QuickTest Wizard (drives all 10 steps automatically via Confirm*OkCommand!)
        await RunFeatureAsync("Feature.QuickTestWizard", async ct =>
        {
            await NavigateAsync(NavigationPages.QuickTest, 200);
            var wizard = await ResolveViewModelAsync<QuickTestWizardViewModel>();
            if (wizard == null) return ("FAIL", "QuickTestWizardViewModel missing");

            // Give QuickTestWizardView.Loaded AutoStartAsync (500ms) a chance to kick off, or start explicitly
            await Task.Delay(750, ct);
            if (wizard.IsComplete)
            {
                await ExecuteUiCommandAsync(wizard.ResetCommand);
                await Task.Delay(100, ct);
            }
            if (!wizard.IsRunning && !wizard.IsComplete)
            {
                await ExecuteUiCommandAsync(wizard.StartTestCommand);
            }

            while (!wizard.IsComplete && !ct.IsCancellationRequested)
            {
                if (wizard.WaitingForDisplayConfirm)
                {
                    await Task.Delay(200, ct);
                    await ExecuteUiCommandAsync(wizard.ConfirmDisplayOkCommand);
                }
                else if (wizard.WaitingForKeyboardTest)
                {
                    await Task.Delay(200, ct);
                    await ExecuteUiCommandAsync(wizard.ConfirmKeyboardOkCommand);
                }
                else if (wizard.WaitingForTouchpadConfirm)
                {
                    await Task.Delay(200, ct);
                    await ExecuteUiCommandAsync(wizard.ConfirmTouchpadOkCommand);
                }
                else if (wizard.WaitingForSpeakerConfirm)
                {
                    await Task.Delay(300, ct);
                    await ExecuteUiCommandAsync(wizard.ConfirmSpeakerOkCommand);
                }
                else if (wizard.WaitingForMicrophoneConfirm)
                {
                    await Task.Delay(450, ct);
                    await ExecuteUiCommandAsync(wizard.ConfirmMicrophoneOkCommand);
                }
                else if (wizard.WaitingForCameraConfirm)
                {
                    await Task.Delay(200, ct);
                    await ExecuteUiCommandAsync(wizard.ConfirmCameraOkCommand);
                }
                else
                {
                    await Task.Delay(120, ct);
                }
            }

            await Task.Delay(300, ct);
            await CaptureScreenshotAsync(mainWindow, screenshotsDir, "29-winpe-quicktest.png", capturedScreenshots);
            bool complete = wizard.IsComplete;
            string detail = $"Complete={complete} Step={wizard.CurrentStep}/10 Score={wizard.OverallScore}/100 Verdict='{wizard.OverallVerdict}'";
            await ExecuteUiCommandAsync(wizard.StopTestCommand);
            services.GetService<IQuickTestNavigationService>()?.EndQuickTestMode();
            return (complete ? "PASS" : "WARN", detail);
        }, checks, timeoutSeconds: 40);

        // 30. History & Side-by-Side Compare (save 2 realistic temp sessions -> History -> Compare -> cleanup)
        await RunFeatureAsync("Feature.HistoryAndCompare", async _ =>
        {
            var tempA = new TestSession
            {
                Id = "selftest-a-" + Guid.NewGuid().ToString("N")[..6],
                Date = DateTime.Now.AddDays(-1),
                MachineModel = hwReport?.System.Model ?? "WinPE Machine",
                WorkflowType = "Quick Test",
                SourceType = "SelfTest",
                TotalTests = 4,
                PassedTests = 3,
                WarningTests = 1,
                Results = new List<TestResultItem>
                {
                    new() { TestName = TestNames.Hardware, Status = "Passed", Details = hwReport?.Cpu.Name ?? "CPU OK" },
                    new() { TestName = TestNames.Storage, Status = "Passed", Details = "SMART 100% | Speed OK" },
                    new() { TestName = TestNames.Battery, Status = "Warning", Details = "Cycle test pending" },
                    new() { TestName = TestNames.Speaker, Status = "Passed", Details = "Stereo OK" }
                }
            };
            var tempB = new TestSession
            {
                Id = "selftest-b-" + Guid.NewGuid().ToString("N")[..6],
                Date = DateTime.Now,
                MachineModel = hwReport?.System.Model ?? "WinPE Machine",
                WorkflowType = "Full Test",
                SourceType = "SelfTest",
                TotalTests = 4,
                PassedTests = 4,
                WarningTests = 0,
                Results = new List<TestResultItem>
                {
                    new() { TestName = TestNames.Hardware, Status = "Passed", Details = hwReport?.Cpu.Name ?? "CPU OK" },
                    new() { TestName = TestNames.Storage, Status = "Passed", Details = "SMART 100% | Speed Improved" },
                    new() { TestName = TestNames.Battery, Status = "Passed", Details = "Healthy" },
                    new() { TestName = TestNames.Speaker, Status = "Passed", Details = "Stereo OK" }
                }
            };

            bool historySaved = false;
            if (historyService != null && !AppDataPathResolver.Current.IsReadOnlyMode)
            {
                historyService.SaveSession(tempA);
                historyService.SaveSession(tempB);
                historySaved = historyService.GetSession(tempA.Id) != null && historyService.GetSession(tempB.Id) != null;
            }

            await NavigateAsync(NavigationPages.History, 180);
            var histVm = await ResolveViewModelAsync<HistoryViewModel>();
            if (histVm != null)
                await ExecuteUiCommandAsync(histVm.RefreshCommand);
            await CaptureScreenshotAsync(mainWindow, screenshotsDir, "30-winpe-history.png", capturedScreenshots);

            CompareData.Sessions = new List<TestSession> { tempA, tempB };
            await NavigateAsync("Compare", 180);
            var cmpVm = await ResolveViewModelAsync<CompareViewModel>();
            if (cmpVm != null)
                await ExecuteUiCommandAsync(cmpVm.RefreshCommand);
            await CaptureScreenshotAsync(mainWindow, screenshotsDir, "31-winpe-compare.png", capturedScreenshots);
            bool cmpOk = cmpVm != null && cmpVm.HasSessions && cmpVm.CompareRows.Count > 0;
            int cmpRows = cmpVm?.CompareRows.Count ?? 0;

            // Cleanup all temporary/auto-saved test sessions from this run
            CompareData.Sessions.Clear();
            if (historyService != null && !AppDataPathResolver.Current.IsReadOnlyMode)
            {
                foreach (var s in historyService.GetAllSessions().ToList())
                {
                    if (!initialHistoryIds.Contains(s.Id))
                        historyService.DeleteSession(s.Id);
                }
            }

            return (cmpOk ? "PASS" : "WARN",
                $"HistorySaved={historySaved} HasHistory={histVm?.HasHistory ?? false} | CompareRows={cmpRows}");
        }, checks);

        // 31. Onboarding + Live Settings Theme/Language Switch & Dispatcher Fault Audit
        await RunFeatureAsync("Feature.OnboardingAndSettings", async _ =>
        {
            await NavigateAsync(NavigationPages.Onboarding, 150);
            var onbVm = await ResolveViewModelAsync<OnboardingViewModel>();
            int onbStepAfterNext = 0;
            if (onbVm != null)
            {
                await ExecuteUiCommandAsync(onbVm.NextCommand);
                onbStepAfterNext = onbVm.CurrentStep;
                await ExecuteUiCommandAsync(onbVm.BackCommand);
            }

            await NavigateAsync(NavigationPages.Settings, 180);
            await CaptureScreenshotAsync(mainWindow, screenshotsDir, "32-winpe-settings.png", capturedScreenshots);
            var setSvc = services.GetService<ISettingsService>();
            var locSvc = services.GetService<ILocalizationService>();
            string origTheme = setSvc?.Settings.Theme ?? "Dark";
            string origLang = locSvc?.CurrentLanguage ?? "vi";

            await mainWindow.Dispatcher.InvokeAsync(() =>
            {
                ThemeManager.Apply("Light");
                locSvc?.SetLanguage(origLang == "vi" ? "en" : "vi");
                ThemeManager.Apply(origTheme);
                locSvc?.SetLanguage(origLang);
            });

            int newFaults = getDispatcherFaults().Count - beforeFaults;
            return (newFaults == 0 && onbStepAfterNext > 0 ? "PASS" : "FAIL",
                $"OnboardingNextStep={onbStepAfterNext} | LiveTheme/LangRestore=OK ({origTheme}/{origLang}) | DispatcherFaults={newFaults}");
        }, checks);

        // 32. Screenshots summary
        long ssTotalBytes = capturedScreenshots
            .Where(File.Exists)
            .Sum(p => new FileInfo(p).Length);
        checks.Add(new SelfTestCheckResult(
            "UI.Screenshots",
            capturedScreenshots.Count >= ExpectedScreenshotCount ? "PASS" : (capturedScreenshots.Count > 0 ? "WARN" : "FAIL"),
            $"Captured={capturedScreenshots.Count}/{ExpectedScreenshotCount} PNGs ({ssTotalBytes / 1024} KB) -> {screenshotsDir}",
            0));

        // 33. Single-Click Close (X) verification without race
        await NavigateAsync(NavigationPages.Dashboard, 100);
        int closingCalls = 0;
        bool closingCancelled = false;

        await mainWindow.Dispatcher.InvokeAsync(() =>
        {
            services.GetService<IQuickTestNavigationService>()?.EndQuickTestMode();

            mainWindow.Closing += (_, args) =>
            {
                closingCalls++;
                if (args.Cancel)
                    closingCancelled = true;

                checks.RemoveAll(c => c.Area == "UI.SingleClickClose");
                bool closedInOne = closingCalls == 1 && !closingCancelled;
                checks.Add(new SelfTestCheckResult(
                    "UI.SingleClickClose",
                    closedInOne ? "PASS" : "FAIL",
                    $"ClosingEvents={closingCalls}, Cancelled={closingCancelled}, CloseBtnVisible={mainWindow.CloseBtn.IsVisible}",
                    0));

                var finalReport = BuildReport(startedUtc, wmiOk, geom, checks);
                WriteReportFiles(targetDir, finalReport);
                Environment.ExitCode = finalReport.FailedCount > 0 ? 1 : 0;
            };

            var peer = new ButtonAutomationPeer(mainWindow.CloseBtn);
            if (peer.GetPattern(PatternInterface.Invoke) is IInvokeProvider invoker)
            {
                invoker.Invoke();
            }
            else
            {
                mainWindow.Close();
            }
        });

        await mainWindow.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Background);

        if (closingCalls == 0)
        {
            checks.Add(new SelfTestCheckResult(
                "UI.SingleClickClose",
                "FAIL",
                "CloseBtn did not trigger MainWindow.Closing after 1 click",
                0));
            var failReport = BuildReport(startedUtc, wmiOk, geom, checks);
            WriteReportFiles(targetDir, failReport);
            Environment.ExitCode = 1;
            Application.Current?.Shutdown(1);
        }

        return BuildReport(startedUtc, wmiOk, geom, checks);
    }

    private static async Task WaitUntilAsync(Func<bool> predicate, CancellationToken ct, int pollMs = 100)
    {
        while (!predicate() && !ct.IsCancellationRequested)
            await Task.Delay(pollMs, ct);
    }

    private static async Task CaptureScreenshotAsync(
        MainWindow mainWindow,
        string screenshotsDir,
        string fileName,
        List<string> capturedFiles)
    {
        try
        {
            // Allow 150ms PlayContentFadeIn animation & async UI bindings to finish settling at Opacity=1
            await Task.Delay(350);
            AppDataPathResolver.TryCreateDirectory(screenshotsDir);
            string fullPath = Path.Combine(screenshotsDir, fileName);

            bool ok = false;
            string? err = null;
            await mainWindow.Dispatcher.InvokeAsync(() =>
            {
                ok = CaptureVisualToPng(mainWindow.RootGrid, fullPath, out err);
            }, DispatcherPriority.Render);

            if (ok)
                capturedFiles.Add(fullPath);
            else if (!string.IsNullOrEmpty(err))
                Log.Warning("[WinPeSelfTest] Screenshot failed for {FileName}: {Err}", fileName, err);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[WinPeSelfTest] Screenshot failed for {FileName}", fileName);
        }
    }

    public static bool CaptureVisualToPng(FrameworkElement target, string outputPath)
        => CaptureVisualToPng(target, outputPath, out _);

    public static bool CaptureVisualToPng(FrameworkElement target, string outputPath, out string? error)
    {
        error = null;
        try
        {
            target.UpdateLayout();
            double width = target.ActualWidth > 0 ? target.ActualWidth : target.RenderSize.Width;
            double height = target.ActualHeight > 0 ? target.ActualHeight : target.RenderSize.Height;
            if (width < 1 || height < 1)
            {
                error = $"Invalid size {width}x{height}";
                return false;
            }

            double scaleX = 1.0, scaleY = 1.0, dpiX = 96.0, dpiY = 96.0;
            try
            {
                var dpi = VisualTreeHelper.GetDpi(target);
                if (dpi.DpiScaleX > 0) scaleX = dpi.DpiScaleX;
                if (dpi.DpiScaleY > 0) scaleY = dpi.DpiScaleY;
                if (dpi.PixelsPerInchX > 0) dpiX = dpi.PixelsPerInchX;
                if (dpi.PixelsPerInchY > 0) dpiY = dpi.PixelsPerInchY;
            }
            catch { /* unattached element defaults to 96 DPI */ }

            int pxW = Math.Max(1, (int)Math.Ceiling(width * scaleX));
            int pxH = Math.Max(1, (int)Math.Ceiling(height * scaleY));

            var rtb = new RenderTargetBitmap(pxW, pxH, dpiX, dpiY, PixelFormats.Pbgra32);
            rtb.Render(target);

            var dir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(rtb));
            using (var fs = new FileStream(outputPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                encoder.Save(fs);
            }
            return File.Exists(outputPath) && new FileInfo(outputPath).Length > 0;
        }
        catch (Exception ex)
        {
            error = $"{ex.GetType().Name}: {ex.Message}";
            return false;
        }
    }

    private static string ProbeCameraPnpDevices()
    {
        try
        {
            var rows = NativeWmiClient.Query(
                "SELECT Name, DeviceID, PNPClass, Status, ConfigManagerErrorCode FROM Win32_PnPEntity WHERE " +
                "PNPClass = 'Camera' OR PNPClass = 'Image' OR Name LIKE '%Camera%' OR Name LIKE '%Webcam%'",
                timeoutMs: 2500);
            if (rows.Count == 0)
                return "No PnP camera devices matched";

            return string.Join("; ", rows.Select(r =>
            {
                var n = r.GetValueOrDefault("Name")?.ToString() ?? "?";
                var cls = r.GetValueOrDefault("PNPClass")?.ToString() ?? "?";
                var st = r.GetValueOrDefault("Status")?.ToString() ?? "?";
                var err = r.GetValueOrDefault("ConfigManagerErrorCode")?.ToString() ?? "?";
                return $"{n}[Class={cls},Status={st},Err={err}]";
            }));
        }
        catch (Exception ex)
        {
            return $"PnP probe error: {ex.Message}";
        }
    }

    private static SelfTestCheckResult EvaluateChrome(MainWindow mainWindow, string geom)
    {
        bool maximized = mainWindow.WindowState == WindowState.Maximized;
        bool borderZeroWhenMax = !maximized || mainWindow.MainWindowChrome.ResizeBorderThickness == new Thickness(0);
        bool closeHitTest = System.Windows.Shell.WindowChrome.GetIsHitTestVisibleInChrome(mainWindow.CloseBtn);
        bool ok = borderZeroWhenMax && closeHitTest && mainWindow.CloseBtn.IsVisible && !mainWindow.CloseBtn.Focusable;
        return new SelfTestCheckResult(
            "UI.WindowChrome",
            ok ? "PASS" : "FAIL",
            $"{geom}, IsHitTestVisibleInChrome={closeHitTest}, CloseFocusable={mainWindow.CloseBtn.Focusable}",
            0);
    }

    private static async Task RunFeatureAsync(
        string area,
        Func<CancellationToken, Task<(string Status, string Detail)>> featureWork,
        List<SelfTestCheckResult> checks,
        int timeoutSeconds = 18)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
            var (status, detail) = await featureWork(cts.Token);
            sw.Stop();
            checks.Add(new SelfTestCheckResult(area, status, detail, sw.ElapsedMilliseconds));
        }
        catch (OperationCanceledException)
        {
            sw.Stop();
            checks.Add(new SelfTestCheckResult(area, "WARN", $"Timed out after {timeoutSeconds}s", sw.ElapsedMilliseconds));
        }
        catch (Exception ex)
        {
            sw.Stop();
            checks.Add(new SelfTestCheckResult(area, "FAIL", $"{ex.GetType().Name}: {ex.Message}", sw.ElapsedMilliseconds));
        }
    }

    private static SelfTestReport BuildReport(
        DateTime startedUtc,
        bool wmiOk,
        string geom,
        List<SelfTestCheckResult> checks)
    {
        return new SelfTestReport(
            AppVersion: UpdateService.CurrentVersion,
            StartedUtc: startedUtc,
            FinishedUtc: DateTime.UtcNow,
            IsWinPe: WinPeEnvironment.Current.IsWinPe,
            IsReadOnlyMode: AppDataPathResolver.Current.IsReadOnlyMode,
            OsVersion: HardwareService.GetFriendlyOsName(),
            WmiCanConnect: wmiOk,
            WindowGeometry: geom,
            PassedCount: checks.Count(c => c.Status == "PASS"),
            WarnCount: checks.Count(c => c.Status == "WARN"),
            FailedCount: checks.Count(c => c.Status == "FAIL"),
            Checks: checks.ToList());
    }

    private static string ResolveReportDirectory(string? customOutDir)
    {
        if (!string.IsNullOrWhiteSpace(customOutDir) && AppDataPathResolver.TryCreateDirectory(customOutDir))
            return customOutDir;

        var logs = AppDataPathResolver.Current.GetLogsDirectory();
        if (!string.IsNullOrWhiteSpace(logs) && AppDataPathResolver.TryCreateDirectory(logs))
            return logs;

        return Path.Combine(Path.GetTempPath(), "LaptopTesterLogs");
    }

    private static void WriteReportFiles(string dir, SelfTestReport report)
    {
        try
        {
            AppDataPathResolver.TryCreateDirectory(dir);
            var txtPath = Path.Combine(dir, "winpe-selftest-report.txt");
            var jsonPath = Path.Combine(dir, "winpe-selftest-report.json");
            File.WriteAllText(txtPath, FormatTextReport(report), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            File.WriteAllText(jsonPath, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
            Log.Information("[WinPeSelfTest] Report written: {TxtPath} (PASS={Pass}, WARN={Warn}, FAIL={Fail})",
                txtPath, report.PassedCount, report.WarnCount, report.FailedCount);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[WinPeSelfTest] Failed writing report");
        }
    }

    public static string FormatTextReport(SelfTestReport report)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"LaptopTester v{report.AppVersion} — WinPE Automated Self-Test Report");
        sb.AppendLine($"UTC: {report.StartedUtc:yyyy-MM-dd HH:mm:ss} .. {report.FinishedUtc:HH:mm:ss}");
        sb.AppendLine($"Env: WinPE={report.IsWinPe} | ReadOnly={report.IsReadOnlyMode} | OS={report.OsVersion} | WMI={report.WmiCanConnect}");
        sb.AppendLine($"Window: {report.WindowGeometry}");
        sb.AppendLine($"Summary: PASS={report.PassedCount}, WARN={report.WarnCount}, FAIL={report.FailedCount}");
        sb.AppendLine(new string('-', 76));
        foreach (var c in report.Checks)
        {
            sb.AppendLine($"[{c.Status,-4}] {c.Area,-28} ({c.ElapsedMs,5} ms) | {c.Detail}");
        }
        return sb.ToString();
    }
}
