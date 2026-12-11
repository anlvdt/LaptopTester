using System.Buffers.Binary;
using System.Diagnostics;
using System.Numerics;
using System.Runtime;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using LibreHardwareMonitor.Hardware;

namespace LaptopTesterPro.Core.Services;

public class BenchmarkService : IBenchmarkService, IDisposable
{
    private readonly IHardwareMonitorProvider _monitorProvider;
    private readonly bool _ownsProvider;
    private readonly UserModeCpuFrequencyReader _freqReader = new();

    public BenchmarkService(IHardwareMonitorProvider? monitorProvider = null)
    {
        _monitorProvider = monitorProvider ?? HardwareMonitorProvider.Shared;
        _ownsProvider = monitorProvider != null && !ReferenceEquals(monitorProvider, HardwareMonitorProvider.Shared);
    }

    private (double maxTemp, double avgClock) GetCpuMetrics()
    {
        var (maxTemp, avgClock) = _monitorProvider.Execute(computer =>
        {
            double lhmTemp = 0;
            double totalClock = 0;
            int clockCount = 0;

            foreach (var hardware in computer.Hardware)
            {
                if (hardware.HardwareType == HardwareType.Cpu)
                {
                    hardware.Update();
                    foreach (var sensor in hardware.Sensors)
                    {
                        if (sensor.SensorType == SensorType.Temperature && sensor.Value.HasValue)
                        {
                            if (sensor.Value.Value > lhmTemp)
                                lhmTemp = sensor.Value.Value;
                        }
                        if (sensor.SensorType == SensorType.Clock && sensor.Value.HasValue && sensor.Name.Contains("Core"))
                        {
                            totalClock += sensor.Value.Value;
                            clockCount++;
                        }
                    }
                }
            }

            double lhmClock = clockCount > 0 ? totalClock / clockCount : 0;
            return (lhmTemp, lhmClock);
        }, (0.0, 0.0));

        // User-mode fallbacks when kernel driver / LibreHardwareMonitor returns 0
        if (maxTemp <= 0)
        {
            var wmiTemp = TemperatureService.TryReadCpuTempFromWmi();
            if (wmiTemp > 0) maxTemp = Math.Round(wmiTemp, 1);
        }

        if (avgClock <= 0 && _freqReader.IsAvailable)
        {
            var perfClock = _freqReader.ReadClockMHz();
            if (perfClock > 0) avgClock = Math.Round(perfClock, 0);
        }

        return (maxTemp, avgClock);
    }

    private double GetGpuMaxTemp()
    {
        return _monitorProvider.Execute(computer =>
        {
            double maxTemp = 0;

            foreach (var hardware in computer.Hardware)
            {
                if (hardware.HardwareType == HardwareType.GpuNvidia ||
                    hardware.HardwareType == HardwareType.GpuAmd ||
                    hardware.HardwareType == HardwareType.GpuIntel)
                {
                    hardware.Update();
                    foreach (var sensor in hardware.Sensors)
                    {
                        if (sensor.SensorType == SensorType.Temperature && sensor.Value.HasValue)
                        {
                            if (sensor.Value.Value > maxTemp)
                                maxTemp = sensor.Value.Value;
                        }
                    }
                }
            }

            return maxTemp;
        }, 0.0);
    }

    public void Dispose()
    {
        _freqReader.Dispose();
        if (_ownsProvider)
            _monitorProvider.Dispose();
        GC.SuppressFinalize(this);
    }

