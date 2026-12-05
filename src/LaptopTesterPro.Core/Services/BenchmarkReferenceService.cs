namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Service cung cấp dữ liệu tham chiếu cho benchmark
/// Sử dụng HardwareReferenceDatabase làm nguồn dữ liệu
/// </summary>
public interface IBenchmarkReferenceService
{
    BenchmarkComparison? CompareBenchmark(BenchmarkTestResult result);
    CpuReferenceInfo? GetCpuReference(string cpuName);
    GpuReferenceInfo? GetGpuReference(string gpuName);
}

public class BenchmarkReferenceService : IBenchmarkReferenceService
{
    private readonly IHardwareReferenceDatabase _refDb;

    public BenchmarkReferenceService()
    {
        _refDb = new HardwareReferenceDatabase(new LocalizationService());
    }

    public BenchmarkReferenceService(IHardwareReferenceDatabase refDb)
    {
        _refDb = refDb;
    }

    public CpuReferenceInfo? GetCpuReference(string cpuName)
    {
        var cpuRef = _refDb.GetCpuReference(cpuName);
        if (cpuRef == null) return null;

        return new CpuReferenceInfo(
            cpuRef.Name,
            cpuRef.SingleCoreScore,
            cpuRef.MultiCoreScore,
            cpuRef.Tier,
            cpuRef.TdpW,
            cpuRef.ReleaseYear,
            cpuRef.Source
        );
    }

    public GpuReferenceInfo? GetGpuReference(string gpuName)
    {
        var gpuRef = _refDb.GetGpuReference(gpuName);
        if (gpuRef == null) return null;

        return new GpuReferenceInfo(
            gpuRef.Name,
            gpuRef.ExpectedScore,
            gpuRef.VramGB,
            gpuRef.Tier,
            gpuRef.TdpW,
            gpuRef.ReleaseYear,
            gpuRef.Source
        );
    }

    public BenchmarkComparison? CompareBenchmark(BenchmarkTestResult result)
    {
        var cpuRef = GetCpuReference(result.CpuName);
        var gpuRef = GetGpuReference(result.GpuName);

        // Tính phần trăm hiệu năng
        // Lưu ý: Điểm benchmark của app có thể khác thang điểm Geekbench
        // Nên chỉ so sánh tương đối, không so sánh tuyệt đối
        double singleCorePercent = 0, multiCorePercent = 0, gpuPercent = 0;
        
        if (cpuRef != null)
        {
            // Guard > 0 divisors and cap scale mismatches (> 150%)
            var rawSinglePercent = result.SingleCoreScore > 0 && cpuRef.SingleCoreScore > 0
                ? (result.SingleCoreScore / (double)cpuRef.SingleCoreScore) * 100 
                : 0;
            var rawMultiPercent = result.MultiCoreScore > 0 && cpuRef.MultiCoreScore > 0
                ? (result.MultiCoreScore / (double)cpuRef.MultiCoreScore) * 100 
                : 0;
            
            singleCorePercent = rawSinglePercent > 150 ? 100 : rawSinglePercent;
            multiCorePercent = rawMultiPercent > 150 ? 100 : rawMultiPercent;
        }
        
        if (gpuRef != null && gpuRef.ExpectedScore > 0)
        {
            var rawGpuPercent = result.GpuScore > 0 
                ? (result.GpuScore / (double)gpuRef.ExpectedScore) * 100 
                : 0;
            gpuPercent = rawGpuPercent > 150 ? 100 : rawGpuPercent;
        }

        // Xác định tier tổng thể
        var overallTier = DetermineOverallTier(cpuRef, gpuRef, singleCorePercent, gpuPercent);
        
        // Xác định use cases
        var useCases = DetermineUseCases(cpuRef, gpuRef, result);
        
        // Xác định warnings
        var warnings = DetermineWarnings(cpuRef, gpuRef, singleCorePercent, multiCorePercent, gpuPercent);

        return new BenchmarkComparison(
            CpuReference: cpuRef,
            GpuReference: gpuRef,
            SingleCorePercent: singleCorePercent,
            MultiCorePercent: multiCorePercent,
            GpuPercent: gpuPercent,
            OverallTier: overallTier,
            SuitableUseCases: useCases,
            Warnings: warnings
        );
    }

    private string DetermineOverallTier(CpuReferenceInfo? cpuRef, GpuReferenceInfo? gpuRef, double cpuPercent, double gpuPercent)
    {
        var cpuTier = cpuRef?.Tier?.ToLower() ?? "";
        var gpuTier = gpuRef?.Tier?.ToLower() ?? "";

        // Flagship tier
        if (cpuTier.Contains("flagship") || gpuTier.Contains("flagship"))
            return "Cao cấp - Flagship";
        
        // High-end tier
        if (cpuTier.Contains("high") || gpuTier.Contains("high"))
            return "Hiệu năng cao - High-End";
        
        // Gaming tier (discrete GPU)
        if (gpuRef != null && gpuRef.VramGB > 0)
            return "Gaming - Tầm trung cao";
        
        // Mid-range tier
        if (cpuTier.Contains("mid"))
            return "Tầm trung - Mid-Range";
        
        // Ultrabook tier
        if (cpuTier.Contains("ultrabook"))
            return "Ultrabook - Văn phòng";
        
        // Entry tier
        return "Cơ bản - Entry";
    }

