using LaptopTesterPro.Core.Models;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// PR1 Shop Checkout orchestrator — score heuristic + risk bullets from existing modules.
/// Weights (spec §7): Driver 0.25, Startup 0.15, Battery 0.25, AntiFake 0.25, Hardware 0.10.
/// </summary>
public class ShopCheckoutService : IShopCheckoutService
{
    public const double WeightDriver = 0.25;
    public const double WeightStartup = 0.15;
    public const double WeightBattery = 0.25;
    public const double WeightAntiFake = 0.25;
    public const double WeightHardware = 0.10;

    private readonly IHardwareService _hardware;
    private readonly IAntiFakeService _antiFake;
    private readonly IDriverHealthService _drivers;
    private readonly IStartupAuditService _startup;

    public ShopCheckoutService(
        IHardwareService hardware,
        IAntiFakeService antiFake,
        IDriverHealthService drivers,
        IStartupAuditService startup)
    {
        _hardware = hardware ?? throw new ArgumentNullException(nameof(hardware));
        _antiFake = antiFake ?? throw new ArgumentNullException(nameof(antiFake));
        _drivers = drivers ?? throw new ArgumentNullException(nameof(drivers));
        _startup = startup ?? throw new ArgumentNullException(nameof(startup));
    }

    public async Task<ShopCheckoutSession> RunAsync(
        ShopCheckoutRequest request,
        IProgress<ShopCheckoutProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        request ??= new ShopCheckoutRequest();
        var started = DateTime.UtcNow;
        var sessionId = Guid.NewGuid().ToString("N")[..12];
        var errors = new List<string>();

        HardwareReport? hardware = null;
        AntiFakeReport? antiFake = null;
        DriverHealthReport? drivers = null;
        StartupAuditReport? startup = null;
        BatteryInfo? battery = null;
        var modulesCompleted = 0;

        try
        {
            // 1) Hardware
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report(new ShopCheckoutProgress("hardware", "Scanning hardware…", 5));
            try
            {
                hardware = await _hardware.GetFullReportAsync().ConfigureAwait(false);
                battery = hardware.Battery;
                modulesCompleted++;
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                errors.Add($"hardware: {ex.Message}");
                System.Diagnostics.Debug.WriteLine($"[ShopCheckout] hardware: {ex.Message}");
            }

            // 2–4) Anti-fake + driver/startup checks in parallel.
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report(new ShopCheckoutProgress(
                "parallel",
                "Anti-fake, drivers, startup…",
                30));

            Task<AntiFakeReport?> antiFakeTask = Task.FromResult<AntiFakeReport?>(null);
            if (hardware != null)
            {
                var hwSnapshot = hardware;
                antiFakeTask = Task.Run(async () =>
                {
                    try
                    {
                        return await _antiFake.ScanForSpoofingAsync(hwSnapshot).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex)
                    {
                        lock (errors) errors.Add($"antifake: {ex.Message}");
                        System.Diagnostics.Debug.WriteLine($"[ShopCheckout] antifake: {ex.Message}");
                        return null;
                    }
                }, cancellationToken);
            }
            else if (hardware == null)
            {
                errors.Add("antifake: skipped (no hardware report)");
            }

            var driversTask = Task.Run(async () =>
            {
                try
                {
                    var report = await _drivers.AnalyzeAsync(cancellationToken).ConfigureAwait(false);
                    if (!string.IsNullOrEmpty(report.Error))
                        lock (errors) errors.Add($"drivers: {report.Error}");
                    return report;
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    lock (errors) errors.Add($"drivers: {ex.Message}");
                    System.Diagnostics.Debug.WriteLine($"[ShopCheckout] drivers: {ex.Message}");
                    return null;
                }
            }, cancellationToken);

            var startupTask = Task.Run(async () =>
            {
                try
                {
                    var report = await _startup.AnalyzeAsync(cancellationToken).ConfigureAwait(false);
                    if (!string.IsNullOrEmpty(report.Error))
                        lock (errors) errors.Add($"startup: {report.Error}");
                    return report;
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    lock (errors) errors.Add($"startup: {ex.Message}");
                    System.Diagnostics.Debug.WriteLine($"[ShopCheckout] startup: {ex.Message}");
                    return null;
                }
            }, cancellationToken);

            // Battery refresh only if missing from hardware report (also parallel with modules)
            Task<BatteryInfo?> batteryTask = Task.FromResult(battery);
            if (battery == null)
            {
                batteryTask = Task.Run(async () =>
                {
                    try
                    {
                        return await _hardware.GetBatteryInfoAsync().ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex)
                    {
                        lock (errors) errors.Add($"battery: {ex.Message}");
                        System.Diagnostics.Debug.WriteLine($"[ShopCheckout] battery: {ex.Message}");
                        return null;
                    }
                }, cancellationToken);
            }

            try
            {
                await Task.WhenAll(antiFakeTask, driversTask, startupTask, batteryTask).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { throw; }

            antiFake = await antiFakeTask.ConfigureAwait(false);
            if (antiFake != null) modulesCompleted++;

            drivers = await driversTask.ConfigureAwait(false);
            if (drivers != null) modulesCompleted++;

            startup = await startupTask.ConfigureAwait(false);
            if (startup != null) modulesCompleted++;

            battery = await batteryTask.ConfigureAwait(false);
            if (battery != null) modulesCompleted++;
        }
        catch (OperationCanceledException)
        {
            // Spec: keep partial results for Verdict if ≥1 module done.
            if (modulesCompleted == 0)
                throw;

            errors.Add("suite: cancelled (partial results)");
            return BuildSession(
                sessionId, started, request, hardware, antiFake, drivers, startup, battery, errors,
                progress, isPartial: true);
        }

        return BuildSession(
            sessionId, started, request, hardware, antiFake, drivers, startup, battery, errors,
            progress, isPartial: false);
    }

    private static ShopCheckoutSession BuildSession(
        string sessionId,
        DateTime started,
        ShopCheckoutRequest request,
        HardwareReport? hardware,
        AntiFakeReport? antiFake,
        DriverHealthReport? drivers,
        StartupAuditReport? startup,
        BatteryInfo? battery,
        List<string> errors,
        IProgress<ShopCheckoutProgress>? progress,
        bool isPartial)
    {
        progress?.Report(new ShopCheckoutProgress("score", "Computing verdict…", isPartial ? 90 : 95));

        // Exclude failed modules (Error != null) rather than injecting HealthScore = 0
        int? driverScore = drivers is { Error: null } ? drivers.HealthScore : null;
        int? startupScore = startup is { Error: null } ? startup.HealthScore : null;

        var overall = CalculateOverallScore(
            ScoreHardware(hardware),
            ScoreAntiFake(antiFake),
            driverScore,
            startupScore,
            ScoreBatteryPercent(battery));

        var band = GetVerdictBand(overall, antiFake);
        var bullets = BuildRiskBullets(drivers, startup, antiFake, battery, maxBullets: 5);

        progress?.Report(new ShopCheckoutProgress("done", isPartial ? "Partial complete" : "Complete", 100));

        return new ShopCheckoutSession(
            SessionId: sessionId,
            StartedAt: started,
            CompletedAt: DateTime.UtcNow,
            Mode: request.Mode,
            Note: request.Note,
            Drivers: drivers,
            Startup: startup,
            AntiFake: antiFake,
            Battery: battery,
            Hardware: hardware,
            OverallScore: overall,
            VerdictBand: band,
            VerdictBrushKey: GetVerdictBrushKey(band),
            RiskBullets: bullets,
            ModuleErrors: errors
        );
    }

    // ─── Pure scoring (unit-tested) ─────────────────────────────────────────

    /// <summary>
    /// Weighted composite 0–100. Missing or failed-to-load modules are excluded
    /// and remaining weights are renormalized — never invent a fake 70.
    /// </summary>
    internal static int CalculateOverallScore(
        int? hardwareScore,
        int? antiFakeScore,
        int? driverScore,
        int? startupScore,
        int? batteryPercent)
    {
        var parts = new List<(int Score, double Weight)>(5);
        if (hardwareScore is int hw)
            parts.Add((Math.Clamp(hw, 0, 100), WeightHardware));
        if (antiFakeScore is int af)
            parts.Add((Math.Clamp(af, 0, 100), WeightAntiFake));
        if (driverScore is int drv)
            parts.Add((Math.Clamp(drv, 0, 100), WeightDriver));
        if (startupScore is int st)
            parts.Add((Math.Clamp(st, 0, 100), WeightStartup));
        if (batteryPercent is >= 0 and int bat)
            parts.Add((Math.Clamp(bat, 0, 100), WeightBattery));

        if (parts.Count == 0)
            return 0;

        var weightSum = parts.Sum(p => p.Weight);
        var raw = parts.Sum(p => p.Score * p.Weight) / weightSum;
        return Math.Clamp((int)Math.Round(raw), 0, 100);
    }

    /// <summary>
    /// Map battery health to score input. Missing battery or unknown health (-1) → null (neutral 70).
    /// Cap above 100 (EEPROM quirks) so they don't inflate the checkout score.
    /// </summary>
    internal static int? ScoreBatteryPercent(BatteryInfo? battery)
    {
        if (battery == null) return null;
        if (battery.HealthPercent < 0) return null; // unknown — never invent
        return (int)Math.Round(Math.Min(battery.HealthPercent, 100));
    }

    internal static int? ScoreHardware(HardwareReport? report)
    {
        if (report == null) return null;
        var ok = report.Cpu != null
                 && !string.IsNullOrWhiteSpace(report.Cpu.Name)
                 && report.Ram != null
                 && report.Ram.TotalCapacity > 0
                 && report.Gpus is { Count: > 0 };
        return ok ? 100 : 70;
    }

    internal static int? ScoreAntiFake(AntiFakeReport? report)
    {
        if (report == null) return null;
        return report.OverallRisk switch
        {
            SpoofingRisk.None => 100,
            SpoofingRisk.Low => 85,
            SpoofingRisk.Medium => 60,
            SpoofingRisk.High => 35,
            SpoofingRisk.Critical => 10,
            _ => null
        };
    }

    internal static string GetVerdictBand(int score, AntiFakeReport? antiFake = null)
    {
        // A weighted average must never hide a high-confidence authenticity risk.
        // Keep the numeric score for transparency, but make the safety verdict
        // reflect the critical module outcome shown in the exported report.
        if (antiFake?.OverallRisk >= SpoofingRisk.High)
            return "Critical";

        return VerdictBands.GetBand(score);
    }

    internal static string GetVerdictBrushKey(string band) => VerdictBands.GetBrushKey(band);

    internal static IReadOnlyList<string> BuildRiskBullets(
        DriverHealthReport? drivers,
        StartupAuditReport? startup,
        AntiFakeReport? antiFake,
        BatteryInfo? battery,
        int maxBullets = 5)
    {
        var bullets = new List<string>();

        if (drivers != null && drivers.ProblemDeviceCount > 0)
        {
            var top = drivers.ProblemDevices.Take(2);
            foreach (var d in top)
            {
                bullets.Add($"Driver: {d.Name} (code {d.ConfigManagerErrorCode}) — {d.ErrorDescription}");
                if (bullets.Count >= maxBullets) return bullets;
            }
            if (drivers.ProblemDeviceCount > 2)
                bullets.Add($"Driver: +{drivers.ProblemDeviceCount - 2} more problem device(s)");
        }

        if (startup != null && startup.MediumRiskCount > 0)
        {
            var med = startup.Items
                .Where(i => i.RiskHint == StartupRiskHint.Medium)
                .Take(2);
            foreach (var item in med)
            {
                bullets.Add($"Startup: {item.Name} — {item.RiskReason}");
                if (bullets.Count >= maxBullets) return bullets;
            }
        }

        if (antiFake != null && (antiFake.IsSuspicious || antiFake.OverallRisk >= SpoofingRisk.Medium))
        {
            bullets.Add($"Anti-fake: risk {antiFake.OverallRisk}" +
                        (antiFake.DetectedSpoofingSoftware.Count > 0
                            ? $" ({string.Join(", ", antiFake.DetectedSpoofingSoftware.Take(2))})"
                            : ""));
            if (bullets.Count >= maxBullets) return bullets;
        }

        if (battery != null)
        {
            if (battery.HealthPercent >= 0 && battery.HealthPercent < 70)
                bullets.Add($"Battery: {battery.HealthPercent:F0}% health, {battery.CycleCount} cycles");
            else if (battery.HealthPercent >= 0 && battery.HealthPercent < 85)
                bullets.Add($"Battery: OK ({battery.HealthPercent:F0}%, {battery.CycleCount} cycles)");
            else if (battery.HealthPercent < 0)
                bullets.Add("Battery: health unknown (capacity not readable)");
        }

        if (bullets.Count == 0)
            bullets.Add("No major risks flagged in suite modules.");

        return bullets.Take(maxBullets).ToList();
    }
}
