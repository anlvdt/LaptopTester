using System.Text;
using System.Text.Json;
using LaptopTesterPro.Core.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace LaptopTesterPro.Core.Services;

public partial class ReportService
{
    private static double CalculatePassRate(FullTestReport report)
    {
        var testedCount = report.PassedTests + report.FailedTests + report.WarningTests;
        return testedCount > 0 ? (double)report.PassedTests / testedCount * 100 : 0;
    }

    /// <summary>
    /// Determine overall status based on test results
    /// UNIFIED EVALUATION LOGIC:
    /// 
    /// 1. KHÔNG ĐẠT (Failed):
    ///    - Có BẤT KỲ test nào Failed
    ///    - HOẶC tỷ lệ hoàn thành < 50% (chưa test đủ)
    /// 
    /// 2. CẦN CHÚ Ý (Warning):
    ///    - Có test Warning
    ///    - HOẶC tỷ lệ đạt < 80% (trong số đã test)
    ///    - HOẶC có test quan trọng chưa chạy
    /// 
    /// 3. ĐẠT (Passed):
    ///    - Tỷ lệ đạt >= 80%
    ///    - Không có Failed
    ///    - Đã test >= 50% các mục
    /// </summary>
    private string GetOverallStatus(FullTestReport report, double passRate)
    {
        var testedCount = report.PassedTests + report.FailedTests + report.WarningTests;
        var completionRate = report.TotalTests > 0 ? (double)testedCount / report.TotalTests * 100 : 0;
        var actualPassRate = testedCount > 0 ? (double)report.PassedTests / testedCount * 100 : 0;
        // Failed battery is a replaceable part: it lands in the Warning band, never "Failed / Do Not Buy".
        var hasFailedCritical = report.TestResults.Any(r =>
            r.Status == TestStatus.Failed && VerdictBands.IsDealBreakerTestName(r.TestName));
        var criticalNotTested = report.TestResults
            .Where(r => r.Status == TestStatus.NotStarted)
            .Any(r => VerdictBands.IsCriticalTestName(r.TestName));

        if (testedCount == 0)
            return _localization.Get("report.statusInsufficientData");
        if (hasFailedCritical)
            return _localization.Get("report.statusFailed");
        if (completionRate < VerdictBands.InsufficientCompletionPercent)
            return _localization.Get("report.statusInsufficientData");
        if (report.FailedTests > 0 || report.WarningTests > 0 || actualPassRate < VerdictBands.GoodMin || criticalNotTested)
            return _localization.Get("report.statusWarning");
        return _localization.Get("report.statusPassed");
    }

    private static string GetOverallStatusColor(FullTestReport report, double passRate, ReportPalette? palette = null)
    {
        var p = palette ?? ReportPalette.Color;
        var testedCount = report.PassedTests + report.FailedTests + report.WarningTests;
        var completionRate = report.TotalTests > 0 ? (double)testedCount / report.TotalTests * 100 : 0;
        var actualPassRate = testedCount > 0 ? (double)report.PassedTests / testedCount * 100 : 0;
        // Failed battery is a replaceable part: it lands in the Warning band, never "Failed / Do Not Buy".
        var hasFailedCritical = report.TestResults.Any(r =>
            r.Status == TestStatus.Failed && VerdictBands.IsDealBreakerTestName(r.TestName));
        var criticalNotTested = report.TestResults
            .Where(r => r.Status == TestStatus.NotStarted)
            .Any(r => VerdictBands.IsCriticalTestName(r.TestName));

        if (testedCount == 0)
            return p.IsBlackAndWhite ? p.Neutral : VerdictBands.ColorInsufficient;
        if (hasFailedCritical)
            return p.Error;
        if (completionRate < VerdictBands.InsufficientCompletionPercent)
            return p.IsBlackAndWhite ? p.Neutral : VerdictBands.ColorInsufficient;
        if (report.FailedTests > 0 || report.WarningTests > 0 || actualPassRate < VerdictBands.GoodMin || criticalNotTested)
            return p.Warning;
        return p.Success;
    }

    private static string GetStatusColor(TestStatus status, ReportPalette? palette = null)
    {
        var p = palette ?? ReportPalette.Color;
        return status switch
        {
            TestStatus.Passed => p.Success,
            TestStatus.Warning => p.Warning,
            TestStatus.Failed => p.Error,
            _ => p.Neutral
        };
    }

    private static string GetStatusIcon(TestStatus status) => status switch
    {
        TestStatus.Passed => "✓",
        TestStatus.Failed => "✗",
        TestStatus.Warning => "⚠",
        TestStatus.NotStarted => "○",
        TestStatus.Skipped => "—",
        _ => "○"
    };

    private string GetStatusTextVi(TestStatus status) => status switch
    {
        TestStatus.Passed => _localization.Get("report.passed"),
        TestStatus.Failed => _localization.Get("report.failed"),
        TestStatus.Warning => _localization.Get("report.warning"),
        TestStatus.NotStarted => _localization.Get("report.needtest"),
        TestStatus.Skipped => _localization.Get("evaluation.skipped"),
        _ => "N/A"
    };

