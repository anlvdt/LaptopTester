using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Handles workload simulation for battery stress tests.
/// Extracted from BatteryTestService to follow Single Responsibility Principle.
/// Inspired by: https://github.com/duyluandethuong/laptop_battery_test (Duy Luân)
/// </summary>
public class WorkloadSimulationService : IWorkloadSimulationService, IDisposable
{
    public WorkloadSimulationService() { }

    /// <summary>
    /// Get browser URL list for battery stress workload simulation.
    /// Source: https://github.com/duyluandethuong/laptop_battery_test
    /// </summary>
    private static string[] GetBrowserUrls() =>
        new[]
        {
            "https://www.engadget.com/the-7-best-white-elephant-gifts-that-are-worth-stealing-150516076.html",
            "https://www.engadget.com/transportation/evs/tesla-is-recalling-almost-700000-vehicles-over-a-tire-pressure-monitor-issue-223639361.html",
            "https://www.engadget.com/entertainment/tv-movies/james-bond-the-movie-franchise-not-the-spy-may-be-in-deep-jeopardy-211608094.html",
            "https://www.engadget.com/cybersecurity/the-us-consumer-financial-protection-bureau-sues-zelle-and-four-of-its-partner-banks-175714692.html",
            "https://www.engadget.com/apps/flipboard-just-launched-surf-which-is-sort-of-like-an-rss-feed-for-the-open-social-web-184015833.html",
        };
    // ==================== P/Invoke for user interaction simulation ====================
    [DllImport("user32.dll")]
    private static extern bool SetCursorPos(int x, int y);

