using System.Diagnostics;
using LibreHardwareMonitor.Hardware;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Service for hardware stress testing - CPU, RAM, Disk
/// Portable, offline, no external dependencies
/// </summary>
public interface IStressTestService
{
    Task<CpuStressResult> RunCpuStressTestAsync(int durationSeconds, IProgress<StressTestProgress>? progress = null, CancellationToken ct = default);
    Task<RamTestResult> RunRamTestAsync(int sizeMB, IProgress<StressTestProgress>? progress = null, CancellationToken ct = default);
    Task<FullStressResult> RunFullStressTestAsync(int durationSeconds, IProgress<StressTestProgress>? progress = null, CancellationToken ct = default);
}

public class StressTestService : IStressTestService, IDisposable
{
    private readonly IHardwareMonitorProvider _monitorProvider;
    private readonly bool _ownsProvider;
    private readonly UserModeCpuFrequencyReader _freqReader = new();

    public StressTestService(IHardwareMonitorProvider? monitorProvider = null)
    {
        _monitorProvider = monitorProvider ?? HardwareMonitorProvider.Shared;
        _ownsProvider = monitorProvider != null && !ReferenceEquals(monitorProvider, HardwareMonitorProvider.Shared);
    }

    private float GetCpuTemperature()
    {
        var lhmTemp = _monitorProvider.Execute(computer =>
        {
            foreach (var hardware in computer.Hardware)
            {
                if (hardware.HardwareType == HardwareType.Cpu)
                {
                    hardware.Update();
                    foreach (var sensor in hardware.Sensors)
                    {
                        if (sensor.SensorType == SensorType.Temperature && sensor.Value.HasValue)
                        {
                            if (sensor.Name.Contains("Package") || sensor.Name.Contains("Core"))
                                return sensor.Value.Value;
                        }
                    }
                }
            }
            return 0f;
        }, 0f);

        return lhmTemp > 0 ? lhmTemp : TemperatureService.TryReadCpuTempFromWmi();
    }

    /// <summary>
    /// Gets current CPU clock speed (MHz) from LibreHardwareMonitor, falling back
    /// to user-mode PerformanceCounter when kernel drivers are disabled.
    /// </summary>
    private float GetCpuClockSpeed()
    {
        var lhmClock = _monitorProvider.Execute(computer =>
        {
            float maxClock = 0;
            foreach (var hardware in computer.Hardware)
            {
                if (hardware.HardwareType == HardwareType.Cpu)
                {
                    hardware.Update();
                    foreach (var sensor in hardware.Sensors)
                    {
                        if (sensor.SensorType == SensorType.Clock && sensor.Value.HasValue
                            && sensor.Name.Contains("Core"))
                        {
                            if (sensor.Value.Value > maxClock)
                                maxClock = sensor.Value.Value;
                        }
                    }
                }
            }
            return maxClock;
        }, 0f);

        return lhmClock > 0 ? lhmClock : _freqReader.ReadClockMHz();
    }

    /// <summary>
    /// CPU Stress Test - Prime95 style using mathematical computations
    /// </summary>
    public async Task<CpuStressResult> RunCpuStressTestAsync(int durationSeconds, IProgress<StressTestProgress>? progress = null, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var startTemp = GetCpuTemperature();
        if (durationSeconds <= 0)
        {
            return new CpuStressResult
            {
                StartTemperature = startTemp,
                EndTemperature = startTemp,
                MaxTemperature = startTemp,
                DurationSeconds = 0,
                Stable = true,
                Score = 0
            };
        }

        _freqReader.Prime();
        var maxTemp = startTemp;
        var errors = 0L;
        var iterations = 0L;
        var coreCount = Environment.ProcessorCount;

        // Throttling detection
        float peakClockMHz = 0;
        float endClockMHz = 0;

        var sw = Stopwatch.StartNew();
        var endTime = DateTime.Now.AddSeconds(durationSeconds);

        progress?.Report(new StressTestProgress("CPU", 0, $"Khoi dong stress test CPU ({coreCount} cores)..."));

        var tasks = new List<Task>();
        var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);

