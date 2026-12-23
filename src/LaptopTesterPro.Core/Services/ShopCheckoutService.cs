using LaptopTesterPro.Core.Models;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// PR1+ Shop Checkout orchestrator — score heuristic + risk bullets from existing modules.
/// Weights (v4.0): Driver 0.20, Startup 0.10, Battery 0.20, AntiFake 0.25, Storage 0.15, Hardware 0.10.
/// </summary>
public class ShopCheckoutService : IShopCheckoutService
{
    public const double WeightDriver = 0.20;
    public const double WeightStartup = 0.10;
    public const double WeightBattery = 0.20;
    public const double WeightAntiFake = 0.25;
    public const double WeightStorage = 0.15;
    public const double WeightHardware = 0.10;

    private readonly IHardwareService _hardware;
    private readonly IAntiFakeService _antiFake;
    private readonly IDriverHealthService _drivers;
    private readonly IStartupAuditService _startup;
    private readonly IStorageTestService? _storage;
    private readonly IWinPeEnvironment _winPe;

    public ShopCheckoutService(
        IHardwareService hardware,
        IAntiFakeService antiFake,
        IDriverHealthService drivers,
        IStartupAuditService startup,
        IStorageTestService? storage = null,
        IWinPeEnvironment? winPe = null)
    {
        _hardware = hardware ?? throw new ArgumentNullException(nameof(hardware));
        _antiFake = antiFake ?? throw new ArgumentNullException(nameof(antiFake));
        _drivers = drivers ?? throw new ArgumentNullException(nameof(drivers));
        _startup = startup ?? throw new ArgumentNullException(nameof(startup));
        _storage = storage;
        _winPe = winPe ?? WinPeEnvironment.Current;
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
        StorageHealthInfo? storage = null;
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

            // 2–5) Anti-fake, driver, startup, battery, and storage SMART checks in parallel.
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report(new ShopCheckoutProgress(
                "parallel",
                "Anti-fake, drivers, startup, storage…",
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
            else
            {
                errors.Add("antifake: skipped (no hardware report)");
            }

            var isWinPe = _winPe.IsWinPe;
            Task<DriverHealthReport?> driversTask = isWinPe
                ? Task.FromResult<DriverHealthReport?>(null)
                : Task.Run(async () =>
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

            Task<StartupAuditReport?> startupTask = isWinPe
                ? Task.FromResult<StartupAuditReport?>(null)
                : Task.Run(async () =>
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

            Task<StorageHealthInfo?> storageTask = Task.FromResult<StorageHealthInfo?>(null);
            if (_storage != null)
            {
                storageTask = Task.Run(async () =>
                {
                    try
                    {
                        var drives = await _storage.GetDrivesAsync(cancellationToken).ConfigureAwait(false);
                        if (drives == null || drives.Count == 0)
                            return null;

                        var primary = drives.FirstOrDefault(d =>
                            d.Letter.StartsWith("C", StringComparison.OrdinalIgnoreCase)) ?? drives[0];
                        return await _storage.GetHealthInfoAsync(primary.Letter, cancellationToken)
                            .ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex)
                    {
                        lock (errors) errors.Add($"storage: {ex.Message}");
                        System.Diagnostics.Debug.WriteLine($"[ShopCheckout] storage: {ex.Message}");
                        return null;
                    }
                }, cancellationToken);
            }

            try
            {
                await Task.WhenAll(antiFakeTask, driversTask, startupTask, batteryTask, storageTask)
                    .ConfigureAwait(false);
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

            storage = await storageTask.ConfigureAwait(false);
            if (storage != null) modulesCompleted++;
        }
        catch (OperationCanceledException)
        {
            // Spec: keep partial results for Verdict if ≥1 module done.
            if (modulesCompleted == 0)
                throw;

            errors.Add("suite: cancelled (partial results)");
            return BuildSession(
                sessionId, started, request, hardware, antiFake, drivers, startup, battery, storage, errors,
                progress, isPartial: true, isWinPe: _winPe.IsWinPe);
        }

        return BuildSession(
            sessionId, started, request, hardware, antiFake, drivers, startup, battery, storage, errors,
            progress, isPartial: false, isWinPe: _winPe.IsWinPe);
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
        StorageHealthInfo? storage,
        List<string> errors,
        IProgress<ShopCheckoutProgress>? progress,
        bool isPartial,
        bool isWinPe = false)
    {
        progress?.Report(new ShopCheckoutProgress("score", "Computing verdict…", isPartial ? 90 : 95));

        // Exclude failed modules (Error != null) and WinPE-skipped OS modules rather than injecting HealthScore = 0
        int? driverScore = !isWinPe && drivers is { Error: null } ? drivers.HealthScore : null;
        int? startupScore = !isWinPe && startup is { Error: null } ? startup.HealthScore : null;

        bool hasCritical = HasCriticalFailure(hardware, antiFake, battery, storage);

        // An abnormal battery is a replaceable part (P1-01): grade the rest of the machine on its own
        // and let the fixable-major cap below set the ceiling, so a battery-only fault can't drop to Red.
        bool batteryIsFixableFault = !hasCritical && battery is { IsAbnormal: true };
        var rawOverall = CalculateOverallScore(
            ScoreHardware(hardware),
            ScoreAntiFake(antiFake),
            driverScore,
            startupScore,
            batteryIsFixableFault ? null : ScoreBatteryPercent(battery),
            ScoreStorage(storage));
        if (batteryIsFixableFault && rawOverall == 0 &&
            ScoreHardware(hardware) is null && ScoreAntiFake(antiFake) is null &&
            driverScore is null && startupScore is null && ScoreStorage(storage) is null)
            rawOverall = VerdictBands.FixableMajorScoreCeiling;
        var overall = VerdictBands.ApplyCriticalFloorCap(rawOverall, hasCritical);
        if (!hasCritical && HasFixableMajorWarning(battery, drivers))
            overall = Math.Min(overall, VerdictBands.FixableMajorScoreCeiling);
        var band = GetVerdictBand(overall, antiFake, battery, storage, hardware);
        var bullets = BuildRiskBullets(drivers, startup, antiFake, battery, maxBullets: 5, storage: storage, isWinPe: isWinPe);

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
            ModuleErrors: errors,
            Storage: storage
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
        int? batteryPercent,
        int? storagePercent = null)
    {
        var parts = new List<(int Score, double Weight)>(6);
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
        if (storagePercent is >= 0 and int sto)
            parts.Add((Math.Clamp(sto, 0, 100), WeightStorage));

        if (parts.Count == 0)
            return 0;

        var weightSum = parts.Sum(p => p.Weight);
        var raw = parts.Sum(p => p.Score * p.Weight) / weightSum;
        return Math.Clamp((int)Math.Round(raw), 0, 100);
    }

    /// <summary>
    /// Map battery health to score input. Missing battery or unknown health (-1) → null (excluded).
    /// Cap above 100 (EEPROM quirks) so they don't inflate the checkout score.
    /// </summary>
    internal static int? ScoreBatteryPercent(BatteryInfo? battery)
    {
        if (battery == null) return null;
        if (battery.IsAbnormal) return 0;
        if (battery.HealthPercent < 0) return null; // unknown — never invent
        return (int)Math.Round(Math.Min(battery.HealthPercent, 100));
    }

    /// <summary>
    /// Map storage SMART health to score input. Unreadable/unavailable SMART → null (excluded).
    /// </summary>
    internal static int? ScoreStorage(StorageHealthInfo? storage)
    {
        if (storage == null) return null;
        if (storage.Confidence == SmartVerificationConfidence.Conflict ||
            VerdictBands.IsStorageConflictStatus(storage.Status))
            return null;
        if (VerdictBands.IsStorageUnavailableStatus(storage.Status, storage.HealthPercent))
            return null;
        return Math.Clamp(storage.HealthPercent, 0, 100);
    }

    internal static int? ScoreHardware(HardwareReport? report)
    {
        if (report == null) return null;
        if (IsHardwareCriticallyMissing(report)) return 0;
        var ok = report.Gpus is { Count: > 0 };
        return ok ? 100 : 70;
    }

    internal static bool IsHardwareCriticallyMissing(HardwareReport? report) =>
        report != null &&
        (report.Cpu == null ||
         string.IsNullOrWhiteSpace(report.Cpu.Name) ||
         report.Ram == null ||
         report.Ram.TotalCapacity <= 0);

    internal static bool HasCriticalFailure(
        HardwareReport? hardware,
        AntiFakeReport? antiFake,
        BatteryInfo? battery,
        StorageHealthInfo? storage)
    {
        if (antiFake?.OverallRisk >= SpoofingRisk.High)
            return true;

        if (IsHardwareCriticallyMissing(hardware))
            return true;

        // Replaceable battery wear/fault is a fixable Yellow warning rather than an automatic Red deal-breaker.
        if (storage != null &&
            storage.Confidence != SmartVerificationConfidence.Conflict &&
            !VerdictBands.IsStorageConflictStatus(storage.Status) &&
            !VerdictBands.IsStorageUnavailableStatus(storage.Status, storage.HealthPercent) &&
            (storage.HealthPercent < 40 || VerdictBands.IsStorageCriticalStatus(storage.Status)))
            return true;

        return false;
    }

    internal static bool HasFixableMajorWarning(BatteryInfo? battery, DriverHealthReport? drivers)
    {
        // Only cap score <= 74 when replaceable battery is faulty/heavily degraded;
        // driver warnings are already weighted proportionally without an artificial 74 ceiling.
        return battery != null && (battery.IsAbnormal || (battery.HealthPercent >= 0 && battery.HealthPercent < 50));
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

    internal static string GetVerdictBand(
        int score,
        AntiFakeReport? antiFake = null,
        BatteryInfo? battery = null,
        StorageHealthInfo? storage = null,
        HardwareReport? hardware = null)
    {
        // A weighted average must never hide a high-confidence critical failure
        // in Anti-fake, Storage SMART, Battery, or core Hardware.
        if (HasCriticalFailure(hardware, antiFake, battery, storage))
            return "Critical";

        var band = VerdictBands.GetBand(score);
        // 0% on AC, not yet confirmed (P1-02): never "Healthy" until re-checked.
        if (battery?.IsZeroChargePending == true && band == "Healthy")
            return "Fair";
        return band;
    }

    internal static string GetVerdictBrushKey(string band) => VerdictBands.GetBrushKey(band);

    internal static IReadOnlyList<string> BuildRiskBullets(
        DriverHealthReport? drivers,
        StartupAuditReport? startup,
        AntiFakeReport? antiFake,
        BatteryInfo? battery,
        int maxBullets = 5,
        StorageHealthInfo? storage = null,
        bool isWinPe = false)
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
        else if (antiFake?.IsVirtualMachine == true)
        {
            bullets.Add("Running in a virtual machine — results are not valid for judging a physical laptop");
            if (bullets.Count >= maxBullets) return bullets;
        }

        if (storage != null)
        {
            if (storage.Confidence == SmartVerificationConfidence.Conflict ||
                VerdictBands.IsStorageConflictStatus(storage.Status))
            {
                var detail = !string.IsNullOrWhiteSpace(storage.ConflictWarning)
                    ? storage.ConflictWarning
                    : "conflicting SMART sources — verify with CrystalDiskInfo or vendor tool";
                bullets.Add($"Storage: needs verification ({detail})");
                if (bullets.Count >= maxBullets) return bullets;
            }
            else if (VerdictBands.IsStorageUnavailableStatus(storage.Status, storage.HealthPercent))
            {
                bullets.Add("Storage: SMART health unavailable (drive could not be read)");
                if (bullets.Count >= maxBullets) return bullets;
            }
            else if (storage.HealthPercent < 80 || VerdictBands.IsStorageCriticalStatus(storage.Status))
            {
                bullets.Add($"Storage: {storage.HealthPercent}% health ({storage.Status})");
                if (bullets.Count >= maxBullets) return bullets;
            }
        }

        if (battery != null)
        {
            if (battery.IsAbnormal)
            {
                var voltPart = battery.VoltageV > 0 ? $", {battery.VoltageV:F1}V" : "";
                bullets.Add($"Battery: faulty cell — won't charge ({battery.CurrentCharge}%{voltPart}; replaceable)");
            }
            else if (battery.IsZeroChargePending)
                bullets.Add($"Battery: 0% on AC, not charging yet — re-check in {BatteryTestService.ZeroChargeMinutesRemaining()} min before judging");
            else if (battery.HealthPercent >= 0 && battery.HealthPercent < 70)
                bullets.Add($"Battery: {battery.HealthPercent:F0}% health, {battery.CycleCount} cycles");
            else if (battery.HealthPercent >= 0 && battery.HealthPercent < 85)
                bullets.Add($"Battery: OK ({battery.HealthPercent:F0}%, {battery.CycleCount} cycles)");
            else if (battery.HealthPercent < 0)
                bullets.Add("Battery: health unknown (capacity not readable)");
        }

        if (isWinPe && bullets.Count < maxBullets)
            bullets.Add("WinPE: Driver Health & Startup Audit skipped; score reweighted across active hardware modules.");

        if (bullets.Count == 0)
            bullets.Add("No major risks flagged in suite modules.");

        return bullets.Take(maxBullets).ToList();
    }
}
