using LaptopTesterPro.Core.Models;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Generates a comprehensive "Buyer's Checklist" from test results.
/// 15 automated check items inspired by Reddit used-laptop buying guides.
/// Renders as a dedicated section in PDF/HTML reports.
/// </summary>
public class BuyerChecklistService : IBuyerChecklistService
{
    /// <summary>
    /// Generate checklist from a FullTestReport + optional stability and encryption data.
    /// Each item maps to existing test results — no additional hardware tests needed.
    /// </summary>
    public BuyerChecklist GenerateChecklist(
        FullTestReport report,
        AntiFakeReport? antiFake = null,
        StabilityReport? stability = null,
        List<DriveEncryptionInfo>? encryption = null)
    {
        var items = new List<ChecklistItem>();
        int passCount = 0;
        int totalItems = 0;

        // 1. Hardware matches advertised specs (Anti-Fake)
        // Untested (null) is excluded from the score. Medium+ risk fails; Critical must not pass.
        bool? antiFakeOk = antiFake == null
            ? null
            : antiFake.OverallRisk < SpoofingRisk.Medium;
        AddItem(items, "Cấu hình khớp quảng cáo",
            antiFake != null ? $"Risk: {antiFake.OverallRisk}" : "Chưa kiểm tra",
            antiFakeOk,
            antiFakeOk == true ? "Cấu hình phần cứng khớp từ nhiều nguồn" : "Phát hiện nghi ngờ giả mạo phần cứng",
            ref passCount, ref totalItems);

        // 2. Battery health
        var batteryTest = FindTest(report, "battery", "health");
        AddItem(items, "Pin > 80% sức khỏe",
            batteryTest?.Message ?? "Chưa kiểm tra",
            PassedIfTested(batteryTest),
            batteryTest?.Status == TestStatus.Passed ? "Pin trong tình trạng tốt" : "Pin đã chai đáng kể",
            ref passCount, ref totalItems);

        // 3. Storage SMART healthy
        var storageTest = FindTest(report, "storage", "health", "smart", "disk");
        AddItem(items, "Ổ cứng SMART healthy",
            storageTest?.Message ?? "Chưa kiểm tra",
            PassedIfTested(storageTest),
            storageTest?.Status == TestStatus.Passed ? "SMART data không có lỗi" : "Phát hiện bad sector hoặc wear level cao",
            ref passCount, ref totalItems);

        // 4. System stability (no recent BSOD/WHEA)
        bool? stabilityOk = stability == null ? null : stability.StabilityScore >= VerdictBands.GoodMin;
        AddItem(items, "Hệ thống ổn định (30 ngày)",
            stability != null
                ? $"Score: {stability.StabilityScore}/100 | BSOD: {stability.BsodCount} | WHEA: {stability.WheaErrorCount}"
                : "Chưa kiểm tra",
            stabilityOk,
            stability != null && stabilityOk == false
                ? $"{stability.BsodCount} BSOD, {stability.WheaErrorCount} WHEA errors trong {stability.ScanDays} ngày"
                : "Không phát hiện lỗi hệ thống nghiêm trọng",
            ref passCount, ref totalItems);

        // 5. Display - no dead pixels
        var displayTest = FindTest(report, "display", "pixel", "screen");
        AddItem(items, "Màn hình không dead pixel",
            displayTest?.Message ?? "Chưa kiểm tra",
            PassedIfTested(displayTest),
            "Kiểm tra dead pixel bằng 6 màu (đỏ, xanh, lam, trắng, đen, xám)",
            ref passCount, ref totalItems);

        // 6. Keyboard
        var keyboardTest = FindTest(report, "keyboard", "key");
        AddItem(items, "Bàn phím hoạt động tốt",
            keyboardTest?.Message ?? "Chưa kiểm tra",
            PassedIfTested(keyboardTest),
            keyboardTest?.Status == TestStatus.Passed ? "Tất cả phím phản hồi bình thường" : "Có phím không hoạt động",
            ref passCount, ref totalItems);

        // 7. WiFi/BT/USB
        var networkTest = FindTest(report, "wifi", "network", "bluetooth");
        var usbTest = FindTest(report, "usb", "port");
        bool? connectivityOk = (networkTest == null && usbTest == null)
            ? null
            : (networkTest == null || networkTest.Status == TestStatus.Passed)
              && (usbTest == null || usbTest.Status == TestStatus.Passed);
        AddItem(items, "WiFi/Bluetooth/USB hoạt động",
            $"WiFi: {StatusIcon(networkTest)} | USB: {StatusIcon(usbTest)}",
            connectivityOk,
            "Kiểm tra kết nối mạng và các cổng ngoại vi",
            ref passCount, ref totalItems);

        // 8. Camera/Mic/Speaker
        var cameraTest = FindTest(report, "camera", "webcam");
        var audioTest = FindTest(report, "audio", "speaker", "mic");
        bool? multimediaOk = (cameraTest == null && audioTest == null)
            ? null
            : (cameraTest == null || cameraTest.Status == TestStatus.Passed)
              && (audioTest == null || audioTest.Status == TestStatus.Passed);
        AddItem(items, "Camera/Mic/Loa hoạt động",
            $"Camera: {StatusIcon(cameraTest)} | Audio: {StatusIcon(audioTest)}",
            multimediaOk,
            "Kiểm tra webcam, microphone và loa",
            ref passCount, ref totalItems);

        // 9. Touchpad
        var touchpadTest = FindTest(report, "touchpad", "trackpad");
        AddItem(items, "Touchpad phản hồi bình thường",
            touchpadTest?.Message ?? "Chưa kiểm tra",
            PassedIfTested(touchpadTest),
            "Gesture, click trái/phải, scroll hoạt động",
            ref passCount, ref totalItems);

        // 10. Charger wattage
        var chargerTest = FindTest(report, "charger", "adapter", "power");
        AddItem(items, "Sạc đúng wattage & tương thích",
            chargerTest?.Message ?? "Chưa kiểm tra",
            PassedIfTested(chargerTest),
            chargerTest?.Status == TestStatus.Passed ? "Sạc hoạt động bình thường" : "Sạc không phù hợp hoặc lỗi",
            ref passCount, ref totalItems);

        // 11. No overheating under stress
        var stressTest = FindTest(report, "stress", "thermal", "throttl");
        AddItem(items, "Không quá nhiệt khi stress test",
            stressTest?.Message ?? "Chưa kiểm tra",
            PassedIfTested(stressTest),
            stressTest?.Status == TestStatus.Passed ? "Nhiệt độ trong ngưỡng an toàn" : "Phát hiện quá nhiệt hoặc thermal throttling",
            ref passCount, ref totalItems);

        // 12. Panel not swapped (EDID) — AntiFake stores Component as "Panel: {name}"
        bool? panelOk = antiFake == null
            ? null
            : !antiFake.Indicators.Any(IsPanelIndicator);
        AddItem(items, "Panel màn hình chưa bị thay",
            panelOk == false ? "Phát hiện dấu hiệu thay panel" : antiFake == null ? "Chưa kiểm tra" : "Panel nguyên bản",
            panelOk,
            "So sánh EDID manufacture date với BIOS date",
            ref passCount, ref totalItems);

        // 13. No BitLocker encryption
        bool? encryptionOk = encryption == null
            ? null
            : !encryption.Any(e => e.IsEncrypted);
        var encryptedDrives = encryption?.Where(e => e.IsEncrypted).Select(e => e.DriveLetter).ToList();
        AddItem(items, "Không mã hóa BitLocker",
            encryption == null ? "Chưa kiểm tra"
                : encryptionOk == false ? $"Mã hóa: {string.Join(", ", encryptedDrives!)}" : "Không mã hóa",
            encryptionOk,
            encryptionOk == false
                ? "Cần recovery key sau khi cài lại Windows"
                : "Ổ đĩa không bị mã hóa — an toàn cài lại OS",
            ref passCount, ref totalItems);

        // 14. BIOS age reasonable
        bool? biosOk = antiFake == null
            ? null
            : antiFake.Indicators.All(i => !i.Component.StartsWith("BIOS", StringComparison.OrdinalIgnoreCase));
        var biosWarning = antiFake?.Indicators.FirstOrDefault(i =>
            i.Component.StartsWith("BIOS", StringComparison.OrdinalIgnoreCase));
        AddItem(items, "BIOS không quá cũ/bất thường",
            biosWarning != null ? biosWarning.Issue : antiFake == null ? "Chưa kiểm tra" : "BIOS date hợp lý",
            biosOk,
            "So sánh BIOS release date với CPU generation",
            ref passCount, ref totalItems);

        // 15. Overall system score — only counted when tests actually ran
        bool? overallOk = report.TotalTests > 0
            ? (double)report.PassedTests / report.TotalTests * 100 >= VerdictBands.FairMin
            : null;
        var overallScore = report.TotalTests > 0
            ? (double)report.PassedTests / report.TotalTests * 100
            : 0;
        AddItem(items, "Điểm tổng hệ thống ≥ 60%",
            report.TotalTests > 0
                ? $"{overallScore:F0}% ({report.PassedTests}/{report.TotalTests} passed)"
                : "Chưa kiểm tra",
            overallOk,
            overallOk == true
                ? "Hệ thống đạt tiêu chuẩn sử dụng"
                : "Nhiều test không đạt — cần kiểm tra kỹ",
            ref passCount, ref totalItems);

        var checklistScore = totalItems > 0 ? (int)Math.Round(100.0 * passCount / totalItems) : 0;

        return new BuyerChecklist(
            Items: items,
            PassedCount: passCount,
            TotalCount: totalItems,
            ChecklistScore: checklistScore,
            Verdict: VerdictBands.GetVerdictKey(checklistScore, hasFailedCritical: false, hasWarningTests: checklistScore < VerdictBands.GoodMin)
        );
    }