        try
        {
            // Run stress on all cores
            for (int core = 0; core < coreCount; core++)
            {
                tasks.Add(Task.Run(() =>
                {
                    while (!cts.Token.IsCancellationRequested && DateTime.Now < endTime)
                    {
                        // Lucas-Lehmer primality test (Prime95 style)
                        if (!RunLucasLehmerTest(17)) // Test M17 = 131071 (prime)
                            Interlocked.Increment(ref errors);
                        Interlocked.Increment(ref iterations);

                        // FFT-style computation
                        RunFFTComputation();
                        Interlocked.Increment(ref iterations);
                    }
                }, cts.Token));
            }

            // Monitor progress with throttling detection
            while (!ct.IsCancellationRequested && DateTime.Now < endTime)
            {
                await Task.Delay(1000, ct);
                var currentTemp = GetCpuTemperature();
                if (currentTemp > maxTemp) maxTemp = currentTemp;

                // Track clock speed for throttling detection
                var currentClock = GetCpuClockSpeed();
                if (currentClock > peakClockMHz) peakClockMHz = currentClock;
                endClockMHz = currentClock; // Keep updating to get final clock

                var elapsed = sw.Elapsed.TotalSeconds;
                var percent = (int)(elapsed / durationSeconds * 100);

                // Include throttle warning in progress (shared tier logic)
                var throttleInfo = CpuThrottleCheckService
                    .EvaluateQuickThrottle(peakClockMHz, currentClock, currentTemp).IsThrottling
                    ? " | ⚠ THROTTLE" : "";
                progress?.Report(new StressTestProgress("CPU", percent,
                    $"CPU: {currentTemp:F0}C | {currentClock:F0}MHz | Iterations: {iterations:N0} | Errors: {errors}{throttleInfo}"));
            }
        }
        finally
        {
            cts.Cancel();
            try { await Task.WhenAll(tasks); }
            catch (OperationCanceledException) { /* Expected on cancellation */ }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[StressTestService] Stress task error: {ex.Message}"); }
            finally { cts.Dispose(); }
        }

        ct.ThrowIfCancellationRequested();

        var endTemp = GetCpuTemperature();

        // Detect throttling via the shared temperature-gated tiers (a bare
        // >15% drop from peak misread normal end-of-test downclocking).
        var throttled = CpuThrottleCheckService
            .EvaluateQuickThrottle(peakClockMHz, endClockMHz, maxTemp).IsThrottling;

