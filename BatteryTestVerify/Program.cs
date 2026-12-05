using System.Diagnostics;
using System.Runtime.InteropServices;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.Core.Models;

namespace BatteryTestVerify;

public class MockLocalization : ILocalizationService
{
    public string Get(string key) => key;
    public void SetLanguage(string languageCode) { }
    public void SetLanguageWithoutNotify(string languageCode) { }
    public string CurrentLanguage => "en";
    
    public event Action? LanguageChanged;
    public event Action<string>? LanguageChangedWithCode;
}

class Program
{
    static async Task Main(string[] args)
    {
        Console.WriteLine("=== Battery Test Service Verification ===");
        
        try
        {
            var localization = new MockLocalization();
            var service = new BatteryTestService(localization);

            Console.WriteLine("[1] Testing DetectInstalledApps...");
            var apps = service.DetectInstalledApps();
            Console.WriteLine($"   Browsers: {string.Join(", ", apps.Browsers)}");
            Console.WriteLine($"   Office: {string.Join(", ", apps.OfficeApps)}");

            if (!apps.HasBrowser)
            {
                Console.WriteLine("[ERROR] No browsers detected! Test would be disabled.");
            }
            else
            {
                Console.WriteLine("[SUCCESS] Browsers detected.");
                
                Console.WriteLine("\n[2] Starting Stress Test (Browser Only)...");
                Console.WriteLine("    This should open a browser, scroll, wait, and close it.");
                Console.WriteLine("    Press ENTER to proceed...");
                Console.ReadLine();

                var config = new BatteryStressTestConfig(
                    false, // EnableCpuLoad
                    false, // EnableMemoryLoad
                    true,  // EnableBrowserTest
                    false, // EnableOfficeTest
                    false, // EnableYouTubeTest
                    0,     // CpuLoadPercent
                    5      // LogIntervalSeconds
                );

                var cts = new CancellationTokenSource();
                
                // Run in background for 30 seconds
                var task = service.StartStressTestAsync(config, progress => 
                {
                    Console.WriteLine($"   [PROGRESS] {progress.CurrentTask} | {progress.ElapsedTime:mm\\:ss} | {progress.DrainedPercent}% drained");
                }, cts.Token);

                Console.WriteLine("    Test running... Waiting 30 seconds...");
                await Task.Delay(30000);
                
                Console.WriteLine("    Stopping test...");
                cts.Cancel();
                
                try { await task; } catch (OperationCanceledException) { Console.WriteLine("    Test stopped."); }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"EXCEPTION: {ex.Message}");
            Console.WriteLine(ex.StackTrace);
        }

        Console.WriteLine("\nDone. Press ENTER to exit.");
        Console.ReadLine();
    }
}
