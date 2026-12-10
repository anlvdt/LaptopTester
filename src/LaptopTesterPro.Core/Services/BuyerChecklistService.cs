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
            antiFakeOk switch
            {
                true => "Cấu hình phần cứng khớp từ nhiều nguồn",
                false => "Phát hiện nghi ngờ giả mạo phần cứng",
                null => "Kiểm tra đối chiếu cấu hình phần cứng từ nhiều nguồn"
            },
            ref passCount, ref totalItems);

        // 2. Battery health
        var batteryTest = FindTest(report, "battery", "pin");
        var batteryOk = PassedIfTested(batteryTest);
        AddItem(items, "Pin > 80% sức khỏe",
            batteryTest?.Message ?? "Chưa kiểm tra",
            batteryOk,
            batteryOk switch
            {
                true => "Pin trong tình trạng tốt",
                false => "Pin đã chai đáng kể hoặc cần kiểm tra lại",
                null => "Kiểm tra mức độ chai pin và dung lượng thực tế"
            },
            ref passCount, ref totalItems);

        // 3. Storage SMART healthy
        var storageTest = FindTest(report, "storage", "smart", "disk", "ssd", "hdd", "ổ cứng");
        var storageOk = PassedIfTested(storageTest);
        AddItem(items, "Ổ cứng SMART healthy",
            storageTest?.Message ?? "Chưa kiểm tra",
            storageOk,
            storageOk switch
            {
                true => "SMART data không có lỗi",
                false => "Phát hiện bad sector, lỗi SMART hoặc wear level cao",
                null => "Kiểm tra tình trạng sức khỏe SMART của ổ cứng"
            },
            ref passCount, ref totalItems);

        // 4. System stability (no recent BSOD/WHEA)
        bool? stabilityOk = stability == null ? null : stability.StabilityScore >= VerdictBands.GoodMin;
        AddItem(items, "Hệ thống ổn định (30 ngày)",
            stability != null
                ? $"Score: {stability.StabilityScore}/100 | BSOD: {stability.BsodCount} | WHEA: {stability.WheaErrorCount}"
                : "Chưa kiểm tra",
            stabilityOk,
            stabilityOk switch
            {
                true => "Không phát hiện lỗi hệ thống nghiêm trọng",
                false => $"{stability!.BsodCount} BSOD, {stability.WheaErrorCount} WHEA errors trong {stability.ScanDays} ngày",
                null => "Kiểm tra nhật ký BSOD và lỗi phần cứng WHEA"
            },
            ref passCount, ref totalItems);

        // 5. Display - no dead pixels
        var displayTest = FindTest(report, "display", "pixel", "screen", "màn hình");
        AddItem(items, "Màn hình không dead pixel",
            displayTest?.Message ?? "Chưa kiểm tra",
            PassedIfTested(displayTest),
            "Kiểm tra dead pixel bằng 6 màu (đỏ, xanh, lam, trắng, đen, xám)",
            ref passCount, ref totalItems);

        // 6. Keyboard
        var keyboardTest = FindTest(report, "keyboard", "key", "bàn phím");
        var keyboardOk = PassedIfTested(keyboardTest);
        AddItem(items, "Bàn phím hoạt động tốt",
            keyboardTest?.Message ?? "Chưa kiểm tra",
            keyboardOk,
            keyboardOk switch
            {
                true => "Tất cả phím phản hồi bình thường",
                false => "Có phím không hoạt động hoặc phản hồi bất thường",
                null => "Kiểm tra độ phản hồi các phím bấm"
            },
            ref passCount, ref totalItems);

        // 7. WiFi/BT/USB
        var networkTests = FindTests(report, "wifi", "network", "bluetooth");
        var usbTests = FindTests(report, "usb", "port");
        var networkOk = AggregateTests(networkTests);
        var usbOk = AggregateTests(usbTests);
        bool? connectivityOk = (networkOk == null && usbOk == null)
            ? null
            : (networkOk ?? true) && (usbOk ?? true);
        AddItem(items, "WiFi/Bluetooth/USB hoạt động",
            $"WiFi/BT: {AggregateIcon(networkTests)} | USB: {AggregateIcon(usbTests)}",
            connectivityOk,
            "Kiểm tra kết nối mạng và các cổng ngoại vi",
            ref passCount, ref totalItems);

        // 8. Camera/Mic/Speaker
        var cameraTests = FindTests(report, "camera", "webcam");
        var audioTests = FindTests(report, "audio", "speaker", "mic", "loa");
        var cameraOk = AggregateTests(cameraTests);
        var audioOk = AggregateTests(audioTests);
        bool? multimediaOk = (cameraOk == null && audioOk == null)
            ? null
            : (cameraOk ?? true) && (audioOk ?? true);
        AddItem(items, "Camera/Mic/Loa hoạt động",
            $"Camera: {AggregateIcon(cameraTests)} | Audio: {AggregateIcon(audioTests)}",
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
        var chargerTest = FindTest(report, "charger", "adapter", "power", "sạc");
        var chargerOk = PassedIfTested(chargerTest);
        AddItem(items, "Sạc đúng wattage & tương thích",
            chargerTest?.Message ?? "Chưa kiểm tra",
            chargerOk,
            chargerOk switch
            {
                true => "Sạc hoạt động bình thường",
                false => "Sạc không phù hợp hoặc gặp sự cố",
                null => "Kiểm tra công suất và trạng thái bộ sạc"
            },
            ref passCount, ref totalItems);

        // 11. No overheating under stress
        var stressTest = FindTest(report, "stress", "thermal", "throttl", "nhiệt độ");
        var stressOk = PassedIfTested(stressTest);
        AddItem(items, "Không quá nhiệt khi stress test",
            stressTest?.Message ?? "Chưa kiểm tra",
            stressOk,
            stressOk switch
            {
                true => "Nhiệt độ trong ngưỡng an toàn",
                false => "Phát hiện quá nhiệt hoặc thermal throttling",
                null => "Kiểm tra nhiệt độ và hiện tượng giảm xung khi tải nặng"
            },
            ref passCount, ref totalItems);

        // 12. Panel not swapped (EDID) — AntiFake stores Component as "Panel: {name}"
        bool? panelOk = antiFake == null
            ? null
            : !antiFake.Indicators.Any(IsPanelIndicator);
        AddItem(items, "Panel màn hình chưa có dấu hiệu thay thế",
            panelOk == false ? "Phát hiện dấu hiệu thay panel" : antiFake == null ? "Chưa kiểm tra" : "Không phát hiện dấu hiệu bất thường",
            panelOk,
            "So sánh EDID manufacture date với BIOS date (chỉ mang tính tham chiếu)",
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
            encryptionOk switch
            {
                true => "Ổ đĩa không bị mã hóa — an toàn cài lại OS",
                false => "Cần recovery key sau khi cài lại Windows",
                null => "Kiểm tra trạng thái mã hóa BitLocker trên các phân vùng"
            },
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
        var testedOverallCount = report.PassedTests + report.FailedTests + report.WarningTests;
        // Same score rule as every other verdict path: Warning = half credit (P2-11).
        var overallScore = VerdictBands.ScoreFromCounts(report.PassedTests, report.WarningTests, report.FailedTests);
        bool? overallOk = testedOverallCount > 0
            ? overallScore >= VerdictBands.FairMin
            : null;
        AddItem(items, "Điểm tổng hệ thống ≥ 60%",
            testedOverallCount > 0
                ? $"{overallScore:F0}% ({report.PassedTests}/{testedOverallCount} passed)"
                : "Chưa kiểm tra",
            overallOk,
            overallOk switch
            {
                true => "Hệ thống đạt tiêu chuẩn sử dụng",
                false => "Nhiều test không đạt — cần kiểm tra kỹ",
                null => "Tổng hợp tỷ lệ đạt trên các bài kiểm tra đã chạy"
            },
            ref passCount, ref totalItems);

        var checklistScore = totalItems > 0 ? (int)Math.Round(100.0 * passCount / totalItems) : 0;
        var completionRate = items.Count > 0 ? (double)totalItems / items.Count * 100 : 0;
        // Battery is a replaceable part: a failure caps the verdict at Fair instead of "Do Not Buy".
        var hasFailedCritical =
            antiFakeOk == false ||
            storageTest?.Status == TestStatus.Failed ||
            keyboardTest?.Status == TestStatus.Failed ||
            report.TestResults.Any(r => r.Status == TestStatus.Failed && VerdictBands.IsDealBreakerTestName(r.TestName));
        var hasFailedFixableMajor =
            batteryTest?.Status == TestStatus.Failed ||
            report.TestResults.Any(r => r.Status == TestStatus.Failed && VerdictBands.IsFixableMajorTestName(r.TestName));
        var hasWarningTests =
            checklistScore < VerdictBands.GoodMin ||
            passCount < totalItems ||
            report.WarningTests > 0 ||
            report.TestResults.Any(r => r.Status == TestStatus.Warning);

        return new BuyerChecklist(
            Items: items,
            PassedCount: passCount,
            TotalCount: totalItems,
            ChecklistScore: checklistScore,
            Verdict: VerdictBands.GetVerdictKey(checklistScore, hasFailedCritical, hasWarningTests, completionRate, hasFailedFixableMajor)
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

    private static List<TestResult> FindTests(FullTestReport report, params string[] keywords)
    {
        return report.TestResults
            .Where(t => keywords.Any(k => t.TestName.Contains(k, StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }

    private static bool? PassedIfTested(TestResult? test)
    {
        if (test == null || test.Status is TestStatus.NotStarted or TestStatus.Skipped)
            return null;
        return test.Status == TestStatus.Passed;
    }

    private static bool? AggregateTests(IReadOnlyList<TestResult> tests)
    {
        bool anyTested = false;
        bool allPassed = true;
        foreach (var t in tests)
        {
            if (t.Status is TestStatus.NotStarted or TestStatus.Skipped)
                continue;
            anyTested = true;
            if (t.Status != TestStatus.Passed)
                allPassed = false;
        }
        return anyTested ? allPassed : null;
    }

    internal static bool IsPanelIndicator(SpoofingIndicator indicator) =>
        indicator.Component.StartsWith("Panel", StringComparison.OrdinalIgnoreCase)
        || indicator.Component.Equals("Display", StringComparison.OrdinalIgnoreCase);

    private static string AggregateIcon(IReadOnlyList<TestResult> tests)
    {
        var agg = AggregateTests(tests);
        return agg switch
        {
            true => "✓",
            false => "✗",
            null => "?"
        };
    }

    private static string StatusIcon(TestResult? test)
    {
        if (test == null || test.Status is TestStatus.NotStarted or TestStatus.Skipped) return "?";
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
