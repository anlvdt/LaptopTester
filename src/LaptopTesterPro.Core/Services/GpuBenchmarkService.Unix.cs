// Unix build stub — real GpuBenchmarkService (ComputeSharp DX12) is Windows-only.
// This stub lets the rest of the solution compile on macOS/Linux; the SIMD fallback
// path in BenchmarkService.RunGpuBenchmarkAsync runs instead (labeled honestly).
using System.Threading.Tasks;

namespace LaptopTesterPro.Core.Services;

public partial class GpuBenchmarkService
{
    public Task<DX12GpuBenchmarkResult> RunBenchmarkAsync(System.Threading.CancellationToken ct = default)
    {
        return Task.FromResult(new DX12GpuBenchmarkResult(
            "Unavailable (non-Windows)", false, 0, 0, 0, 0, "Unavailable"));
    }
}

public record DX12GpuBenchmarkResult(
    string GpuName,
    bool IsWarpDevice,
    double MatrixMultiplyGflops,
    double MemoryBandwidthGBps,
    double ComputeThroughputGops,
    int OverallScore,
    string Rating
);