        return new CpuStressResult
        {
            StartTemperature = startTemp,
            EndTemperature = endTemp,
            MaxTemperature = maxTemp,
            Errors = errors,
            Iterations = iterations,
            DurationSeconds = (int)sw.Elapsed.TotalSeconds,
            Stable = errors == 0,
            Score = CalculateCpuScore(iterations, sw.Elapsed.TotalSeconds),
            ThrottlingDetected = throttled,
            PeakClockMHz = peakClockMHz,
            EndClockMHz = endClockMHz
        };
    }

    private bool RunLucasLehmerTest(int p)
    {
        // Lucas-Lehmer test for Mersenne prime M_p = 2^p - 1
        if (p == 2) return true;

        var m = (1UL << p) - 1; // 2^p - 1
        var s = 4UL;

        for (int i = 0; i < p - 2; i++)
        {
            s = (s * s - 2) % m;
        }

        return s == 0;
    }

    private void RunFFTComputation()
    {
        // Simple FFT-like computation for stress
        const int size = 1024;
        var data = new double[size];
        var random = new Random();

        for (int i = 0; i < size; i++)
            data[i] = random.NextDouble();

        // Butterfly operations (simplified FFT)
        for (int step = 1; step < size; step *= 2)
        {
            for (int i = 0; i < size; i += step * 2)
            {
                for (int j = 0; j < step && i + j + step < size; j++)
                {
                    var t = data[i + j];
                    data[i + j] = t + data[i + j + step];
                    data[i + j + step] = t - data[i + j + step];
                }
            }
        }
    }

    internal static int CalculateCpuScore(long iterations, double seconds)
    {
        if (seconds <= 0) return 0;
        var opsPerSecond = iterations / seconds;
        // Total multi-core throughput (do not divide by core count)
        return (int)Math.Min(int.MaxValue, Math.Round(opsPerSecond * 10));
    }

    /// <summary>
    /// RAM Test - Pattern-based memory testing (uses 64-bit byte sizing and chunked buffers
    /// so sizeMB >= 2048 works without int overflow).
    /// </summary>
    public async Task<RamTestResult> RunRamTestAsync(int sizeMB, IProgress<StressTestProgress>? progress = null, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        if (sizeMB <= 0)
        {
            return new RamTestResult
            {
                TestedMB = 0,
                Errors = -1,
                Passed = false,
                ErrorMessage = "Invalid RAM test size"
            };
        }

        try
        {
            return await RunRamTestCoreAsync(sizeMB, progress, ct);
        }
        finally
        {
            // Run LOH compaction outside the async workload frame even if cancelled mid-test.
            await Task.Run(BenchmarkService.ReclaimLargeObjectHeap);
        }
    }

    private static async Task<RamTestResult> RunRamTestCoreAsync(int sizeMB, IProgress<StressTestProgress>? progress, CancellationToken ct)
    {
        var errors = 0L;
        long totalBytes = (long)sizeMB * 1024L * 1024L;
        const int maxChunkBytes = 256 * 1024 * 1024; // 256 MB chunks (avoids 2GB single-array limit)
        var sw = Stopwatch.StartNew();

        progress?.Report(new StressTestProgress("RAM", 0, $"Cap phat {sizeMB}MB bo nho..."));

        var chunks = new List<byte[]>();
        try
        {
            try
            {
                long remaining = totalBytes;
                while (remaining > 0)
                {
                    ct.ThrowIfCancellationRequested();
                    int chunkLen = (int)Math.Min(maxChunkBytes, remaining);
                    chunks.Add(new byte[chunkLen]);
                    remaining -= chunkLen;
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex) when (ex is OutOfMemoryException or OverflowException)
            {
                return new RamTestResult
                {
                    TestedMB = 0,
                    Errors = -1,
                    Passed = false,
                    ErrorMessage = "Khong du bo nho de test"
                };
            }

        var patterns = new byte[] { 0x00, 0xFF, 0xAA, 0x55, 0x0F, 0xF0 };
        var totalSteps = patterns.Length + 2; // patterns + random + walking
        var currentStep = 0;

        // Pattern tests
        foreach (var pattern in patterns)
        {
            if (ct.IsCancellationRequested) break;

            currentStep++;
            var percent = currentStep * 100 / totalSteps;
            progress?.Report(new StressTestProgress("RAM", percent, $"Test pattern 0x{pattern:X2}..."));

            await Task.Run(() =>
            {
                foreach (var chunk in chunks)
                {
                    ct.ThrowIfCancellationRequested();
                    Array.Fill(chunk, pattern);
                }
            }, ct);

            var patternErrors = await Task.Run(() =>
            {
                var e = 0L;
                foreach (var chunk in chunks)
                {
                    ct.ThrowIfCancellationRequested();
                    for (int i = 0; i < chunk.Length; i++)
                    {
                        if (chunk[i] != pattern)
                            e++;
                    }
                }
                return e;
            }, ct);

            errors += patternErrors;
        }

        // Random data test (chunk-sized reference buffer so RAM usage stays bounded)
        if (!ct.IsCancellationRequested && chunks.Count > 0)
        {
            currentStep++;
            progress?.Report(new StressTestProgress("RAM", currentStep * 100 / totalSteps, "Test random data..."));

            try
            {
                var random = new Random();
                var expected = new byte[chunks[0].Length];
                random.NextBytes(expected);

                await Task.Run(() =>
                {
                    foreach (var chunk in chunks)
                    {
                        ct.ThrowIfCancellationRequested();
                        Array.Copy(expected, chunk, chunk.Length);
                    }
                }, ct);

                var randomErrors = await Task.Run(() =>
                {
                    var e = 0L;
                    foreach (var chunk in chunks)
                    {
                        ct.ThrowIfCancellationRequested();
                        for (int i = 0; i < chunk.Length; i++)
                        {
                            if (chunk[i] != expected[i])
                                e++;
                        }
                    }
                    return e;
                }, ct);

                errors += randomErrors;
            }
            catch (OutOfMemoryException)
            {
                chunks.Clear();
                return new RamTestResult
                {
                    TestedMB = 0,
                    Errors = -1,
                    Passed = false,
                    ErrorMessage = "Khong du bo nho de test"
                };
            }
        }

        // Walking bit test (simplified)
        if (!ct.IsCancellationRequested && chunks.Count > 0)
        {
            currentStep++;
            progress?.Report(new StressTestProgress("RAM", currentStep * 100 / totalSteps, "Test walking bit..."));

            var walkErrors = await Task.Run(() =>
            {
                var e = 0L;
                var firstChunk = chunks[0];
                var testBlock = Math.Min(1024 * 1024, firstChunk.Length); // Test 1MB block

                for (int bit = 0; bit < 8; bit++)
                {
                    byte walkPattern = (byte)(1 << bit);
                    for (int i = 0; i < testBlock; i++)
                        firstChunk[i] = walkPattern;

                    for (int i = 0; i < testBlock; i++)
                    {
                        if (firstChunk[i] != walkPattern)
                            e++;
                    }
                }
                return e;
            }, ct);

            errors += walkErrors;
        }

            ct.ThrowIfCancellationRequested();
            progress?.Report(new StressTestProgress("RAM", 100, errors == 0 ? "PASSED" : $"FAILED - {errors} errors"));

            return new RamTestResult
            {
                TestedMB = sizeMB,
                Errors = errors,
                Passed = errors == 0,
                DurationMs = (int)sw.ElapsedMilliseconds
            };
        }
        finally
        {
            chunks.Clear();
            chunks.TrimExcess();
        }
    }


    /// <summary>
    /// Full stress test - CPU + RAM + Disk combined
    /// </summary>
    public async Task<FullStressResult> RunFullStressTestAsync(int durationSeconds, IProgress<StressTestProgress>? progress = null, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var result = new FullStressResult();
        if (durationSeconds <= 0)
        {
            result.Stable = true;
            return result;
        }

        // CPU Test (60% of time)
        var cpuDuration = Math.Max(1, durationSeconds * 60 / 100);
        progress?.Report(new StressTestProgress("Full", 0, "Bat dau CPU stress test..."));
        result.CpuResult = await RunCpuStressTestAsync(cpuDuration, progress, ct);

        if (ct.IsCancellationRequested) return result;

        // RAM Test
        progress?.Report(new StressTestProgress("Full", 60, "Bat dau RAM test..."));
        var availableRam = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / (1024 * 1024);
        var testRam = Math.Min(512, Math.Max(1, (int)(availableRam * 0.3))); // Test 30% of available RAM, max 512MB
        result.RamResult = await RunRamTestAsync(testRam, progress, ct);

        if (ct.IsCancellationRequested) return result;

        // Disk speed measurement lives in StorageTestService (diskspd-first,
        // industry-comparable). The old managed-only copy here ran 1000 random
        // 4K ops and produced worse numbers — removed to keep one benchmark.

        progress?.Report(new StressTestProgress("Full", 100, "Hoan thanh!"));

        // Calculate overall score
        result.OverallScore = CalculateOverallScore(result);
        result.Stable = result.CpuResult.Stable && result.RamResult.Passed;

        return result;
    }

    private int CalculateOverallScore(FullStressResult result)
    {
        // Normalize every component to a common 0-1000 scale before weighting.
        // The previous formula summed raw units (ops/sec in the thousands,
        // fixed 1000 RAM points, MB/s) so a fast SSD inflated the "stress
        // score" as if it were extra CPU horsepower.
        // CPU: CalculateCpuScore already targets a ~0-10000 scale.
        var cpu = Math.Clamp((result.CpuResult?.Score ?? 0) / 10.0, 0, 1000);
        var ram = result.RamResult?.Passed == true ? 1000 : 0;

        return (int)Math.Round(cpu * 0.6 + ram * 0.4);
    }

    public void Dispose()
    {
        _freqReader.Dispose();
        if (_ownsProvider)
            _monitorProvider.Dispose();
        GC.SuppressFinalize(this);
    }
}