    // Static map — avoid allocating Dictionary per row on large PDF/HTML exports
    private static readonly Dictionary<string, string> VietnameseTestNames =
        new(StringComparer.OrdinalIgnoreCase)
        {
            { "Phần Cứng", "Kiểm tra phần cứng" },
            { "Chống Giả Mạo", "Kiểm tra chống giả mạo" },
            { "Bàn Phím", "Kiểm tra bàn phím" },
            { "Touchpad", "Kiểm tra touchpad" },
            { "Màn Hình", "Kiểm tra màn hình" },
            { "Loa", "Kiểm tra loa" },
            { "Micro", "Kiểm tra microphone" },
            { "Microphone", "Kiểm tra microphone" },
            { "Camera", "Kiểm tra camera" },
            { "Cổng USB", "Kiểm tra cổng USB" },
            { "WiFi", "Kiểm tra WiFi" },
            { "Bluetooth", "Kiểm tra Bluetooth" },
            { "Ổ Cứng", "Kiểm tra ổ cứng" },
            { "RAM", "Kiểm tra RAM" },
            { "CPU Benchmark", "Đánh giá hiệu năng CPU" },
            { "GPU Benchmark", "Đánh giá hiệu năng GPU" },
            { "Nhiệt Độ", "Kiểm tra nhiệt độ" },
            { "Pin", "Kiểm tra pin" },
            { "Tình trạng Driver", "Tình trạng Driver" },
            { "Driver Health", "Tình trạng Driver" },
            { "Kiểm tra Khởi động", "Kiểm tra Khởi động" },
            { "Startup Audit", "Kiểm tra Khởi động" },
            { "Bản quyền Windows", "Bản quyền Windows" },
            { "Windows License", "Bản quyền Windows" },
            { "Kiểm tra Ngoại hình", "Kiểm tra Ngoại hình" },
            { "Physical Inspection", "Kiểm tra Ngoại hình" },
            { "Sạc & Nguồn", "Sạc & Nguồn" },
            { "Charger & Power", "Sạc & Nguồn" },
            { "BIOS / UEFI", "BIOS / UEFI" },
            { "Tương thích Game", "Tương thích Game" },
            { "Game Compatibility", "Tương thích Game" },
            { "Hardware", "Kiểm tra phần cứng" },
            { "Anti-Fake", "Kiểm tra chống giả mạo" },
            { "Keyboard", "Kiểm tra bàn phím" },
            { "Display", "Kiểm tra màn hình" },
            { "Speaker", "Kiểm tra loa" },
            { "USB Ports", "Kiểm tra cổng USB" },
            { "Storage", "Kiểm tra ổ cứng" },
            { "Temperature", "Kiểm tra nhiệt độ" },
            { "Battery", "Kiểm tra pin" },
            { "CPU Test", "Kiểm tra CPU" },
            { "GPU Test", "Kiểm tra GPU" },
            { "RAM Test", "Kiểm tra RAM" },
            { "Memory Test", "Kiểm tra bộ nhớ" },
            { "Storage Test", "Kiểm tra ổ cứng" },
            { "Disk Test", "Kiểm tra đĩa" },
            { "SSD Test", "Kiểm tra SSD" },
            { "HDD Test", "Kiểm tra HDD" },
            { "Battery Test", "Kiểm tra pin" },
            { "Temperature Test", "Kiểm tra nhiệt độ" },
            { "Keyboard Test", "Kiểm tra bàn phím" },
            { "Touchpad Test", "Kiểm tra touchpad" },
            { "Display Test", "Kiểm tra màn hình" },
            { "Dead Pixel Test", "Kiểm tra điểm chết" },
            { "Speaker Test", "Kiểm tra loa" },
            { "Audio Test", "Kiểm tra âm thanh" },
            { "Microphone Test", "Kiểm tra microphone" },
            { "Camera Test", "Kiểm tra camera" },
            { "Webcam Test", "Kiểm tra webcam" },
            { "USB Test", "Kiểm tra cổng USB" },
            { "WiFi Test", "Kiểm tra WiFi" },
            { "Bluetooth Test", "Kiểm tra Bluetooth" },
            { "Network Test", "Kiểm tra mạng" },
            { "Benchmark", "Đánh giá hiệu năng" },
            { "Stress Test", "Kiểm tra tải nặng" },
        };

    private static string GetVietnameseTestName(string testName)
    {
        if (string.IsNullOrEmpty(testName))
            return testName;

        if (VietnameseTestNames.TryGetValue(testName, out var exactMatch))
            return exactMatch;

        // Try partial match for compound names
        foreach (var mapping in VietnameseTestNames)
        {
            if (testName.Contains(mapping.Key, StringComparison.OrdinalIgnoreCase))
            {
                return mapping.Value;
            }
        }

        // Return original if no mapping found
        return testName;
    }