    public async Task<CpuBenchmarkResult> RunCpuBenchmarkAsync(IProgress<int>? progress = null, CancellationToken ct = default)
    {
        int singleScore = 0;
        int multiScore = 0;
        double maxTemp = 0;
        double avgClock = 0;

        await Task.Run(() =>
        {
            progress?.Report(5);
            _freqReader.Prime();
            
            // Warmup phase - let CPU boost and JIT compile
            RunCpuWorkload(1, ct, iterations: 10000);
            
            progress?.Report(10);
            
            // Single-core benchmark - run 3 times and take median
            var singleScores = new List<int>();
            for (int pass = 0; pass < 3; pass++)
            {
                ct.ThrowIfCancellationRequested();
                var singleSw = Stopwatch.StartNew();
                long singleOps = RunCpuWorkload(1, ct);
                singleSw.Stop();
                ct.ThrowIfCancellationRequested();
                if (singleSw.Elapsed.TotalSeconds > 0)
                    singleScores.Add((int)(singleOps / singleSw.Elapsed.TotalSeconds / 1000));
                progress?.Report(15 + pass * 10);
            }
            singleScores.Sort();
            singleScore = singleScores.Count > 0 ? singleScores[singleScores.Count / 2] : 0;

            progress?.Report(50);

            // Multi-core benchmark - run 2 times and take median
            int coreCount = Environment.ProcessorCount;
            var multiScores = new List<int>();
            for (int pass = 0; pass < 2; pass++)
            {
                ct.ThrowIfCancellationRequested();
                var multiSw = Stopwatch.StartNew();
                long multiOps = RunCpuWorkload(coreCount, ct);
                multiSw.Stop();
                ct.ThrowIfCancellationRequested();
                if (multiSw.Elapsed.TotalSeconds > 0)
                    multiScores.Add((int)(multiOps / multiSw.Elapsed.TotalSeconds / 1000));
                progress?.Report(60 + pass * 15);
            }
            multiScores.Sort();
            multiScore = multiScores.Count > 0 ? multiScores[multiScores.Count / 2] : 0;

            ct.ThrowIfCancellationRequested();
            progress?.Report(90);

            // Get real CPU metrics from LibreHardwareMonitor
            var metrics = GetCpuMetrics();
            maxTemp = metrics.maxTemp;
            avgClock = metrics.avgClock;
            
            progress?.Report(100);
        }, ct);

        string rating = multiScore > 15000 ? "Excellent" : multiScore > 10000 ? "Good" : multiScore > 5000 ? "Average" : "Poor";
        return new CpuBenchmarkResult(singleScore, multiScore, maxTemp, avgClock, rating);
    }

    public async Task<GpuBenchmarkResult> RunGpuBenchmarkAsync(IProgress<int>? progress = null, CancellationToken ct = default)
    {
        progress?.Report(5);

        // Prefer real DX12 compute shaders (ComputeSharp) over CPU Vector3 SIMD
        try
        {
            var dxService = new GpuBenchmarkService();
            var dx = await dxService.RunBenchmarkAsync(ct).ConfigureAwait(false);
            progress?.Report(90);

            var maxTemp = GetGpuMaxTemp();
            progress?.Report(100);

            if (dx.OverallScore > 0)
            {
                var disclaimer = dx.IsWarpDevice
                    ? "WARP software device — not discrete GPU performance. Prefer hardware GPU for real scores."
                    : $"DX12 compute · {dx.MatrixMultiplyGflops:F1} GFLOPS · {dx.MemoryBandwidthGBps:F1} GB/s · {dx.GpuName}";

                return new GpuBenchmarkResult(
                    Score: dx.OverallScore,
                    MaxTempC: maxTemp,
                    Rating: dx.Rating,
                    Disclaimer: disclaimer,
                    GpuName: dx.GpuName,
                    MatrixGflops: dx.MatrixMultiplyGflops,
                    BandwidthGBps: dx.MemoryBandwidthGBps,
                    IsWarpDevice: dx.IsWarpDevice);
            }
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            Debug.WriteLine($"[BenchmarkService] DX12 GPU bench failed, SIMD fallback: {ex.Message}");
        }

        // Fallback: CPU SIMD Vector3 — honest label (not GPU)
        int score = 0;
        double maxTempFallback = 0;

        await Task.Run(() =>
        {
            int iterations = 1000000;
            var sw = Stopwatch.StartNew();

            for (int p = 0; p < 10; p++)
            {
                ct.ThrowIfCancellationRequested();
                progress?.Report(p * 10);
                Parallel.For(0, iterations / 10, i =>
                {
                    var v = new Vector3(i, i + 1, i + 2);
                    var result = Vector3.Normalize(v);
                    _ = Vector3.Dot(result, v);
                });
            }

            sw.Stop();
            ct.ThrowIfCancellationRequested();
            score = sw.Elapsed.TotalSeconds > 0
                ? (int)(iterations / sw.Elapsed.TotalSeconds / 100000)
                : 0;
            maxTempFallback = GetGpuMaxTemp();
            progress?.Report(100);
        }, ct);

        string rating = score > 100 ? "Excellent" : score > 70 ? "Good" : score > 40 ? "Average" : "Poor";
        return new GpuBenchmarkResult(
            score,
            maxTempFallback,
            rating,
            Disclaimer: "SIMD/Vector CPU fallback — not real GPU performance. DX12 compute unavailable.");
    }

