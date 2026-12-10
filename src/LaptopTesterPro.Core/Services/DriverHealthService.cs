namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Read-only driver/device audit via Win32_PnPEntity.
/// Surfaces devices that Windows reports as having a problem
/// (ConfigManagerErrorCode != 0), similar to Device Manager "yellow bang".
/// </summary>
public class DriverHealthService : IDriverHealthService
{
    private readonly IWmiService _wmiService;
    private static readonly TimeSpan ScanTimeout = TimeSpan.FromSeconds(15);

    private static readonly string PnPQuery =
        "SELECT Name, DeviceID, Status, ConfigManagerErrorCode, PNPClass, Manufacturer, Service " +
        "FROM Win32_PnPEntity";

    public DriverHealthService(IWmiService wmiService)
    {
        _wmiService = wmiService ?? throw new ArgumentNullException(nameof(wmiService));
    }

    public async Task<DriverHealthReport> AnalyzeAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        List<Dictionary<string, object?>>? rows;
        try
        {
            var queryTask = _wmiService.QueryAsync(PnPQuery);
            var completedTask = await Task.WhenAny(queryTask, Task.Delay(ScanTimeout, cancellationToken))
                .ConfigureAwait(false);

            if (completedTask != queryTask)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ObserveFault(queryTask);
                return DriverHealthReport.Empty(error: "Driver scan timed out. Please try again.");
            }