    [DllImport("user32.dll")]
    private static extern void mouse_event(uint dwFlags, int dx, int dy, int dwData, IntPtr dwExtraInfo);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern IntPtr SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int nIndex);

    [DllImport("user32.dll")]
    private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

    private const uint WM_CLOSE = 0x0010;
    private const uint MOUSEEVENTF_WHEEL = 0x0800;
    private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
    private const uint MOUSEEVENTF_LEFTUP = 0x0004;
    private const byte VK_MENU = 0x12;
    private const byte VK_F4 = 0x73;
    private const uint KEYEVENTF_KEYUP = 0x0002;

    // Process tracking
    private readonly List<Process> _launchedProcesses = new();
    private readonly object _processLock = new();
    
    // Workload logging — visible to monitoring loop for system status
    public ConcurrentQueue<string> WorkloadMessages { get; } = new();

    // ==================== Mouse/Scroll Simulation ====================

    private static void SimulateScroll(int dwData)
    {
        mouse_event(MOUSEEVENTF_WHEEL, 0, 0, dwData, IntPtr.Zero);
    }

    private static void SimulateMouseMoveToCenter()
    {
        var screenW = GetSystemMetrics(0);
        var screenH = GetSystemMetrics(1);
        SetCursorPos(screenW / 2, screenH / 2);
        mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, IntPtr.Zero);
        mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, IntPtr.Zero);
    }

    /// <summary>
    /// Simulate realistic browsing behavior: move mouse to center, scroll down, wait, scroll up, wait.
    /// Mirrors pyautogui scroll pattern from Duy Luân's browser_test.py.
    /// </summary>
    public static async Task SimulateBrowsingBehaviorAsync(CancellationToken ct)
    {
        SimulateMouseMoveToCenter();
        await Task.Delay(500, ct);

        for (int i = 0; i < 10 && !ct.IsCancellationRequested; i++)
        {
            SimulateScroll(-150);
            await Task.Delay(200, ct);
        }

        await Task.Delay(10000, ct);

        for (int i = 0; i < 10 && !ct.IsCancellationRequested; i++)
        {
            SimulateScroll(150);
            await Task.Delay(200, ct);
        }

        await Task.Delay(10000, ct);

        for (int i = 0; i < 10 && !ct.IsCancellationRequested; i++)
        {
            SimulateScroll(-150);
            await Task.Delay(200, ct);
        }
    }

    // ==================== Process Management ====================

    public Process? StartTrackedProcess(ProcessStartInfo psi)
    {
        try
        {
            var proc = Process.Start(psi);
            if (proc != null)
            {
                lock (_processLock)
                {
                    for (int i = _launchedProcesses.Count - 1; i >= 0; i--)
                    {
                        var existing = _launchedProcesses[i];
                        try
                        {
                            if (existing.HasExited)
                            {
                                _launchedProcesses.RemoveAt(i);
                                existing.Dispose();
                            }
                        }
                        catch { /* keep if query failed */ }
                    }
                    _launchedProcesses.Add(proc);
                }
            }
            return proc;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[WorkloadSimulationService] StartTrackedProcess failed: {ex.Message}");
            return null;
        }
    }

    public Process? StartProcess(string urlOrFile)
    {
        return StartTrackedProcess(new ProcessStartInfo
        {
            FileName = urlOrFile,
            UseShellExecute = true
        });
    }

    public void CloseProcessWindow(Process? process)
    {
        if (process == null) return;
        try
        {
            if (process.HasExited)
            {
                RemoveAndDisposeTrackedProcess(process);
                return;
            }

            process.Refresh();
            if (process.MainWindowHandle != IntPtr.Zero)
            {
                PostMessage(process.MainWindowHandle, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                WorkloadMessages.Enqueue($"[Close] Sent WM_CLOSE to PID {process.Id}");
            }
            else if (!process.CloseMainWindow())
            {
                if (!process.WaitForExit(250) && !process.HasExited)
                {
                    try { process.Kill(); }
                    catch (Exception ex) { Debug.WriteLine($"[WorkloadSimulationService] Kill process failed: {ex.Message}"); }
                }
            }

            if (process.HasExited)
            {
                RemoveAndDisposeTrackedProcess(process);
            }
        }
        catch (Exception ex) { Debug.WriteLine($"[WorkloadSimulationService] CloseProcessWindow failed: {ex.Message}"); }
    }

    private void RemoveAndDisposeTrackedProcess(Process process)
    {
        lock (_processLock)
        {
            _launchedProcesses.Remove(process);
        }
        try { process.Dispose(); } catch { /* ignore */ }
    }

    public void FocusProcessWindow(Process? process)
    {
        if (process == null) return;
        try
        {
            process.Refresh();
            if (process.MainWindowHandle != IntPtr.Zero)
            {
                SetForegroundWindow(process.MainWindowHandle);
            }
        }
        catch (Exception ex) { Debug.WriteLine($"[WorkloadSimulationService] FocusProcessWindow failed: {ex.Message}"); }
    }

    public void CloseAllLaunchedApps()
    {
        List<Process> snapshot;
        lock (_processLock)
        {
            snapshot = new List<Process>(_launchedProcesses);
            _launchedProcesses.Clear();
        }

        foreach (var proc in snapshot)
        {
            try
            {
                if (!proc.HasExited)
                {
                    proc.CloseMainWindow();
                    if (!proc.WaitForExit(1000))
                    {
                        proc.Kill();
                    }
                }
            }
            catch (Exception ex) { Debug.WriteLine($"[WorkloadSimulationService] Close launched app failed: {ex.Message}"); }
            finally
            {
                try { proc.Dispose(); } catch { /* ignore */ }
            }
        }
    }

    public void Dispose()
    {
        CloseAllLaunchedApps();
        GC.SuppressFinalize(this);
    }

    // ==================== Workload Loops ====================

    public async Task RunSequentialWorkloadLoopAsync(BatteryStressTestConfig config, Func<bool> isRunning, CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested && isRunning())
            {
                if (config.EnableBrowserTest)
                {
                    WorkloadMessages.Enqueue("[Workload] Starting Browser cycle...");
                    await RunBrowserWorkloadLoopAsync(ct, isRunning, singleCycle: true);
                }

                if (ct.IsCancellationRequested || !isRunning()) break;

                if (config.EnableOfficeTest)
                {
                    WorkloadMessages.Enqueue("[Workload] Starting Office cycle...");
                    await RunOfficeWorkloadLoopAsync(ct, isRunning, singleCycle: true);
                }

                if (ct.IsCancellationRequested || !isRunning()) break;

                if (config.EnableYouTubeTest)
                {
                    WorkloadMessages.Enqueue("[Workload] Starting YouTube cycle...");
                    await RunYouTubeWorkloadLoopAsync(ct, isRunning, singleCycle: true);
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            WorkloadMessages.Enqueue($"[Workload] Sequential loop error: {ex.Message}");
        }
    }

    public async Task RunBrowserWorkloadLoopAsync(CancellationToken ct, Func<bool> isRunning, bool singleCycle = false)
    {
        if (ct.IsCancellationRequested) return;

        WorkloadMessages.Enqueue("[Browser] Starting browser workload...");

        var urls = GetBrowserUrls();

        try
        {
            while (!ct.IsCancellationRequested && isRunning())
            {
                foreach (var url in urls)
                {
                    if (ct.IsCancellationRequested || !isRunning()) break;

                    WorkloadMessages.Enqueue($"[Browser] Opening: {url}");
                    var proc = StartProcess(url);
                    try
                    {
                        await Task.Delay(2000, ct);

                        FocusProcessWindow(proc);
                        await Task.Delay(500, ct);

                        await SimulateBrowsingBehaviorAsync(ct);
                    }
                    finally
                    {
                        CloseProcessWindow(proc);
                    }

                    await Task.Delay(2000, ct);
                }

                await Task.Delay(3000, ct);

                if (singleCycle) break;
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            WorkloadMessages.Enqueue($"[Browser] Error: {ex.Message}");
        }
    }

    public async Task RunOfficeWorkloadLoopAsync(CancellationToken ct, Func<bool> isRunning, bool singleCycle = false)
    {
        if (ct.IsCancellationRequested) return;

        WorkloadMessages.Enqueue("[Office] Starting office workload...");

        var assetsDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "TestFiles", "Office");
        var bundledFiles = new[]
        {
            Path.Combine(assetsDir, "word_test_1.docx"),
            Path.Combine(assetsDir, "word_test_2.docx"),
            Path.Combine(assetsDir, "word_test_3.docx"),
            Path.Combine(assetsDir, "excel_test_1.xlsx"),
        };

        var filesToOpen = new List<string>();
        foreach (var f in bundledFiles)
        {
            if (File.Exists(f))
                filesToOpen.Add(f);
        }

        var tempFiles = new List<string>();

        if (filesToOpen.Count == 0)
        {
            WorkloadMessages.Enqueue("[Office] Bundled test files not found. Using generated temp files.");
            // No DetectInstalledApps dependency — just generate temp files
            var tf = Path.Combine(Path.GetTempPath(), $"laptoptester_Word_{DateTime.Now.Ticks}.rtf");
            await File.WriteAllTextAsync(tf, GenerateRtfContent(), ct);
            filesToOpen.Add(tf); tempFiles.Add(tf);

            var tf2 = Path.Combine(Path.GetTempPath(), $"laptoptester_Excel_{DateTime.Now.Ticks}.csv");
            await File.WriteAllTextAsync(tf2, GenerateCsvContent(), ct);
            filesToOpen.Add(tf2); tempFiles.Add(tf2);
        }
        else
        {
            WorkloadMessages.Enqueue($"[Office] Found {filesToOpen.Count} bundled test files.");
        }

        try
        {
            while (!ct.IsCancellationRequested && isRunning())
            {
                foreach (var filePath in filesToOpen)
                {
                    if (ct.IsCancellationRequested || !isRunning()) break;

                    WorkloadMessages.Enqueue($"[Office] Opening: {Path.GetFileName(filePath)}");
                    var proc = StartProcess(filePath);
                    try
                    {
                        await Task.Delay(2000, ct);

                        FocusProcessWindow(proc);
                        await Task.Delay(500, ct);
                        await SimulateBrowsingBehaviorAsync(ct);
                    }
                    finally
                    {
                        CloseProcessWindow(proc);
                    }

                    if (!ct.IsCancellationRequested)
                    {
                        await Task.Delay(2000, ct);

                        try
                        {
                            if (proc != null && !proc.HasExited)
                            {
                                proc.Refresh();
                                if (proc.MainWindowHandle != IntPtr.Zero &&
                                    GetForegroundWindow() == proc.MainWindowHandle)
                                {
                                    keybd_event(0x4E, 0, 0, UIntPtr.Zero); // 'N' key for "Don't Save"
                                    keybd_event(0x4E, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
                                    await Task.Delay(1000, ct);
                                }
                            }
                        }
                        catch (Exception ex) { Debug.WriteLine($"[WorkloadSimulationService] Office Don't-Save keybd failed: {ex.Message}"); }
                    }
                }

                await Task.Delay(2000, ct);

                if (singleCycle) break;
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            WorkloadMessages.Enqueue($"[Office] Error: {ex.Message}");
        }
        finally
        {
            foreach (var f in tempFiles)
            {
                try { File.Delete(f); }
                catch (Exception ex) { Debug.WriteLine($"[WorkloadSimulationService] Temp file delete failed: {ex.Message}"); }
            }
        }
    }

    public async Task RunYouTubeWorkloadLoopAsync(CancellationToken ct, Func<bool> isRunning, bool singleCycle = false)
    {
        if (ct.IsCancellationRequested) return;

        WorkloadMessages.Enqueue("[YouTube] Starting YouTube workload...");

        var videos = new[]
        {
            "https://www.youtube.com/watch?v=dQw4w9WgXcQ",
            "https://www.youtube.com/watch?v=jNQXAC9IVRw",
            "https://www.youtube.com/watch?v=9bZkp7q19f0",
            "https://www.youtube.com/watch?v=kJQP7kiw5Fk",
        };

        int videoIndex = 0;

        try
        {
            while (!ct.IsCancellationRequested && isRunning())
            {
                var url = videos[videoIndex % videos.Length];
                videoIndex++;

                WorkloadMessages.Enqueue($"[YouTube] Watching: {url}");
                var proc = StartProcess(url);
                try
                {
                    for (int i = 0; i < 120; i++)
                    {
                        if (ct.IsCancellationRequested || !isRunning()) break;

                        if (i % 12 == 0) SimulateMouseMoveToCenter();

                        await Task.Delay(10000, ct);
                    }
                }
                finally
                {
                    CloseProcessWindow(proc);
                }

                await Task.Delay(3000, ct);

                if (singleCycle && videoIndex >= 2) break;
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            WorkloadMessages.Enqueue($"[YouTube] Error: {ex.Message}");
        }
    }

    // ==================== Public Workload API (IBatteryTestService delegation) ====================

    public async Task RunBrowserWorkloadAsync(InstalledAppsInfo apps, CancellationToken ct = default)
    {
        if (!apps.HasBrowser)
        {
            WorkloadMessages.Enqueue("[Browser] No browser detected. Simulating scroll work.");
            await SimulateScrollWorkAsync(ct);
            return;
        }

        await RunBrowserWorkloadLoopAsync(ct, () => true, singleCycle: true);
    }

    public async Task RunOfficeWorkloadAsync(InstalledAppsInfo apps, CancellationToken ct = default)
    {
        if (!apps.HasOffice)
        {
            WorkloadMessages.Enqueue("[Office] No Office apps detected. Simulating CPU work.");
            await SimulateOfficeWorkAsync(ct);
            return;
        }

        await RunOfficeWorkloadLoopAsync(ct, () => true, singleCycle: true);
    }

    public async Task RunYouTubeWorkloadAsync(int durationMinutes, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        if (durationMinutes <= 0) return;

        try
        {
            StartTrackedProcess(new ProcessStartInfo
            {
                FileName = "https://www.youtube.com/watch?v=dQw4w9WgXcQ",
                UseShellExecute = true
            });
        }
        catch (Exception ex) { Debug.WriteLine($"[WorkloadSimulationService] YouTube process start failed: {ex.Message}"); }

        var endTime = DateTime.Now.AddMinutes(durationMinutes);
        while (DateTime.Now < endTime && !ct.IsCancellationRequested)
        {
            var result = 0.0;
            for (int i = 0; i < 100000; i++)
            {
                result += Math.Sin(i) * Math.Cos(i);
            }

            await Task.Delay(5000, ct);
        }
    }

    // ==================== Content Generators ====================

    public async Task SimulateOfficeWorkAsync(CancellationToken ct)
    {
        var text = GenerateSampleText();
        for (int i = 0; i < 5 && !ct.IsCancellationRequested; i++)
        {
            var words = text.Split(' ');
            Array.Sort(words);
            text = string.Join(" ", words.Reverse());
            await Task.Delay(500, ct);
        }
    }

    public async Task SimulateScrollWorkAsync(CancellationToken ct)
    {
        for (int scroll = 0; scroll < 10 && !ct.IsCancellationRequested; scroll++)
        {
            var buffer = new byte[1024 * 1024];
            new Random().NextBytes(buffer);
            await Task.Delay(200, ct);
        }
    }

    private string GenerateSampleText()
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < 100; i++)
        {
            sb.AppendLine("LaptopTester Pro Battery Test Data - Simulating User Workload...");
            sb.AppendLine("The quick brown fox jumps over the lazy dog. 1234567890");
            sb.AppendLine("Lorem ipsum dolor sit amet, consectetur adipiscing elit.");
        }
        return sb.ToString();
    }

    private string GenerateRtfContent()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine(@"{\rtf1\ansi\deff0");
        sb.AppendLine(@"{\fonttbl{\f0 Calibri;}}");
        sb.AppendLine(@"\f0\fs24");
        sb.AppendLine(@"\b LaptopTester Pro - Battery Stress Test Document\b0\par");
        sb.AppendLine(@"\par");
        for (int i = 0; i < 50; i++)
        {
            sb.AppendLine($@"Paragraph {i + 1}: The quick brown fox jumps over the lazy dog. Lorem ipsum dolor sit amet, consectetur adipiscing elit. Sed do eiusmod tempor incididunt ut labore et dolore magna aliqua.\par");
        }
        sb.AppendLine("}");
        return sb.ToString();
    }

    private string GenerateCsvContent()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("ID,Timestamp,CPU Load,Memory Used,Battery %,Wattage,Temperature");
        var rng = new Random();
        for (int i = 0; i < 200; i++)
        {
            var ts = DateTime.Now.AddSeconds(-i * 5).ToString("yyyy-MM-dd HH:mm:ss");
            sb.AppendLine($"{i + 1},{ts},{rng.Next(20, 100)},{rng.Next(30, 90)},{rng.Next(20, 100)},{rng.NextDouble() * 30 + 5:F1},{rng.Next(40, 85)}");
        }
        return sb.ToString();
    }
}