    /// <summary>
    /// Find a test result by matching any of the keywords in TestName (case-insensitive).
    /// </summary>
    private static TestResult? FindTest(FullTestReport report, params string[] keywords)
    {
        return report.TestResults.FirstOrDefault(t =>
            keywords.Any(k => t.TestName.Contains(k, StringComparison.OrdinalIgnoreCase)));
    }

    private static bool? PassedIfTested(TestResult? test) =>
        test == null ? null : test.Status == TestStatus.Passed;

    internal static bool IsPanelIndicator(SpoofingIndicator indicator) =>
        indicator.Component.StartsWith("Panel", StringComparison.OrdinalIgnoreCase)
        || indicator.Component.Equals("Display", StringComparison.OrdinalIgnoreCase);

    private static string StatusIcon(TestResult? test)
    {
        if (test == null) return "?";
        return test.Status == TestStatus.Passed ? "✓" : "✗";
    }

    private static void AddItem(List<ChecklistItem> items, string name, string detail,
        bool? passed, string note, ref int passCount, ref int totalItems)
    {
        items.Add(new ChecklistItem(name, detail, passed == true, note));
        if (passed is null) return; // untested — shown, not scored
        totalItems++;
        if (passed == true) passCount++;
    }
}

// ==================== RECORDS ====================

public record BuyerChecklist(
    List<ChecklistItem> Items,
    int PassedCount,
    int TotalCount,
    int ChecklistScore,
    string Verdict
);

public record ChecklistItem(
    string Name,
    string Detail,
    bool Passed,
    string Note
);
