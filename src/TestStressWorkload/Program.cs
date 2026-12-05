using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using LaptopTesterPro.Core.Services;

Console.WriteLine("=== Stress Test Workload Debug ===\n");

// 1. Test DetectInstalledApps
Console.WriteLine("--- DetectInstalledApps ---");
var loc = new LocalizationService();
var svc = new BatteryTestService(loc);
var apps = svc.DetectInstalledApps();
Console.WriteLine($"HasBrowser: {apps.HasBrowser}");
Console.WriteLine($"Browsers: [{string.Join(", ", apps.Browsers)}]");
Console.WriteLine($"HasOffice: {apps.HasOffice}");
Console.WriteLine($"OfficeApps: [{string.Join(", ", apps.OfficeApps)}]");

// 2. Test FindBrowserExe (via registry directly)
Console.WriteLine("\n--- FindBrowserExe (registry check) ---");
string? FindBrowserExe()
{
    var candidates = new[] { "msedge.exe", "chrome.exe", "firefox.exe" };
    foreach (var exeName in candidates)
    {
        try
        {
            const string keyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths";
            using var key = Registry.LocalMachine.OpenSubKey(Path.Combine(keyPath, exeName));
            var path = key?.GetValue(null)?.ToString();
            Console.WriteLine($"  {exeName}: registry={path ?? "NULL"}, exists={(!string.IsNullOrEmpty(path) && File.Exists(path))}");
            if (!string.IsNullOrEmpty(path) && File.Exists(path)) return path;
        }
        catch (Exception ex) { Console.WriteLine($"  {exeName}: ERROR {ex.Message}"); }
    }
    return null;
}
var browserExe = FindBrowserExe();
Console.WriteLine($"Selected browser: {browserExe ?? "NULL"}");

// 3. Test launching browser
if (browserExe != null)
{
    Console.WriteLine("\n--- Launch Browser Test ---");
    var tempProfile = Path.Combine(Path.GetTempPath(), $"laptoptester_test_{Environment.ProcessId}");
    Directory.CreateDirectory(tempProfile);
    Console.WriteLine($"Temp profile: {tempProfile}");
    
    var url = "https://www.google.com";
    var browserArgs = $"--user-data-dir=\"{tempProfile}\" --no-first-run --no-default-browser-check --new-window \"{url}\"";
    Console.WriteLine($"Args: {browserArgs}");
    
    try
    {
        var psi = new ProcessStartInfo
        {
            FileName = browserExe,
            Arguments = browserArgs,
            UseShellExecute = false
        };
        Console.WriteLine("Starting browser...");
        var proc = Process.Start(psi);
        if (proc != null)
        {
            Console.WriteLine($"SUCCESS: Browser launched, PID={proc.Id}");
            Console.WriteLine("Waiting 5 seconds...");
            Thread.Sleep(5000);
            
            // Check if still running
            proc.Refresh();
            Console.WriteLine($"Still running: {!proc.HasExited}");
            
            // Kill it
            try
            {
                var kill = new ProcessStartInfo
                {
                    FileName = "taskkill",
                    Arguments = $"/PID {proc.Id} /T /F",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                Process.Start(kill)?.WaitForExit(3000);
                Console.WriteLine("Browser killed OK");
            }
            catch (Exception ex) { Console.WriteLine($"Kill error: {ex.Message}"); }
        }
        else
        {
            Console.WriteLine("FAILED: Process.Start returned null");
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"FAILED: {ex.GetType().Name}: {ex.Message}");
    }
    
    // Cleanup
    try { Directory.Delete(tempProfile, true); } catch { }
}

// 4. Test Office detection
Console.WriteLine("\n--- Office App Paths ---");
foreach (var exe in new[] { "WINWORD.EXE", "EXCEL.EXE", "POWERPNT.EXE" })
{
    try
    {
        const string keyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths";
        using var key = Registry.LocalMachine.OpenSubKey(Path.Combine(keyPath, exe));
        var path = key?.GetValue(null)?.ToString();
        Console.WriteLine($"  {exe}: {path ?? "NOT FOUND"} (exists={(!string.IsNullOrEmpty(path) && File.Exists(path))})");
    }
    catch (Exception ex) { Console.WriteLine($"  {exe}: ERROR {ex.Message}"); }
}

// 5. Test AC power
Console.WriteLine("\n--- Power Status ---");
Console.WriteLine($"IsOnAcPower: {svc.IsOnAcPower()}");

// 6. Test BatteryStressTestConfig creation
Console.WriteLine("\n--- Config Test ---");
var config = new BatteryStressTestConfig(true, true, apps.HasBrowser, apps.HasOffice, apps.HasBrowser, 50, 5);
Console.WriteLine($"Config: CPU={config.EnableCpuLoad}, Mem={config.EnableMemoryLoad}, Browser={config.EnableBrowserTest}, Office={config.EnableOfficeTest}, YouTube={config.EnableYouTubeTest}");

Console.WriteLine("\n=== ALL TESTS COMPLETE ===");