            rows = await queryTask.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[DriverHealthService] WMI query failed: {ex.Message}");
            return DriverHealthReport.Empty(error: ex.Message);
        }

        cancellationToken.ThrowIfCancellationRequested();

        if (rows == null || rows.Count == 0)
        {
            return DriverHealthReport.Empty(error: "No PnP devices returned from WMI.");
        }

        var devices = new List<DriverDeviceIssue>();
        int total = 0;
        int problemCount = 0;

        foreach (var row in rows)
        {
            total++;
            var name = GetString(row, "Name");
            if (string.IsNullOrWhiteSpace(name))
                continue;

            // Skip pure software/root placeholders that clutter Device Manager
            if (IsNoiseDevice(name))
                continue;

            var hasErrorCode = TryGetUInt(row, "ConfigManagerErrorCode", out var errorCode);
            var status = GetString(row, "Status") ?? "";

            // ConfigManagerErrorCode == 0 means Windows Device Manager reports the device
            // as working properly ("Hoạt động bình thường"). SoftwareComponent devices
            // (e.g., Intel(R) XTU Component Device) can report Status="Degraded" with
            // ConfigManagerErrorCode=0 and MUST NEVER be flagged as problem devices.
            var hasProblem = hasErrorCode
                ? errorCode != 0
                : (status.Equals("Error", StringComparison.OrdinalIgnoreCase) ||
                   status.Equals("Degraded", StringComparison.OrdinalIgnoreCase));

            if (!hasProblem || IsTransientDeviceState(errorCode))
                continue;

            problemCount++;
            devices.Add(new DriverDeviceIssue(
                Name: name,
                DeviceId: GetString(row, "DeviceID") ?? "",
                PnpClass: GetString(row, "PNPClass") ?? "",
                Manufacturer: GetString(row, "Manufacturer") ?? "",
                Service: GetString(row, "Service") ?? "",
                Status: status,
                ConfigManagerErrorCode: errorCode,
                ErrorDescription: DescribeConfigManagerError(errorCode)
            ));
        }

        // Prefer problem devices first, then name
        var ordered = devices
            .OrderByDescending(d => d.ConfigManagerErrorCode != 0)
            .ThenBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var hardwareFaults = devices.Count(d => d.IsPossibleHardwareFault);
        var score = CalculateHealthScore(total, problemCount, hardwareFaults);
        return new DriverHealthReport(
            TotalDevicesScanned: total,
            ProblemDeviceCount: problemCount,
            HealthScore: score,
            Verdict: GetVerdict(score, problemCount),
            ProblemDevices: ordered,
            ScannedAt: DateTime.Now,
            Error: null
        );
    }

    /// <summary>
    /// ConfigManager codes that can mean failing hardware rather than a missing/broken driver:
    /// 10 = device cannot start, 43 = device reported problems (P2-09).
    /// Everything else (1, 18, 22, 24, 28, 31, 37, 39, 52…) is software/recoverable.
    /// </summary>
    public static bool IsPossibleHardwareFaultCode(uint code) => code is 10 or 43;

    internal static int CalculateHealthScore(int totalDevices, int problemCount, int hardwareFaultCount = 0)
    {
        if (totalDevices <= 0)
            return 0;
        if (problemCount <= 0)
            return 100;

        // A possible hardware fault weighs twice as much as a driver/software problem.
        problemCount += Math.Clamp(hardwareFaultCount, 0, problemCount);

        // Each problem device costs more early; floors at 5 per device.
        // 1 problem = -15, 2 = -28, 3 = -39, etc. (penalty per device: 15, 13, 11, ...)
        var penalty = 0;
        for (var i = 1; i <= problemCount; i++)
            penalty += Math.Max(5, 17 - 2 * i);

        return Math.Clamp(100 - penalty, 0, 100);
    }

    internal static string GetVerdict(int score, int problemCount) =>
        (score, problemCount) switch
        {
            (_, 0) => "Healthy",
            (>= 80, _) => "Good",
            (>= 60, _) => "Fair",
            (>= 40, _) => "Poor",
            _ => "Critical"
        };

    /// <summary>
    /// Maps common ConfigManagerErrorCode values (CM_PROB_*) to short descriptions.
    /// See: https://learn.microsoft.com/windows-hardware/drivers/install/device-manager-error-messages
    /// </summary>
    internal static string DescribeConfigManagerError(uint code) => code switch
    {
        0 => "Working properly",
        1 => "Not configured correctly",
        3 => "Driver may be corrupted",
        10 => "Device cannot start",
        12 => "Not enough free resources",
        14 => "Device needs restart",
        18 => "Reinstall drivers",
        19 => "Registry problem",
        21 => "Windows is removing the device",
        22 => "Device is disabled",
        24 => "Device is not present or not working",
        28 => "Drivers not installed",
        29 => "Firmware disabled the device",
        31 => "Device is not working properly",
        32 => "Driver is disabled",
        33 => "Cannot determine resources",
        37 => "Driver failed to load",
        39 => "Driver loader failed",
        43 => "Windows stopped the device (hardware failure or bad driver)",
        45 => "Device not connected",
        47 => "Safe removal in progress",
        48 => "Driver blocked (incompatible)",
        52 => "Driver unsigned or integrity check failed",
        _ => $"Windows error code {code}"
    };

    private static bool IsNoiseDevice(string name)
    {
        // Generic root / volume shadow / software devices that are almost never useful in a shop report
        ReadOnlySpan<string> noise =
        [
            "Volume",
            "Volume Shadow Copy",
            "Generic volume",
            "Microsoft RRAS Root Enumerator",
            "WAN Miniport",
            "Software Device",
            "UMBus Root Bus Enumerator",
            "Remote Desktop"
        ];
        foreach (var n in noise)
        {
            if (name.Contains(n, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static bool IsTransientDeviceState(uint errorCode) => errorCode is
        21 or // Windows is removing the device
        45 or // Device is not connected
        47;   // Safe removal is in progress

    private static void ObserveFault(Task task) =>
        _ = task.ContinueWith(
            completed => _ = completed.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);

    private static string? GetString(Dictionary<string, object?> row, string key) =>
        row.TryGetValue(key, out var v) ? v?.ToString() : null;

    private static bool TryGetUInt(Dictionary<string, object?> row, string key, out uint value)
    {
        value = 0;
        if (!row.TryGetValue(key, out var v) || v is null)
            return false;
        try
        {
            value = Convert.ToUInt32(v);
            return true;
        }
        catch
        {
            return false;
        }
    }
}

// ==================== RECORDS ====================

public record DriverHealthReport(
    int TotalDevicesScanned,
    int ProblemDeviceCount,
    int HealthScore,
    string Verdict,
    IReadOnlyList<DriverDeviceIssue> ProblemDevices,
    DateTime ScannedAt,
    string? Error
)
{
    public int HardwareFaultCount => ProblemDevices.Count(d => d.IsPossibleHardwareFault);
    public int SoftwareIssueCount => Math.Max(0, ProblemDeviceCount - HardwareFaultCount);

    public static DriverHealthReport Empty(string? error = null) => new(
        TotalDevicesScanned: 0,
        ProblemDeviceCount: 0,
        HealthScore: 0,
        Verdict: error is null ? "Unknown" : "Error",
        ProblemDevices: Array.Empty<DriverDeviceIssue>(),
        ScannedAt: DateTime.Now,
        Error: error
    );
}

public record DriverDeviceIssue(
    string Name,
    string DeviceId,
    string PnpClass,
    string Manufacturer,
    string Service,
    string Status,
    uint ConfigManagerErrorCode,
    string ErrorDescription
)
{
    public bool IsPossibleHardwareFault => DriverHealthService.IsPossibleHardwareFaultCode(ConfigManagerErrorCode);
}