    private List<string> DetermineUseCases(CpuReferenceInfo? cpuRef, GpuReferenceInfo? gpuRef, BenchmarkTestResult result)
    {
        var useCases = new List<string>();
        var cpuTier = cpuRef?.Tier?.ToLower() ?? "";
        var gpuTier = gpuRef?.Tier?.ToLower() ?? "";
        var hasDiscreteGpu = gpuRef != null && gpuRef.VramGB > 0;

        // Dựa vào TIER của CPU (từ reference database) thay vì điểm benchmark raw
        // Vì điểm benchmark có thể không chuẩn do nhiều yếu tố
        if (cpuTier.Contains("flagship"))
        {
            useCases.Add("Render video/3D chuyên nghiệp");
            useCases.Add("Compile code lớn, AI/ML");
            useCases.Add("Workstation chuyên nghiệp");
        }
        else if (cpuTier.Contains("high"))
        {
            useCases.Add("Chỉnh sửa video 4K");
            useCases.Add("Lập trình, IDE nặng");
            useCases.Add("Đa nhiệm nặng");
        }
        else if (cpuTier.Contains("mid"))
        {
            useCases.Add("Văn phòng chuyên nghiệp");
            useCases.Add("Lập trình web/mobile");
            useCases.Add("Chỉnh sửa ảnh, video nhẹ");
        }
        else if (cpuTier.Contains("ultrabook"))
        {
            // Ultrabook = văn phòng, di động, tiết kiệm pin
            useCases.Add("Văn phòng, Office 365");
            useCases.Add("Lập trình nhẹ, web dev");
            useCases.Add("Di động, pin lâu");
        }
        else
        {
            useCases.Add("Văn phòng cơ bản");
            useCases.Add("Lướt web, xem phim");
        }

        // Gaming capabilities - dựa vào GPU tier và VRAM
        if (hasDiscreteGpu)
        {
            if (gpuTier.Contains("flagship") || gpuTier.Contains("high"))
                useCases.Add("Gaming AAA 1080p-1440p");
            else if (gpuTier.Contains("mid"))
                useCases.Add("Gaming 1080p Medium-High");
            else
                useCases.Add("Gaming 1080p Low-Medium");
        }
        else
        {
            // GPU tích hợp
            if (gpuTier.Contains("mid"))
                useCases.Add("Gaming nhẹ, eSports 720p-1080p");
            else
                useCases.Add("Gaming rất nhẹ, eSports 720p");
        }

        return useCases.Take(4).ToList();
    }

    private List<string> DetermineWarnings(CpuReferenceInfo? cpuRef, GpuReferenceInfo? gpuRef, 
        double singleCorePercent, double multiCorePercent, double gpuPercent)
    {
        var warnings = new List<string>();

        // CPU/GPU performance warnings — ignore extreme < 15% ratios which indicate
        // a unit/scale mismatch against Geekbench references (e.g. SIMD fallback vs 3DMark/Geekbench)
        // rather than actual thermal throttling.
        if (singleCorePercent >= 15 && singleCorePercent < 70)
            warnings.Add("Hiệu năng CPU single-core thấp hơn kỳ vọng - Kiểm tra nhiệt độ và power settings");
        
        if (multiCorePercent >= 15 && multiCorePercent < 70)
            warnings.Add("Hiệu năng CPU multi-core thấp - Có thể bị thermal throttling");

        if (gpuPercent >= 15 && gpuPercent < 70)
            warnings.Add("Hiệu năng GPU thấp hơn kỳ vọng - Kiểm tra driver và nhiệt độ");

        // Integrated GPU warning
        if (gpuRef != null && gpuRef.VramGB == 0)
            warnings.Add("GPU tích hợp - Hạn chế gaming và render nặng");

        // Old hardware warning
        if (cpuRef != null && cpuRef.ReleaseYear < 2022)
            warnings.Add("CPU thế hệ cũ - Cân nhắc nâng cấp");

        return warnings;
    }
}

// Data records
public record BenchmarkTestResult(
    string CpuName,
    string GpuName,
    int SingleCoreScore,
    int MultiCoreScore,
    int GpuScore,
    double MemoryReadMBps,
    double MemoryWriteMBps
);

public record CpuReferenceInfo(
    string Name,
    int SingleCoreScore,
    int MultiCoreScore,
    string Tier,
    int TdpW,
    int ReleaseYear,
    string Source
);

public record GpuReferenceInfo(
    string Name,
    int ExpectedScore,
    int VramGB,
    string Tier,
    int TdpW,
    int ReleaseYear,
    string Source
);

public record BenchmarkComparison(
    CpuReferenceInfo? CpuReference,
    GpuReferenceInfo? GpuReference,
    double SingleCorePercent,
    double MultiCorePercent,
    double GpuPercent,
    string OverallTier,
    List<string> SuitableUseCases,
    List<string> Warnings
);