    private static readonly Dictionary<string, string> EnglishTestNames =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["Phần Cứng"] = "Hardware", ["Kiểm tra phần cứng"] = "Hardware",
            ["Chống Giả Mạo"] = "Anti-Fake", ["Kiểm tra chống giả mạo"] = "Anti-Fake",
            ["Bàn Phím"] = "Keyboard", ["Kiểm tra bàn phím"] = "Keyboard",
            ["Màn Hình"] = "Display", ["Kiểm tra màn hình"] = "Display",
            ["Loa"] = "Speaker", ["Kiểm tra loa"] = "Speaker",
            ["Cổng USB"] = "USB Ports", ["Kiểm tra cổng USB"] = "USB Ports",
            ["Ổ Cứng"] = "Storage", ["Kiểm tra ổ cứng"] = "Storage",
            ["Nhiệt Độ"] = "Temperature", ["Kiểm tra nhiệt độ"] = "Temperature",
            ["Pin"] = "Battery", ["Kiểm tra pin"] = "Battery",
            ["CPU Benchmark"] = "CPU Benchmark", ["GPU Benchmark"] = "GPU Benchmark",
            ["Touchpad"] = "Touchpad", ["Micro"] = "Microphone", ["Microphone"] = "Microphone", ["Kiểm tra microphone"] = "Microphone",
            ["Camera"] = "Camera", ["WiFi"] = "WiFi", ["Bluetooth"] = "Bluetooth",
            ["RAM"] = "RAM",
            ["Tình trạng Driver"] = "Driver Health", ["Driver Health"] = "Driver Health",
            ["Kiểm tra Khởi động"] = "Startup Audit", ["Startup Audit"] = "Startup Audit",
            ["Bản quyền Windows"] = "Windows License", ["Windows License"] = "Windows License",
            ["Kiểm tra Ngoại hình"] = "Physical Inspection", ["Physical Inspection"] = "Physical Inspection",
            ["Sạc & Nguồn"] = "Charger & Power", ["Charger & Power"] = "Charger & Power",
            ["BIOS / UEFI"] = "BIOS / UEFI",
            ["Tương thích Game"] = "Game Compatibility", ["Game Compatibility"] = "Game Compatibility"
        };

    private string GetLocalizedTestName(string testName)
    {
        if (_localization.CurrentLanguage != "en") return GetVietnameseTestName(testName);
        if (EnglishTestNames.TryGetValue(testName, out var localized)) return localized;

        // Most internal IDs are already English. Normalize only the redundant
        // suffix so an English report never falls back to Vietnamese copy.
        return testName.EndsWith(" Test", StringComparison.OrdinalIgnoreCase)
            ? testName[..^5]
            : testName;
    }

    private static TestStatus DetermineStatus(object? result) => result switch
    {
        null => TestStatus.NotStarted,
        bool b => b ? TestStatus.Passed : TestStatus.Failed,
        int i => i > 0 ? TestStatus.Passed : TestStatus.Failed,
        string s when s.Contains("NotStarted", StringComparison.OrdinalIgnoreCase) => TestStatus.NotStarted,
        string s when s.Contains("Skipped", StringComparison.OrdinalIgnoreCase) => TestStatus.Skipped,
        string s when s.Contains("fail", StringComparison.OrdinalIgnoreCase) => TestStatus.Failed,
        string s when s.Contains("warn", StringComparison.OrdinalIgnoreCase) => TestStatus.Warning,
        string s when s.Contains("pass", StringComparison.OrdinalIgnoreCase) => TestStatus.Passed,
        _ => TestStatus.NotStarted
    };

    private string GetResultMessage(string testName, object? result)
    {
        var notTested = _localization.Get("report.needtest");
        var skipped = _localization.Get("evaluation.skipped");
        return result switch
        {
            null => notTested,
            string s when s.Contains("NotStarted", StringComparison.OrdinalIgnoreCase) => notTested,
            string s when s.Contains("Skipped", StringComparison.OrdinalIgnoreCase) => skipped,
            string s => s,
            bool b => $"{GetLocalizedTestName(testName)}: {_localization.Get(b ? "report.passed" : "report.failed")}",
            _ => notTested
        };
    }

    private static Dictionary<string, object>? ExtractDetails(object? result)
    {
        if (result == null) return null;
        if (result is Dictionary<string, object> dict) return dict;
        return new Dictionary<string, object> { ["value"] = result };
    }

    private static string FormatRamSummary(RamInfo ram)
    {
        var parts = new List<string>
        {
            $"{ram.TotalCapacity / (1024.0 * 1024 * 1024):F0} GB"
        };
        if (!string.IsNullOrWhiteSpace(ram.MemoryType) &&
            !string.Equals(ram.MemoryType, "Unknown", StringComparison.OrdinalIgnoreCase))
            parts.Add(ram.MemoryType.Trim());
        if (ram.Speed > 0)
            parts.Add($"{ram.Speed} MT/s");
        if (ram.SlotCount > 0)
            parts.Add($"{ram.UsedSlotCount}/{ram.SlotCount} slots");

        var models = ram.Modules
            .Select(module => module.PartNumber)
            .Where(value => !string.IsNullOrWhiteSpace(value) &&
                            !string.Equals(value, "Unknown", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (models.Count > 0)
            parts.Add(string.Join(" / ", models));

        return string.Join(" • ", parts);
    }
}