#region Result Models

public class StressTestProgress
{
    public string TestType { get; }
    public int PercentComplete { get; }
    public string Message { get; }

    public StressTestProgress(string testType, int percent, string message)
    {
        TestType = testType;
        PercentComplete = Math.Min(100, Math.Max(0, percent));
        Message = message;
    }
}

public class CpuStressResult
{
    public float StartTemperature { get; set; }
    public float EndTemperature { get; set; }
    public float MaxTemperature { get; set; }
    public long Errors { get; set; }
    public long Iterations { get; set; }
    public int DurationSeconds { get; set; }
    public bool Stable { get; set; }
    public int Score { get; set; }

    // Thermal throttling detection
    public bool ThrottlingDetected { get; set; }
    public float PeakClockMHz { get; set; }
    public float EndClockMHz { get; set; }

    public string Summary => Stable
        ? $"PASSED - {Iterations:N0} iterations, Max temp: {MaxTemperature:F0}C" +
          (ThrottlingDetected ? $" ⚠ THROTTLED ({PeakClockMHz:F0}→{EndClockMHz:F0} MHz)" : "")
        : $"FAILED - {Errors} errors detected";
}

public class RamTestResult
{
    public int TestedMB { get; set; }
    public long Errors { get; set; }
    public bool Passed { get; set; }
    public int DurationMs { get; set; }
    public string? ErrorMessage { get; set; }

    public string Summary => Passed
        ? $"PASSED - {TestedMB}MB tested in {DurationMs}ms"
        : ErrorMessage ?? $"FAILED - {Errors} errors in {TestedMB}MB";
}


public class FullStressResult
{
    public CpuStressResult? CpuResult { get; set; }
    public RamTestResult? RamResult { get; set; }
    public int OverallScore { get; set; }
    public bool Stable { get; set; }

    public string Summary
    {
        get
        {
            var parts = new List<string>();
            if (CpuResult != null) parts.Add($"CPU: {(CpuResult.Stable ? "OK" : "FAIL")}");
            if (RamResult != null) parts.Add($"RAM: {(RamResult.Passed ? "OK" : "FAIL")}");
            return string.Join(" | ", parts);
        }
    }
}

#endregion
