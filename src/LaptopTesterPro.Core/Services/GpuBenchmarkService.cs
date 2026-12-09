using ComputeSharp;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// GPU benchmark using ComputeSharp (MIT) — real DX12 compute shader execution.
/// Tests: Matrix multiplication (GFLOPS), Memory bandwidth (GB/s), Compute throughput.
/// Automatically falls back to WARP (CPU emulation) if no GPU available.
/// </summary>
public class GpuBenchmarkService
{
    /// <summary>
    /// Run comprehensive GPU benchmark using real DX12 compute shaders.
    /// </summary>
    public async Task<DX12GpuBenchmarkResult> RunBenchmarkAsync(CancellationToken ct = default)
    {
        return await Task.Run(() =>
        {
            string gpuName = "Unknown";
            double matrixGflops = 0;
            double bandwidthGBps = 0;
            double computeScore = 0;
            bool isWarp = false;

            try
            {
                using var device = SelectPreferredDevice();
                gpuName = device.Name;
                isWarp = !device.IsHardwareAccelerated
                    || gpuName.Contains("WARP", StringComparison.OrdinalIgnoreCase)
                    || gpuName.Contains("Basic Render", StringComparison.OrdinalIgnoreCase)
                    || gpuName.Contains("Software", StringComparison.OrdinalIgnoreCase);

                // === Test 1: Matrix Multiplication (GFLOPS) ===
                matrixGflops = BenchmarkMatrixMultiply(device, ct);
                ct.ThrowIfCancellationRequested();

                // === Test 2: Memory Bandwidth (GB/s) ===
                bandwidthGBps = BenchmarkMemoryBandwidth(device, ct);
                ct.ThrowIfCancellationRequested();

                // === Test 3: Compute Throughput Score ===
                computeScore = BenchmarkComputeThroughput(device, ct);
                ct.ThrowIfCancellationRequested();
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[GpuBenchmarkService] Error: {ex.Message}");
            }

            return CreateResult(gpuName, isWarp, matrixGflops, bandwidthGBps, computeScore);
        }, ct);
    }

    /// <summary>
    /// Quick GPU test — just matrix multiply for a fast score.
    /// </summary>
    public async Task<(string GpuName, double Gflops)> QuickBenchmarkAsync(CancellationToken ct = default)
    {
        return await Task.Run(() =>
        {
            try
            {
                using var device = SelectPreferredDevice();
                var gflops = BenchmarkMatrixMultiply(device, ct);
                return (device.Name, gflops);
            }
            catch
            {
                return ("No GPU", 0.0);
            }
        }, ct);
    }

    internal static GraphicsDevice SelectPreferredDevice()
    {
        var candidates = new List<GraphicsDevice>();
        try
        {
            foreach (var d in GraphicsDevice.QueryDevices(_ => true))
            {
                candidates.Add(d);
            }

            if (candidates.Count == 0)
                return GraphicsDevice.GetDefault();

            GraphicsDevice? best = null;
            int bestRank = int.MinValue;
            nuint bestVram = 0;

            foreach (var dev in candidates)
            {
                int rank = RankAdapter(dev.Name, dev.DedicatedMemorySize, dev.IsHardwareAccelerated);
                if (best == null || rank > bestRank || (rank == bestRank && dev.DedicatedMemorySize > bestVram))
                {
                    best = dev;
                    bestRank = rank;
                    bestVram = dev.DedicatedMemorySize;
                }
            }

            foreach (var dev in candidates)
            {
                if (!ReferenceEquals(dev, best))
                    dev.Dispose();
            }

            return best ?? GraphicsDevice.GetDefault();
        }
        catch
        {
            foreach (var dev in candidates)
            {
                try { dev.Dispose(); } catch { }
            }
            return GraphicsDevice.GetDefault();
        }
    }

    internal static int RankAdapter(string? name, nuint dedicatedMemorySize, bool isHardwareAccelerated)
    {
        var n = name ?? "";
        if (!isHardwareAccelerated ||
            n.Contains("WARP", StringComparison.OrdinalIgnoreCase) ||
            n.Contains("Microsoft Basic Render", StringComparison.OrdinalIgnoreCase) ||
            n.Contains("Software", StringComparison.OrdinalIgnoreCase))
            return -1000;

        if (n.Contains("VMware", StringComparison.OrdinalIgnoreCase) ||
            n.Contains("VirtualBox", StringComparison.OrdinalIgnoreCase) ||
            n.Contains("QEMU", StringComparison.OrdinalIgnoreCase) ||
            n.Contains("Hyper-V", StringComparison.OrdinalIgnoreCase) ||
            n.Contains("Parallels", StringComparison.OrdinalIgnoreCase))
            return 10;

        if (n.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) ||
            Regex.IsMatch(n, @"\b(?:GeForce|RTX|GTX|Quadro|Tesla|MX\d{3}|T\d{3,4})\b", RegexOptions.IgnoreCase))
            return 1000;

