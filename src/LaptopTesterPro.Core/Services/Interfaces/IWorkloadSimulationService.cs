namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Interface for workload simulation during battery stress tests.
/// </summary>
public interface IWorkloadSimulationService : IDisposable
{
    /// <summary>
    /// Thread-safe message queue for workload status logging.
    /// </summary>
    System.Collections.Concurrent.ConcurrentQueue<string> WorkloadMessages { get; }

    /// <summary>
    /// Start a tracked process and add it to the launched process list.
    /// </summary>
    System.Diagnostics.Process? StartTrackedProcess(System.Diagnostics.ProcessStartInfo psi);

    /// <summary>
    /// Start a process from a URL or file path.
    /// </summary>
    System.Diagnostics.Process? StartProcess(string urlOrFile);

    /// <summary>
    /// Close all launched processes.
    /// </summary>
    void CloseAllLaunchedApps();

    /// <summary>
    /// Run sequential workload loop (browser → office → YouTube cycles).
    /// </summary>
    Task RunSequentialWorkloadLoopAsync(BatteryStressTestConfig config, Func<bool> isRunning, CancellationToken ct);

    /// <summary>
    /// Run browser workload simulation.
    /// </summary>
    Task RunBrowserWorkloadLoopAsync(CancellationToken ct, Func<bool> isRunning, bool singleCycle = false);

    /// <summary>
    /// Run office workload simulation.
    /// </summary>
    Task RunOfficeWorkloadLoopAsync(CancellationToken ct, Func<bool> isRunning, bool singleCycle = false);

    /// <summary>
    /// Run YouTube workload simulation.
    /// </summary>
    Task RunYouTubeWorkloadLoopAsync(CancellationToken ct, Func<bool> isRunning, bool singleCycle = false);

    /// <summary>
    /// Run browser workload (single cycle, public API).
    /// </summary>
    Task RunBrowserWorkloadAsync(InstalledAppsInfo apps, CancellationToken ct = default);

    /// <summary>
    /// Run office workload (single cycle, public API).
    /// </summary>
    Task RunOfficeWorkloadAsync(InstalledAppsInfo apps, CancellationToken ct = default);

    /// <summary>
    /// Run YouTube workload for specified duration.
    /// </summary>
    Task RunYouTubeWorkloadAsync(int durationMinutes, CancellationToken ct = default);

    /// <summary>
    /// Fallback CPU-only office workload simulation when Office apps are unavailable.
    /// </summary>
    Task SimulateOfficeWorkAsync(CancellationToken ct);

    /// <summary>
    /// Fallback scroll/memory simulation when no browser is available.
    /// </summary>
    Task SimulateScrollWorkAsync(CancellationToken ct);
}
