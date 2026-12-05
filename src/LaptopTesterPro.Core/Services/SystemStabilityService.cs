using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Analyzes Windows Event Logs to assess system stability.
/// Checks for BSODs, WHEA hardware errors, unexpected shutdowns, driver crashes, and app crashes.
/// </summary>
public class SystemStabilityService : ISystemStabilityService
{
    private const int DefaultDaysToScan = 30;

    public Task<StabilityReport> AnalyzeStabilityAsync(int daysToScan = DefaultDaysToScan, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.Run(() => AnalyzeStabilityCore(daysToScan), cancellationToken);
    }

    private static StabilityReport AnalyzeStabilityCore(int daysToScan)
    {
            var scanFrom = DateTime.Now.AddDays(-daysToScan);
            var events = new List<StabilityEvent>();

            int bsodCount = 0, wheaCount = 0, unexpectedShutdowns = 0,
                driverCrashes = 0, appCrashes = 0, diskErrors = 0;

            try
            {
                // === SYSTEM LOG ===
                // BSOD: Event ID 1001 (BugCheck) from "Microsoft-Windows-WER-SystemErrorReporting"
                bsodCount = QueryEventCount("System",
                    "*[System[Provider[@Name='Microsoft-Windows-WER-SystemErrorReporting'] and (EventID=1001)]]",
                    scanFrom, events, "BSOD", StabilityEventSeverity.Critical);

                // Unexpected Shutdown: Event ID 41 from "Microsoft-Windows-Kernel-Power"
                unexpectedShutdowns = QueryEventCount("System",
                    "*[System[Provider[@Name='Microsoft-Windows-Kernel-Power'] and (EventID=41)]]",
                    scanFrom, events, "Unexpected Shutdown", StabilityEventSeverity.Critical);

                // WHEA hardware errors: Event IDs 17-20 from "Microsoft-Windows-WHEA-Logger"
                wheaCount = QueryEventCount("System",
                    "*[System[Provider[@Name='Microsoft-Windows-WHEA-Logger'] and (EventID>=17 and EventID<=20)]]",
                    scanFrom, events, "WHEA Hardware Error", StabilityEventSeverity.Warning);

                // Service crash: Event ID 7034 (unexpected termination) or 7031 (crash and restart)
                driverCrashes = QueryEventCount("System",
                    "*[System[Provider[@Name='Service Control Manager'] and (EventID=7034 or EventID=7031)]]",
                    scanFrom, events, "Service Crash", StabilityEventSeverity.Warning);

                // Disk errors: Event ID 7, 11, 51, 52 (I/O errors, controller errors)
                diskErrors = QueryEventCount("System",
                    "*[System[Provider[@Name='Disk'] and (EventID=7 or EventID=11 or EventID=51 or EventID=52)]]",
                    scanFrom, events, "Disk Error", StabilityEventSeverity.Warning);

                // === APPLICATION LOG ===
                // Application crash: Event ID 1000 from "Application Error"
                appCrashes = QueryEventCount("Application",
                    "*[System[Provider[@Name='Application Error'] and (EventID=1000)]]",
                    scanFrom, events, "App Crash", StabilityEventSeverity.Info);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[SystemStabilityService] EventLog query failed: {ex.Message}");
            }

            // Calculate stability score (0-100)
            var score = CalculateStabilityScore(bsodCount, wheaCount, unexpectedShutdowns,
                driverCrashes, appCrashes, diskErrors, daysToScan);

            // Sort events by time (most recent first), limit to 20
            var recentEvents = events
                .OrderByDescending(e => e.TimeCreated)
                .Take(20)
                .ToList();

            return new StabilityReport(
                BsodCount: bsodCount,
                WheaErrorCount: wheaCount,
                UnexpectedShutdowns: unexpectedShutdowns,
                DriverCrashes: driverCrashes,
                AppCrashes: appCrashes,
                DiskErrors: diskErrors,
                StabilityScore: score,
                Verdict: GetVerdict(score),
                ScanFromDate: scanFrom,
                ScanDays: daysToScan,
                RecentEvents: recentEvents
            );
    }

    private static int QueryEventCount(string logName, string xPathQuery, DateTime scanFrom,
        List<StabilityEvent> events, string category, StabilityEventSeverity severity)
    {
        int count = 0;
        try
        {
            var query = new EventLogQuery(logName, PathType.LogName, xPathQuery);
            using var reader = new EventLogReader(query);

            EventRecord? record;
            while ((record = reader.ReadEvent()) != null)
            {
                using (record)
                {
                    if (record.TimeCreated == null || record.TimeCreated < scanFrom) continue;

                    count++;
                    // Keep first 5 of each category for details
                    if (events.Count(e => e.Category == category) < 5)
                    {
                        var description = "";
                        try { description = record.FormatDescription() ?? ""; }
                        catch { /* Some events can't format */ }

                        // Truncate to first 200 chars
                        if (description.Length > 200)
                            description = description[..200] + "...";

                        events.Add(new StabilityEvent(
                            Category: category,
                            EventId: (int)record.Id,
                            Source: record.ProviderName ?? "Unknown",
                            TimeCreated: record.TimeCreated.Value,
                            Description: description,
                            Severity: severity
                        ));
                    }
                }
            }
        }
        catch (EventLogNotFoundException) { /* Log doesn't exist */ }
        catch (UnauthorizedAccessException) { /* Need admin */ }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[SystemStabilityService] Query {category} failed: {ex.Message}");
        }
        return count;
    }

    private static int CalculateStabilityScore(int bsod, int whea, int shutdowns,
        int driverCrashes, int appCrashes, int diskErrors, int days)
    {
        int score = 100;

        // BSOD: -20 each (max -60)
        score -= Math.Min(bsod * 20, 60);

        // Unexpected shutdowns: -15 each (max -45)
        score -= Math.Min(shutdowns * 15, 45);

        // WHEA errors: -5 each (max -30)
        score -= Math.Min(whea * 5, 30);

        // Disk errors: -10 each (max -30)
        score -= Math.Min(diskErrors * 10, 30);

        // Driver/service crashes: -3 each (max -15)
        score -= Math.Min(driverCrashes * 3, 15);

        // App crashes: -1 each (max -10)
        score -= Math.Min(appCrashes * 1, 10);

        return Math.Max(0, score);
    }

    private static string GetVerdict(int score) => score switch
    {
        >= 95 => "Excellent",
        >= 80 => "Good",
        >= 60 => "Fair",
        >= 40 => "Poor",
        _ => "Critical"
    };
}

// ==================== RECORDS ====================

public record StabilityReport(
    int BsodCount,
    int WheaErrorCount,
    int UnexpectedShutdowns,
    int DriverCrashes,
    int AppCrashes,
    int DiskErrors,
    int StabilityScore,
    string Verdict,
    DateTime ScanFromDate,
    int ScanDays,
    List<StabilityEvent> RecentEvents
);

public record StabilityEvent(
    string Category,
    int EventId,
    string Source,
    DateTime TimeCreated,
    string Description,
    StabilityEventSeverity Severity
);

public enum StabilityEventSeverity
{
    Info,
    Warning,
    Critical
}