        if (Regex.IsMatch(n, @"\bArc\s+(?:[AB]\d{3}M?|Pro\b)", RegexOptions.IgnoreCase))
            return 1000;

        if (Regex.IsMatch(n, @"\b(?:Radeon\s+(?:RX|Pro|HD\s*\d{4}M?)|FirePro|RX\s*\d{4}[MSX]?)\b", RegexOptions.IgnoreCase) ||
            Regex.IsMatch(n, @"\bRadeon\b.*\b\d{4}[MS]\b", RegexOptions.IgnoreCase))
            return 1000;

        // Integrated GPU with large dedicated memory shouldn't beat real discrete, but ranks above 0-VRAM basic
        if (dedicatedMemorySize >= 2UL * 1024 * 1024 * 1024 &&
            !n.Contains("UHD", StringComparison.OrdinalIgnoreCase) &&
            !n.Contains("Iris", StringComparison.OrdinalIgnoreCase) &&
            !n.Contains("HD Graphics", StringComparison.OrdinalIgnoreCase) &&
            !n.Contains("Radeon(TM) Graphics", StringComparison.OrdinalIgnoreCase))
            return 500;

        return 100;
    }

    private static double BenchmarkMatrixMultiply(GraphicsDevice device, CancellationToken ct)
    {
        const int size = 512; // 512x512 matrix
        const int iterations = 5;

        try
        {
            using var bufferA = device.AllocateReadOnlyBuffer<float>(size * size);
            using var bufferB = device.AllocateReadOnlyBuffer<float>(size * size);
            using var bufferC = device.AllocateReadWriteBuffer<float>(size * size);

            // Initialize with random data
            var dataA = new float[size * size];
            var dataB = new float[size * size];
            var rng = new Random(42);
            for (int i = 0; i < dataA.Length; i++)
            {
                dataA[i] = (float)rng.NextDouble();
                dataB[i] = (float)rng.NextDouble();
            }
            bufferA.CopyFrom(dataA);
            bufferB.CopyFrom(dataB);

            // Warmup
            device.For(size * size, new MatMulShader(bufferA, bufferB, bufferC, size));

            // Benchmark
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < iterations; i++)
            {
                ct.ThrowIfCancellationRequested();
                device.For(size * size, new MatMulShader(bufferA, bufferB, bufferC, size));
            }
            sw.Stop();
            ct.ThrowIfCancellationRequested();

            if (sw.Elapsed.TotalSeconds <= 0) return 0;

            // FLOPS = 2 * N^3 * iterations / time
            double flops = 2.0 * size * size * size * iterations / sw.Elapsed.TotalSeconds;
            return flops / 1e9; // GFLOPS
        }
        catch (OperationCanceledException) { throw; }
        catch { return 0; }
    }

    private static double BenchmarkMemoryBandwidth(GraphicsDevice device, CancellationToken ct)
    {
        const int elements = 4 * 1024 * 1024; // 16MB (4M * 4 bytes)
        const int iterations = 10;

        try
        {
            using var source = device.AllocateReadOnlyBuffer<float>(elements);
            using var dest = device.AllocateReadWriteBuffer<float>(elements);

            var data = new float[elements];
            Array.Fill(data, 1.0f);
            source.CopyFrom(data);

            // Warmup
            device.For(elements, new CopyShader(source, dest));

            // Benchmark
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < iterations; i++)
            {
                ct.ThrowIfCancellationRequested();
                device.For(elements, new CopyShader(source, dest));
            }
            sw.Stop();
            ct.ThrowIfCancellationRequested();

            if (sw.Elapsed.TotalSeconds <= 0) return 0;

            // Bandwidth: read + write = 2 * size * iterations / time
            double bytes = 2.0 * elements * sizeof(float) * iterations;
            return bytes / sw.Elapsed.TotalSeconds / 1e9; // GB/s
        }
        catch (OperationCanceledException) { throw; }
        catch { return 0; }
    }

    private static double BenchmarkComputeThroughput(GraphicsDevice device, CancellationToken ct)
    {
        const int elements = 2 * 1024 * 1024; // 2M elements
        const int iterations = 5;

        try
        {
            using var buffer = device.AllocateReadWriteBuffer<float>(elements);

            var data = new float[elements];
            var rng = new Random(42);
            for (int i = 0; i < data.Length; i++) data[i] = (float)rng.NextDouble() * 100f;
            buffer.CopyFrom(data);

            // Warmup
            device.For(elements, new ComputeIntensiveShader(buffer));

            // Benchmark
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < iterations; i++)
            {
                ct.ThrowIfCancellationRequested();
                device.For(elements, new ComputeIntensiveShader(buffer));
            }
            sw.Stop();
            ct.ThrowIfCancellationRequested();

            if (sw.Elapsed.TotalSeconds <= 0) return 0;

            // Score: operations per second (each thread does ~10 FP ops)
            double ops = 10.0 * elements * iterations / sw.Elapsed.TotalSeconds;
            return ops / 1e9; // GigaOps/s
        }
        catch (OperationCanceledException) { throw; }
        catch { return 0; }
    }

    private static DX12GpuBenchmarkResult CreateResult(string gpuName, bool isWarp,
        double matrixGflops, double bandwidthGBps, double computeScore)
    {
        // Overall score weighted: Matrix 50%, Bandwidth 30%, Compute 20%
        var overall = (int)(matrixGflops * 50 + bandwidthGBps * 10 + computeScore * 20);

        var rating = overall switch
        {
            >= 5000 => "Excellent",
            >= 2000 => "Good",
            >= 500 => "Average",
            >= 100 => "Low",
            _ => "Minimal"
        };

        return new DX12GpuBenchmarkResult(
            GpuName: gpuName,
            IsWarpDevice: isWarp,
            MatrixMultiplyGflops: Math.Round(matrixGflops, 2),
            MemoryBandwidthGBps: Math.Round(bandwidthGBps, 2),
            ComputeThroughputGops: Math.Round(computeScore, 2),
            OverallScore: overall,
            Rating: rating
        );
    }
}

