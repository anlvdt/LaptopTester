namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Comprehensive CPU throttle/lock detection service.
/// Detects: Thermal throttling, Power Limit throttling, BD PROCHOT,
/// Current/EDP limit, Software/OS throttling, and permanent clock lock.
/// </summary>
public interface ICpuThrottleCheckService : IDisposable
{
    Task<CpuThrottleReport> RunFullCheckAsync(
        IProgress<ThrottleCheckProgress>? progress = null,
        CancellationToken ct = default);
}

public class ThrottleCheckProgress
{
    public string Phase { get; init; } = "";
    public int Percent { get; init; }
    public string Message { get; init; } = "";
    public float CurrentClockMHz { get; init; }
    public float CurrentTempC { get; init; }
}

public enum ThrottleType
{
    None,
    ThermalThrottle,
    PowerLimitThrottle,
    BdProchot,
    CurrentEdpLimit,
    SoftwareOsThrottle,
    PermanentClockLock,
    SlowRecovery
}

public enum ThrottleSeverity
{
    Normal,
    Minor,
    Moderate,
    Severe,
    Critical
}

public class ThrottleIssue
{
    public ThrottleType Type { get; init; }
    public ThrottleSeverity Severity { get; init; }
    public string Title { get; init; } = "";
    public string Description { get; init; } = "";
    public string Recommendation { get; init; } = "";
    public Dictionary<string, object> Data { get; init; } = new();
}

public class CpuThrottleReport
{
    // CPU Identity
    public string CpuName { get; set; } = "Unknown";
    public uint SpecMaxClockMHz { get; set; }
    public int CoreCount { get; set; }
    public int LogicalProcessors { get; set; }

    // Phase 1: Idle Analysis
    public float IdleClockMHz { get; set; }
    public float IdleTempC { get; set; }
    public float IdleClockPercent { get; set; }
    public bool IdleClockAbnormal { get; set; }

    // Phase 2: Stress Analysis
    public float StressPeakClockMHz { get; set; }
    public float StressSustainedClockMHz { get; set; }
    public float StressEndClockMHz { get; set; }
    public float StressPeakTempC { get; set; }
    public float StressEndTempC { get; set; }
    public float ClockDropPercent { get; set; }
    public float ClockVsSpecPercent { get; set; }
    public float EffectiveMaxClockMHz { get; set; }

    // Phase 3: Recovery Analysis
    public float RecoveryClockMHz { get; set; }
    public float RecoveryTempC { get; set; }
    public float RecoveryTimeSeconds { get; set; }
    public bool RecoveredToNormal { get; set; }

    // Phase 4: OS/Software Check
    public int MaxProcessorStatePercent { get; set; }
    public string PowerPlan { get; set; } = "";
    public bool OsThrottlingDetected { get; set; }
    public bool IsOnBattery { get; set; }

    // Clock Speed Timeline (for charting)
    public List<ClockSample> ClockTimeline { get; set; } = new();

    // Verdict
    public bool IsThrottled { get; set; }
    public bool SensorDataAvailable { get; set; } = true;
    public ThrottleSeverity OverallSeverity { get; set; }
    public List<ThrottleIssue> Issues { get; set; } = new();
    public string Verdict { get; set; } = "";
    public DateTime TestTime { get; set; } = DateTime.Now;
    public double TestDurationSeconds { get; set; }
}

public class ClockSample
{
    public double TimestampSeconds { get; init; }
    public float ClockMHz { get; init; }
    public float TempC { get; init; }
    public string Phase { get; init; } = "";
}