    public async Task<MemoryBenchmarkResult> RunMemoryBenchmarkAsync(IProgress<int>? progress = null, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        double readSpeed = 0, writeSpeed = 0, copySpeed = 0, latency = 0;

        await Task.Run(() =>
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                int size = GetSafeMemoryBufferSizeBytes();
                (readSpeed, writeSpeed, copySpeed, latency) = RunMemoryBenchmarkWorkload(size, progress, ct);
            }
            finally
            {
                // Drop workload frame references before compacting LOH (~544 MB) so RAM returns immediately.
                ReclaimLargeObjectHeap();
            }
        }, ct);

        ct.ThrowIfCancellationRequested();
        string rating = readSpeed > 30000 ? "Excellent" : readSpeed > 20000 ? "Good" : readSpeed > 10000 ? "Average" : "Poor";
        return new MemoryBenchmarkResult(Math.Round(readSpeed, 0), Math.Round(writeSpeed, 0), Math.Round(copySpeed, 0), Math.Round(latency, 1), rating);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (double readSpeed, double writeSpeed, double copySpeed, double latency) RunMemoryBenchmarkWorkload(
        int size, IProgress<int>? progress, CancellationToken ct)
    {
        byte[] buffer1 = new byte[size];
        ct.ThrowIfCancellationRequested();
        byte[] buffer2 = new byte[size];
        ct.ThrowIfCancellationRequested();
        var random = new Random();

        // Pre-generate random data to avoid measuring random generation time
        byte[] sourcePattern = new byte[1024 * 1024]; // 1MB pattern
        random.NextBytes(sourcePattern);
        ct.ThrowIfCancellationRequested();

        progress?.Report(5);

        // Warmup - avoid JIT compilation affecting results
        for (int i = 0; i < Math.Min(size, 1024 * 1024); i += 64)
        {
            if ((i & 0xFFFF) == 0) ct.ThrowIfCancellationRequested();
            buffer1[i] = sourcePattern[i % sourcePattern.Length];
        }

        progress?.Report(10);

        // Write Test - measure actual memory write bandwidth
        var sw = Stopwatch.StartNew();
        for (int offset = 0; offset < size; offset += sourcePattern.Length)
        {
            ct.ThrowIfCancellationRequested();
            int copyLen = Math.Min(sourcePattern.Length, size - offset);
            Buffer.BlockCopy(sourcePattern, 0, buffer1, offset, copyLen);
        }
        sw.Stop();
        ct.ThrowIfCancellationRequested();
        double writeSpeed = sw.Elapsed.TotalSeconds > 0
            ? (size / 1024.0 / 1024.0) / sw.Elapsed.TotalSeconds
            : 0;

        progress?.Report(30);

        // Read Test - sequential read with cache line optimization (64 bytes)
        sw.Restart();
        long sum = 0;
        // Use unsafe for more accurate memory read measurement
        for (int i = 0; i < buffer1.Length; i += 64)
        {
            if ((i & 0xFFFFF) == 0) ct.ThrowIfCancellationRequested();
            sum += buffer1[i];
            sum += buffer1[i + 8];
            sum += buffer1[i + 16];
            sum += buffer1[i + 24];
            sum += buffer1[i + 32];
            sum += buffer1[i + 40];
            sum += buffer1[i + 48];
            sum += buffer1[i + 56];
        }
        sw.Stop();
        ct.ThrowIfCancellationRequested();
        double readSpeed = sw.Elapsed.TotalSeconds > 0
            ? (size / 1024.0 / 1024.0) / sw.Elapsed.TotalSeconds
            : 0;

        // Prevent compiler optimization
        if (sum == long.MinValue) Console.WriteLine(sum);

        progress?.Report(60);

        // Copy Test - memory to memory bandwidth
        ct.ThrowIfCancellationRequested();
        sw.Restart();
        Buffer.BlockCopy(buffer1, 0, buffer2, 0, size);
        ct.ThrowIfCancellationRequested();
        sw.Stop();
        ct.ThrowIfCancellationRequested();
        double copySpeed = sw.Elapsed.TotalSeconds > 0
            ? (size / 1024.0 / 1024.0) / sw.Elapsed.TotalSeconds
            : 0;

        progress?.Report(80);

        // Latency Test - dependent pointer-chasing stride chain across cache lines (true DRAM latency)
        const int strideInts = 16; // 64 bytes per cache line
        int nodeCount = Math.Max(4096, Math.Min(size / 64, 524_288)); // Up to 32 MB working set (> L3 cache)
        int[] chain = BuildPointerChasingChain(nodeCount, strideInts, random, ct);

        // Warmup pointer-chasing loop
        int idx = 0;
        for (int i = 0; i < 4096; i++)
            idx = chain[idx];

        const int iterations = 500_000;
        long startTicks = Stopwatch.GetTimestamp();
        for (int i = 0; i < iterations; i++)
        {
            if ((i & 0xFFFF) == 0) ct.ThrowIfCancellationRequested();
            idx = chain[idx];
        }
        long endTicks = Stopwatch.GetTimestamp();

        // Prevent dead-code elimination
        if (idx == int.MinValue) Console.WriteLine(idx);

        double elapsedNs = (endTicks - startTicks) * 1_000_000_000.0 / Stopwatch.Frequency;
        double latency = elapsedNs / iterations; // nanoseconds per dependent DRAM access

        progress?.Report(100);
        return (readSpeed, writeSpeed, copySpeed, latency);
    }

    internal static void ReclaimLargeObjectHeap()
    {
        GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    internal static int GetSafeMemoryBufferSizeBytes()
    {
        ulong availBytes = 0;
        if (OperatingSystem.IsWindows())
        {
            try
            {
                var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
                if (GlobalMemoryStatusEx(ref mem) && mem.ullAvailPhys > 0)
                    availBytes = mem.ullAvailPhys;
            }
            catch { /* fall back to GC info */ }
        }

        if (availBytes == 0)
        {
            var gcMem = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
            if (gcMem > 0)
                availBytes = (ulong)gcMem;
        }

        return ComputeSafeMemoryBufferSizeBytes(availBytes);
    }

    internal static int ComputeSafeMemoryBufferSizeBytes(ulong availablePhysicalBytes)
    {
        const int minBytes = 32 * 1024 * 1024;  // 32 MB
        const int maxBytes = 256 * 1024 * 1024; // 256 MB
        const int mb = 1024 * 1024;

        if (availablePhysicalBytes == 0)
            return minBytes;

        // Allocate 2 buffers (buffer1 + buffer2), so keep combined footprint <= 25% of available RAM
        ulong perBufferBudget = (availablePhysicalBytes / 4) / 2;
        int clamped = (int)Math.Clamp(perBufferBudget, (ulong)minBytes, (ulong)maxBytes);
        return Math.Max(minBytes, (clamped / mb) * mb);
    }

    internal static int[] BuildPointerChasingChain(int nodeCount, int strideInts, Random random, CancellationToken ct = default)
    {
        var perm = new int[nodeCount];
        for (int i = 0; i < nodeCount; i++)
            perm[i] = i;

        // Sattolo's algorithm generates a uniformly random single cyclic permutation
        for (int i = nodeCount - 1; i > 0; i--)
        {
            if ((i & 0xFFFF) == 0) ct.ThrowIfCancellationRequested();
            int j = random.Next(i);
            (perm[i], perm[j]) = (perm[j], perm[i]);
        }

        var chain = new int[nodeCount * strideInts];
        for (int i = 0; i < nodeCount; i++)
            chain[i * strideInts] = perm[i] * strideInts;

        return chain;
    }

    private static long RunCpuWorkload(int threads, CancellationToken ct, int iterations = 100000)
    {
        long totalOps = 0;

        Parallel.For(0, threads, new ParallelOptions { MaxDegreeOfParallelism = threads, CancellationToken = ct }, threadIndex =>
        {
            long ops = 0;
            Span<byte> data = stackalloc byte[4];
            Span<byte> hash = stackalloc byte[32];

            for (int i = 0; i < iterations && !ct.IsCancellationRequested; i++)
            {
                BinaryPrimitives.WriteInt32LittleEndian(data, i);
                SHA256.TryHashData(data, hash, out _);

                double x = Math.Sin(i) * Math.Cos(i);
                double y = Math.Sqrt(Math.Abs(x) + 1);
                double z = Math.Log(y + 1);

                IsPrime(i % 10000 + 2);
                ops++;
            }

            Interlocked.Add(ref totalOps, ops);
        });

        return totalOps;
    }

    private static bool IsPrime(int n)
    {
        if (n < 2) return false;
        if (n == 2) return true;
        if (n % 2 == 0) return false;
        
        int sqrt = (int)Math.Sqrt(n);
        for (int i = 3; i <= sqrt; i += 2)
        {
            if (n % i == 0) return false;
        }
        return true;
    }
}