// ==================== COMPUTE SHADERS ====================

/// <summary>Matrix multiply: C[i] = sum(A[row,k] * B[k,col]) for k=0..size</summary>
[ThreadGroupSize(DefaultThreadGroupSizes.X)]
[GeneratedComputeShaderDescriptor]
internal readonly partial struct MatMulShader(
    ReadOnlyBuffer<float> a,
    ReadOnlyBuffer<float> b,
    ReadWriteBuffer<float> c,
    int size) : IComputeShader
{
    public void Execute()
    {
        int idx = ThreadIds.X;
        int row = idx / size;
        int col = idx % size;
        float sum = 0;
        for (int k = 0; k < size; k++)
        {
            sum += a[row * size + k] * b[k * size + col];
        }
        c[idx] = sum;
    }
}

/// <summary>Simple memory copy shader for bandwidth test.</summary>
[ThreadGroupSize(DefaultThreadGroupSizes.X)]
[GeneratedComputeShaderDescriptor]
internal readonly partial struct CopyShader(
    ReadOnlyBuffer<float> source,
    ReadWriteBuffer<float> dest) : IComputeShader
{
    public void Execute()
    {
        dest[ThreadIds.X] = source[ThreadIds.X];
    }
}

/// <summary>Compute-intensive shader: sin, cos, sqrt, fma operations.</summary>
[ThreadGroupSize(DefaultThreadGroupSizes.X)]
[GeneratedComputeShaderDescriptor]
internal readonly partial struct ComputeIntensiveShader(
    ReadWriteBuffer<float> buffer) : IComputeShader
{
    public void Execute()
    {
        int i = ThreadIds.X;
        float v = buffer[i];
        v = Hlsl.Sin(v) * Hlsl.Cos(v * 0.5f);
        v = Hlsl.Sqrt(Hlsl.Abs(v)) + 0.001f;
        v = Hlsl.Mad(v, v, Hlsl.Sin(v * 3.14159f));
        v = Hlsl.Rsqrt(Hlsl.Abs(v) + 0.001f);
        buffer[i] = v;
    }
}

// ==================== RESULT RECORD ====================

public record DX12GpuBenchmarkResult(
    string GpuName,
    bool IsWarpDevice,
    double MatrixMultiplyGflops,
    double MemoryBandwidthGBps,
    double ComputeThroughputGops,
    int OverallScore,
    string Rating
);
