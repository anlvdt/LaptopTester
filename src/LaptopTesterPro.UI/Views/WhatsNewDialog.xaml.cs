using System.Collections.Generic;
using System.Windows;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using Microsoft.Extensions.DependencyInjection;

namespace LaptopTesterPro.UI.Views;

public partial class WhatsNewDialog : Window
{
    public WhatsNewDialog(string version, IReadOnlyList<string> highlights)
    {
        InitializeComponent();
        VersionText.Text = $"v{version}";
        ItemsList.ItemsSource = highlights;
        // Window title follows language (XAML DynamicResource may not re-bind Title after load)
        try
        {
            var t = TryFindResource("WhatsNew.Title") as string;
            if (!string.IsNullOrWhiteSpace(t))
                Title = t;
        }
        catch { /* ignore */ }

        if (Owner == null && Application.Current?.MainWindow is { IsLoaded: true } mw)
            Owner = mw;
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void OpenGitHub_Click(object sender, RoutedEventArgs e)
        => UrlHelper.OpenUrl(OfficialSources.GitHubUrl);

    private void OpenFacebook_Click(object sender, RoutedEventArgs e)
        => UrlHelper.OpenUrl(OfficialSources.FacebookUrl);

    public static void ShowIfNeeded(string currentVersion, string lastSeenVersion, Action onDismissed)
    {
        if (string.IsNullOrWhiteSpace(currentVersion)) return;
        // First install / onboarding covers intro — skip What's New until user has a prior version
        if (string.IsNullOrWhiteSpace(lastSeenVersion))
        {
            onDismissed();
            return;
        }
        if (string.Equals(currentVersion, lastSeenVersion, StringComparison.OrdinalIgnoreCase))
            return;

        var highlights = GetHighlightsForVersion(currentVersion);
        var dlg = new WhatsNewDialog(currentVersion, highlights);
        try
        {
            dlg.ShowDialog();
        }
        finally
        {
            onDismissed();
        }
    }

    public static IReadOnlyList<string> GetHighlightsForVersion(string version)
    {
        var loc = TryGetLocalization();
        var isEn = string.Equals(loc?.CurrentLanguage, "en", StringComparison.OrdinalIgnoreCase);

        // Resolve: LocalizationService key → language-appropriate fallback (never force EN on VI)
        string L(string key, string vi, string en)
        {
            if (loc != null)
            {
                var s = loc.Get(key);
                if (!string.IsNullOrWhiteSpace(s) && !string.Equals(s, key, StringComparison.Ordinal))
                    return s;
            }
            return isEn ? en : vi;
        }

        return version switch
        {
            "5.1.0" => new[]
            {
                L("whatsnew.v510.1",
                    "LaptopTester 5.1.0 (GNU GPL v3.0, miễn phí 100% bởi Lê Ẩn) — Kiểm chứng chéo 2 tầng (CT-01..CT-12) cho toàn bộ 21 bài test với giải thích nguyên nhân gốc tiếng Việt/Anh đầy đủ",
                    "LaptopTester 5.1.0 (GNU GPL v3.0, 100% free & open-source by Lê Ẩn) — Dual-tier cross-verification (CT-01..CT-12) across all 21 diagnostic tests with localized Vietnamese/English root-cause explanations"),
                L("whatsnew.v510.2",
                    "Sửa banner cảnh báo quyền riêng tư/mute Micro trực tiếp và đồng bộ kiểm chứng chéo SMART đa nguồn khi chuyển ổ đĩa",
                    "Fixed live microphone privacy/mute warning banner and multi-source SMART health cross-verification across drive switches"),
                L("whatsnew.v510.3",
                    "Đồng bộ phán quyết, số liệu và ghi chú kiểm chứng chéo trên Báo cáo, JSON, Buyer Summary HTML (ẩn serial), PDF và Lịch sử; cô lập toàn bộ test tự động không còn tự mở trình duyệt",
                    "Aligned final report verdicts, counts, and cross-check notes across Report UI, JSON, Buyer Summary HTML (masked serial), PDF, and History; isolated automated tests from host side effects"),
            },
            "5.0.8" => new[]
            {
                L("whatsnew.v508.1",
                    "LaptopTester 5.0.8 (GNU GPL v3.0, miễn phí 100% bởi Lê Ẩn) — Khôi phục bộ đếm lượt kiểm tra cộng đồng trên thanh bên khi chạy WinPE có mạng (timeout ngắn 4 giây, im lặng khi offline và hiển thị ngay cả trên USB/ISO chỉ đọc)",
                    "LaptopTester 5.0.8 (GNU GPL v3.0, 100% free & open-source by Lê Ẩn) — Enabled community test counter sync in WinPE when internet is available (short 4-second timeout, silent when offline, and updates live even on read-only USB/ISO media)"),
                L("whatsnew.v508.2",
                    "Nâng cấp icon cộng đồng trên thanh bên từ glyph Segoe MDL2 sang icon vector SVG (SvgIconKind.Users) sắc nét trên mọi bản WinPE",
                    "Upgraded sidebar community badge icon from Segoe MDL2 glyph to pure WPF vector SVG (SvgIconKind.Users) for crisp rendering on every WinPE build"),
            },
            "5.0.7" => new[]
            {
                L("whatsnew.v507.1",
                    "LaptopTester 5.0.7 (GNU GPL v3.0, miễn phí 100% bởi Lê Ẩn) — Tinh gọn khoảng cách dọc Trang chủ để hiển thị trọn vẹn 3 thẻ Quy trình ở đáy khi phóng to 1080p @ 125% (không bị cắt sát mép taskbar), kèm viền đáy 1px tách bạch và Topmost cho màn hình Test điểm chết",
                    "LaptopTester 5.0.7 (GNU GPL v3.0, 100% free & open-source by Lê Ẩn) — Tightened Dashboard vertical spacing so all 3 bottom How-It-Works cards fit cleanly above the taskbar at 120% AutoFit on 1080p @ 125% DPI, plus a crisp 1px bottom window border separator and Topmost=\"True\" on the full-screen Display Test window"),
                L("whatsnew.v507.2",
                    "Diệt sạch 3 chuỗi ký tự ô vuông (▯) cuối cùng trên WinPE: sửa lỗi forceFallback trong SegoeMdl2Fallback, nâng cấp nút CameraToggleButton lên SvgIcon (Play/Stop) và gắn trực tiếp SvgText.SourceText cho các dòng trạng thái Camera, Loa, Micro, Touchpad, Pin và Ngoại hình",
                    "Eliminated the last remaining square-box tofu glyphs (▯) on WinPE: fixed forceFallback: null in SegoeMdl2Fallback, upgraded CameraToggleButton to vector SvgIcon (Play/Stop), and bound live status lines (Camera, Speaker, Microphone, Touchpad, Battery, Physical) directly to SvgText.SourceText"),
                L("whatsnew.v507.3",
                    "Tích hợp công cụ chụp toàn màn hình WinPE gồm cả taskbar (Capture-WinPE-Screen.cmd) không cần PowerShell để kiểm chứng UI đa môi trường",
                    "Bundled zero-PowerShell WinPE full-screen diagnostic capture tool (Capture-WinPE-Screen.cmd) for capturing desktop + taskbar layout verification"),
            },
            "5.0.6" => new[]
            {
                L("whatsnew.v506.1",
                    "LaptopTester 5.0.6 (GNU GPL v3.0, miễn phí 100% bởi Lê Ẩn) — Thay toàn bộ icon/emoji (✓, ✗, ⚠, ▶, ⏹, 📸, 🔒, 💡, 🤖...) sang hệ thống SVG vector thuần WPF (SvgIcon & SvgText), loại bỏ hoàn toàn lỗi ô vuông (▯) trên WinPE kể cả khi thiếu font hệ thống",
                    "LaptopTester 5.0.6 (GNU GPL v3.0, 100% free & open-source by Lê Ẩn) — Replaced all emoji & symbol icons (✓, ✗, ⚠, ▶, ⏹, 📸, 🔒, 💡, 🤖...) with a pure WPF SVG vector icon system (SvgIcon & SvgText), eliminating square-box tofu (▯) across every screen on WinPE and Windows"),
                L("whatsnew.v506.2",
                    "Gia cố phóng to & giới hạn vùng cửa sổ tránh taskbar trên WinPE: kết hợp ABM_GETTASKBARPOS, Shell_TrayWnd, DWMWA_EXTENDED_FRAME_BOUNDS và quét EnumWindows thanh topmost, kèm bước kẹp lại kích thước sau Maximize nếu bị trượt dưới taskbar",
                    "Hardened taskbar-aware window work-area clamping for WinPE: combines ABM_GETTASKBARPOS, Shell_TrayWnd, DWMWA_EXTENDED_FRAME_BOUNDS, topmost edge-bar scanning, and a post-maximize bounds clamp guard so LaptopTester never slides under WinPE taskbars"),
                L("whatsnew.v506.3",
                    "Sửa dứt điểm kẹt hộp thoại xác nhận (ConfirmDialog) thuộc MainWindow ở bài 9c và gắn AutomationId DashboardWinPeBadge trực tiếp lên TextBlock cho kiểm thử UI/UX WinPE",
                    "Fixed WinPE UI E2E owned modal dialog (ConfirmDialog) dismissal in step 9c and exposed DashboardWinPeBadge directly on its TextBlock in UIA ControlView"),
            },
            "5.0.5" => new[]
            {
                L("whatsnew.v505.1",
                    "LaptopTester 5.0.5 (GNU GPL v3.0, miễn phí 100% bởi Lê Ẩn) — Khắc phục triệt để lỗi icon/ký tự bị ô vuông (▯) trên WinPE thiếu font Segoe UI Symbol (như Anhdv Boot Premium) và bổ sung ảnh DIB BMP 32-bit chuẩn trong app-icon.ico cho thanh taskbar WinPE",
                    "LaptopTester 5.0.5 (GNU GPL v3.0, 100% free & open-source by Lê Ẩn) — Eliminated square-box (▯) symbol/glyph tofu on stripped WinPE builds missing Segoe UI Symbol (such as Anhdv Boot Premium) and rebuilt app-icon.ico with standard 32-bit DIB BMP frames for WinPE taskbar rendering"),
                L("whatsnew.v505.2",
                    "Sửa phóng to toàn màn hình bị trượt xuống dưới taskbar trên Win11PE DPI 125%: tính vùng làm việc thực tế kết hợp kích thước taskbar đang hiển thị (Shell_TrayWnd)",
                    "Fixed maximized window sliding behind the taskbar on 125% DPI Win11PE by computing effective work area from live visible Shell_TrayWnd bounds"),
                L("whatsnew.v505.3",
                    "Ổn định bộ test UI/UX tự động trên WinPE (--winpe-ui-e2e): tự động đóng hộp thoại xác nhận khi stress CPU và tăng thời gian nhận diện badge Chế độ WinPE",
                    "Stabilized built-in WinPE UI/UX E2E runner (--winpe-ui-e2e): reliably dismisses CPU stress confirmation modals and extends WinPE badge detection timeout"),
            },
            "5.0.4" => new[]
            {
                L("whatsnew.v504.1",
                    "LaptopTester 5.0.4 (GNU GPL v3.0, miễn phí 100% bởi Lê Ẩn) — Báo rõ \"Không có driver\" kèm tên thiết bị PnP và mã lỗi Windows trên Camera, Touchpad, Loa, Micro, Wi-Fi và Bluetooth khi thiếu driver (đặc biệt trên Windows sạch hoặc WinPE)",
                    "LaptopTester 5.0.4 (GNU GPL v3.0, 100% free & open-source by Lê Ẩn) — Reports missing PnP drivers clearly (\"No driver\" + device name & Windows error code) across Camera, Touchpad, Speaker, Microphone, Wi-Fi, and Bluetooth tests (especially on clean Windows or WinPE)"),
                L("whatsnew.v504.2",
                    "Sửa hiển thị Touchpad: không còn báo nhầm \"HID-compliant Driver\" khi máy chưa có driver touchpad; hiển thị rõ trạng thái thiếu driver",
                    "Fixed Touchpad status: no longer shows misleading \"HID-compliant Driver\" when no touchpad or driver is detected; clearly indicates missing driver state"),
                L("whatsnew.v504.3",
                    "Tích hợp bộ test UI/UX tự động không cần PowerShell (--winpe-ui-e2e) chạy trực tiếp trên USB cứu hộ WinPE (NHV BOOT Win10PE, Anhdv Boot Win11PE), lưu log theo từng phiên và tự động fallback --winpe-selftest",
                    "Built-in zero-PowerShell real UI/UX E2E & RAM telemetry runner (--winpe-ui-e2e) for WinPE rescue USBs (NHV BOOT Win10PE, Anhdv Boot Win11PE), with timestamped run folders and automatic --winpe-selftest fallback"),
            },
            "5.0.3" => new[]
            {
                L("whatsnew.v503.1",
                    "LaptopTester 5.0.3 (GNU GPL v3.0, miễn phí 100% bởi Lê Ẩn) — Chủ động nén và thu hồi bộ nhớ Large Object Heap (LOH) ngay sau bài Benchmark RAM và Stress Test RAM, loại bỏ đỉnh tăng RAM trên 1GB khi chạy lặp lại nhiều lần",
                    "LaptopTester 5.0.3 (GNU GPL v3.0, 100% free & open-source by Lê Ẩn) — Proactively compacts and reclaims Large Object Heap (LOH) memory immediately after Memory Benchmark and RAM Stress tests, eliminating 1GB+ transient RAM spikes across repeated runs"),
                L("whatsnew.v503.2",
                    "Dọn dẹp chắc chắn bài test RAM: các khối bộ nhớ cấp phát luôn được giải phóng kể cả khi hoàn tất bình thường, hủy giữa chừng hoặc máy ít RAM",
                    "Guaranteed RAM Stress cleanup: allocated test chunks are always cleared and trimmed on normal completion, cancellation, or low-memory conditions"),
                L("whatsnew.v503.3",
                    "Tối ưu vòng đời tài nguyên: gọi Dispose() sạch sẽ cho luồng QuickTestWizardViewModel cũ khi chuyển trang, quay về Trang chủ hoặc đóng ứng dụng",
                    "Resource hygiene: cleanly disposes legacy QuickTestWizardViewModel when navigating away, returning home, or closing the app"),
            },
            "5.0.2" => new[]
            {
                L("whatsnew.v502.1",
                    "LaptopTester 5.0.2 (GNU GPL v3.0, miễn phí 100% bởi Lê Ẩn) — Cải thiện độ chính xác đo tốc độ mạng (khóa nút lúc đang quét, nhận đúng mẫu băng thông cao) và tránh báo Đỏ oan khi ghi âm Micro trong phòng yên tĩnh",
                    "LaptopTester 5.0.2 (GNU GPL v3.0, 100% free & open-source by Lê Ẩn) — Improved network speed test reliability (prevents clicks during initial scan, accepts fast-link samples) and quiet-room Microphone captures now report Warning instead of false Failed"),
                L("whatsnew.v502.2",
                    "So sánh lịch sử gọn sạch hơn: chỉ gắn nhãn Thay đổi khi trạng thái bài test thực sự khác nhau (không còn báo thay đổi giả giữa các phiên cùng Đạt/Cảnh báo/Không đạt)",
                    "Cleaner History Compare: only flags rows as Changed when test statuses actually differ (no false Changed badges across matching Pass/Warning/Fail sessions)"),
                L("whatsnew.v502.3",
                    "Hoàn thiện giao diện & ngôn ngữ: tăng tương phản icon chế độ Sáng ở Trang chủ, đổi VI/EN cập nhật ngay Ổ cứng & Pin, đồng bộ phím tắt Cài Đặt, bỏ dấu chấm kép Chống giả, ẩn nhãn Lớp trống ở Driver và bọc dòng badge tốc độ USB",
                    "UI & localization polish: high-contrast Light-mode Home card icons, instant EN/VI Storage & Battery relocalization, synced Settings shortcut labels, single separators in Anti-Fake, hidden blank Class in Driver Health, and wrapped USB speed badges"),
            },
            "5.0.1" => new[]
            {
                L("whatsnew.v501.1",
                    "LaptopTester 5.0.1 (GNU GPL v3.0, miễn phí 100% bởi Lê Ẩn) — Thống nhất kết luận pin lỗi (linh kiện thay được) ở mức Vàng trên GuidedCheck, Báo cáo, Lịch sử và bản xuất PDF/HTML; xác nhận pin 0% cắm sạc sau 2 phút mới kết luận hỏng",
                    "LaptopTester 5.0.1 (GNU GPL v3.0, 100% free & open-source by Lê Ẩn) — Unified replaceable-battery verdicts to Fair (Yellow) across GuidedCheck, Report, History cards, and PDF/HTML exports, with 2-minute confirmation for 0%-on-AC readings"),
                L("whatsnew.v501.2",
                    "Chẩn đoán chính xác hơn: chấm công suất sạc theo dung lượng pin (không đánh lỗi oan củ sạc 45W), phân loại đúng SSD SATA vs NVMe, cảnh báo Driver Code 10/43 lỗi phần cứng và nhận diện đúng máy ảo VM",
                    "Diagnostic accuracy upgrades: capacity-aware charger grading (45W adapters no longer fail unfairly), accurate SATA vs NVMe SSD detection and speed grading, Driver Code 10/43 hardware-fault warnings, and clean VM disclosure"),
                L("whatsnew.v501.3",
                    "Nâng cấp trải nghiệm & đồng bộ UI: chuẩn hóa khóa so sánh lịch sử (GuidedCheck vs Manual), bỏ lặp tên hãng (HP HP), đồng bộ bộ đếm 21 bài test, đổi ngôn ngữ sống toàn bộ phụ đề EDID, tương phản WCAG AA trên báo cáo và chặn thu nhỏ cửa sổ quá cỡ tối thiểu",
                    "UI/UX & reliability polish: canonical History Compare matching across GuidedCheck and Manual sessions, deduplicated vendor names, consistent 21-tool count badges, live EN/VI EDID relocalization, WCAG AA report contrast, and minimum window size clamping"),
            },
            "5.0.0" => new[]
            {
                L("whatsnew.v500.1",
                    "LaptopTester 5.0.0 (GNU GPL v3.0, miễn phí 100% bởi Lê Ẩn) — Chế độ Phổ thông & Kỹ thuật viên: tự động gọn nhẹ cho người mới (WinPE tự bật đủ 22 công cụ) kèm nút đổi 1-click trên thanh trên cùng",
                    "LaptopTester 5.0.0 (GNU GPL v3.0, 100% free & open-source by Lê Ẩn) — Simple & Pro Mode: streamlined 4-tab guided mode for everyday buyers (auto Pro mode on WinPE) with 1-click shell toggle"),
                L("whatsnew.v500.2",
                    "Kiểm tra có hướng dẫn hợp nhất & Trang chủ theo tình huống: 1 nút bắt đầu duy nhất + 3 thẻ mục đích, gộp quét tự động, test ngoại vi tùy chọn, Kết luận Đèn Giao Thông và xuất PDF",
                    "Unified Guided Check & Intent-First Home: 1 clear hero CTA + 3 situation cards merging auto hardware/anti-fake/battery/SSD scan, optional peripherals, Traffic-Light Verdict, and PDF export"),
                L("whatsnew.v500.3",
                    "Chẩn đoán chính xác hơn: thống nhất phát hiện pin lỗi 0%/áp thấp trên toàn bộ app, giải thích rõ nguồn AC 0 W khi pin khóa, Báo cáo có bảng Đèn Giao Thông và nút Kiểm tra lại 1-click",
                    "Accuracy & Reliability: unified 0%/low-voltage abnormal battery detection across every screen, accurate 0 W charger diagnosis, Traffic-Light Report banner, and 1-click Retest on failed items"),
            },
            "4.1.0" => new[]
            {
                L("whatsnew.v410.1",
                    "LaptopTester 4.1.0 (GNU GPL v3.0, miễn phí 100% bởi Lê Ẩn) — Clean UI: tinh gọn Trang chủ bỏ nút trùng lặp, lưới Quy trình 2×2 hiển thị trọn vẹn trên 1280×720 và thanh tiêu đề gọn gàng hơn",
                    "LaptopTester 4.1.0 (GNU GPL v3.0, 100% free & open-source by Lê Ẩn) — Clean UI: streamlined Home dashboard without duplicate CTAs, responsive 2×2 Workflows grid with zero clipping on 1280×720, and compact shell chrome"),
                L("whatsnew.v410.2",
                    "Smarter Tracking: đồng bộ trực tiếp TestResultsStore cho Driver, Khởi động, Bản quyền Windows, Ngoại hình & Sạc, badge trạng thái trên Hub, Lưu vào Lịch sử tại Báo cáo và So sánh 2 lần gần nhất",
                    "Smarter Tracking: live TestResultsStore sync across Driver Health, Startup Audit, Windows License, Physical & Charger, hub status badges, Save to History in Report, and 1-click Compare 2 Latest"),
                L("whatsnew.v410.3",
                    "Smoother Workflows: nút Tiếp tục bước kế tiếp & thanh tiến trình trong Quy trình, đồng bộ trực tiếp Shop Checkout kèm test nhanh ngoại vi & mở báo cáo đầy đủ, và Kiểm tra thông minh trong Kiểm tra nhanh",
                    "Smoother Workflows: Continue Next Step CTA & progress bar in active workflows, Shop Checkout live sync with 1-click peripheral check & full report, and Smart Re-test in Quick Test"),
            },
            "4.0.2" => new[]
            {
                L("whatsnew.v402.1",
                    "LaptopTester 4.0.2 (GNU GPL v3.0, bởi Lê Ẩn) — bổ sung engine Win32 Video for Windows (avicap32.dll + msvfw32.dll, 100% không phụ thuộc Media Foundation) giúp mở và xem trực tiếp webcam trên Windows PE (NHV BOOT, Anhdv Boot)",
                    "LaptopTester 4.0.2 (GNU GPL v3.0, by Lê Ẩn) — added pure Win32 Video for Windows (avicap32.dll + msvfw32.dll, 100% Media Foundation-free) webcam fallback for live preview on Windows PE (NHV BOOT, Anhdv Boot)"),
                L("whatsnew.v402.2",
                    "Sửa dứt điểm lỗi phải bấm nút X 2 lần để đóng ứng dụng trên cửa sổ phóng to (WindowChrome + bù tràn viền tối đa + ShutdownMode=OnMainWindowClose)",
                    "Fixed single-click X close on maximized WindowChrome windows (eliminated resize-border hit-test overlap, added overscan margin compensation, and set ShutdownMode=OnMainWindowClose)"),
            },
            "4.0.1" => new[]
            {
                L("whatsnew.v401.1",
                    "LaptopTester 4.0.1 (GNU GPL v3.0, bởi Lê Ẩn) — thay thế 100% truy vấn System.Management (wminet_utils.dll / .NET Framework 4.0) bằng NativeWmiClient gọi trực tiếp COM IWbemLocator/wbemprox.dll, sửa triệt để lỗi không đọc được phần cứng trên Windows PE (NHV BOOT, Anhdv Boot)",
                    "LaptopTester 4.0.1 (GNU GPL v3.0, by Lê Ẩn) — 100% System.Management-free NativeWmiClient COM interop via IWbemLocator/wbemprox.dll (no wminet_utils.dll / .NET Framework 4.0), fixing hardware, battery, display, SSD SMART, and USB detection on Windows PE (NHV BOOT, Anhdv Boot)"),
                L("whatsnew.v401.2",
                    "Bổ sung fallback Win32 & Registry cho CPU, BIOS/Model, OS ProductName, trạng thái pin (GetSystemPowerStatus) và độ phân giải màn hình (EnumDisplaySettings) ngay cả khi WMI bị lược bỏ",
                    "Added Win32 & Registry fallbacks for CPU, BIOS/Model, OS ProductName, battery status (GetSystemPowerStatus), and display resolution (EnumDisplaySettings) even on minimal WinPE builds"),
                L("whatsnew.v401.3",
                    "Truy vấn MSFT_StorageReliabilityCounter trực tiếp qua DeviceId giúp đọc giờ chạy, độ mòn SSD và nhiệt độ ổn định hơn trên WinPE",
                    "Direct MSFT_StorageReliabilityCounter query by DeviceId for reliable SSD power-on hours, wear, and temperature readout on WinPE"),
            },
            "4.0.0" => new[]
            {
                L("whatsnew.v400.1",
                    "LaptopTester 4.0.0 (GNU GPL v3.0, bởi Lê Ẩn) — sửa 9 lỗi P0 chẩn đoán phần cứng: EDID, NVMe/ATA SMART, đọc tốc độ ổ cứng không cache, CPU Throttle Phase 3, pin 2-cell 7.4V, bản quyền Windows & ACPI MSDM, chọn GPU rời cho laptop hybrid",
                    "LaptopTester 4.0.0 (GNU GPL v3.0, by Lê Ẩn) — 9 P0 diagnostic accuracy fixes across EDID, NVMe/ATA SMART, unbuffered storage speed, CPU Throttle Phase 3 recovery, 2-cell 7.4V batteries, Windows license & ACPI MSDM, and discrete GPU selection"),
                L("whatsnew.v400.2",
                    "Báo cáo chuyên nghiệp: in Đen Trắng (B&W) thật cho PDF/HTML, font Lato cho WinPE, liên kết footer nhấp được và Việt/Anh hóa 100% báo cáo Stress Test Pin",
                    "Professional reports: genuine Black & White print styling for PDF/HTML, bundled Lato TTF for WinPE, clickable footer links, and 100% EN/VI localized Battery Stress reports"),
                L("whatsnew.v400.3",
                    "Hỗ trợ WinPE toàn diện (USB boot cứu hộ / media chỉ đọc) và tối ưu dung lượng gọn nhẹ hơn ~40–50% với Media Foundation camera thuần & dọn rò rỉ handle WMI/COM",
                    "First-class WinPE support (portable & read-only media fallback) plus ~40–50% smaller binary footprint with native Media Foundation webcam & WMI/COM handle cleanup"),
            },
            "3.9.3" => new[]
            {
                L("whatsnew.v393.1",
                    "LaptopTester 3.9.3 (GNU GPL v3.0, mở khóa 100%) — tối ưu giao diện responsive cho màn hình nhỏ (1280×720, DPI 125%), không còn cắt nút hoặc tràn nội dung",
                    "LaptopTester 3.9.3 (GNU GPL v3.0, 100% unlocked) — responsive layout improvements for compact displays (1280×720, 125% DPI) with zero button clipping"),
                L("whatsnew.v393.2",
                    "Chuẩn hóa dữ liệu phần cứng thực tế: lọc lỗi ảo Driver #0, cảnh báo điện áp Pin bất thường, đọc SMART SSD đầy đủ, đồng bộ tư vấn cấu hình & game",
                    "Accurate real-hardware diagnostics: filtered #0 driver false positives, abnormal low-voltage Battery alerts, full SSD SMART metrics, and unified Hardware/Game advisor"),
                L("whatsnew.v393.3",
                    "Hoàn thiện Accessibility/UIA: tên phiên duy nhất khi So sánh lịch sử, nút Mua/Bán ShopCheckout chuẩn UIA, khử dump record Anti-Fake & kiểm thử toàn diện qua agent-desktop MCP",
                    "UI Automation & accessibility polish: unique session labels for History Compare, accessible ShopCheckout mode buttons, clean Anti-Fake labels, and full headless MCP E2E verification"),
            },
            "3.9.2" => new[]
            {
                L("whatsnew.v392.1",
                    "LaptopTester 3.9.2 (GNU GPL v3.0, mở khóa 100%) — sửa toàn diện lỗi Core/UI/XAML cho âm thanh, SMART, phần cứng, stress pin và vòng đời ViewModel",
                    "LaptopTester 3.9.2 (GNU GPL v3.0, 100% unlocked) — comprehensive Core/UI/XAML audit fixes across audio, SMART, hardware, battery stress, and lifecycle safety"),
                L("whatsnew.v392.2",
                    "Nâng cấp thanh điều hướng & tab Cài đặt tương thích chuẩn UI Automation, gắn AutomationId trên 43 màn hình và sửa lỗi cắt nút/hiển thị biểu tượng",
                    "Upgraded main navigation & Settings tabs for native UI Automation, standardized AutomationIds across 43 views, and fixed layout clipping/icon rendering"),
                L("whatsnew.v392.3",
                    "Mở rộng 40 bộ unit test Core/ViewModel, thêm test Firebase Cloud Functions và bổ sung kiểm thử giao diện E2E tự động bằng agent-desktop trên Windows",
                    "Expanded 40 Core/ViewModel test suites, Firebase Cloud Functions tests, and automated headless agent-desktop Windows E2E verification"),
            },
            "3.9.1" => new[]
            {
                L("whatsnew.v391.1",
                    "LaptopTester 3.9.1 (GNU GPL v3.0, mở khóa 100%) — sửa lỗi vòng lặp vô hạn và tăng RAM liên tục khi thoát test phím trong Kiểm Tra Nhanh",
                    "LaptopTester 3.9.1 (GNU GPL v3.0, 100% unlocked) — fixed infinite loop and runaway RAM spike after exiting Keyboard Test in Quick Test"),
                L("whatsnew.v391.2",
                    "Sửa bắt sự kiện nhả phím (KeyUp) ở bước 5 Kiểm Tra Nhanh, dọn phím giữ khi dừng test và đồng bộ lock trạng thái bàn phím",
                    "Fixed Quick Test Step 5 KeyUp release forwarding, held-key cleanup on StopTest, and thread-safe keyboard state reset"),
                L("whatsnew.v391.3",
                    "Chống dồn frame Camera, gỡ đăng ký sự kiện khi rời Shop Checkout, dừng NAudio an toàn đa luồng và cập nhật UI Micro/Nhiệt độ mượt hơn",
                    "Hardened Camera frame backpressure, ShopCheckout unsubscribe on leave, thread-safe NAudio stop/dispose, coalesced mic updates, and non-blocking Temperature UI"),
            },
            "3.9.0" => new[]
            {
                L("whatsnew.v390.1",
                    "LaptopTester 3.9 (GNU GPL v3.0, mở khóa 100%) — nâng cấp toàn diện giao diện UI/UX, động cơ chẩn đoán và độ ổn định",
                    "LaptopTester 3.9 (GNU GPL v3.0, 100% unlocked) — comprehensive UI/UX, diagnostic engine, and reliability upgrade"),
                L("whatsnew.v390.2",
                    "Cảm biến user-mode cho SMART NVMe & xung CPU, sửa báo nhầm Anti-Fake/Surface, thống nhất chấm điểm và updater SHA-256 nghiêm ngặt",
                    "User-mode NVMe SMART & CPU clock fallbacks, accurate Anti-Fake/Surface detection, unified scoring, and fail-closed SHA-256 updater"),
                L("whatsnew.v390.3",
                    "Tương phản Sáng/Tối chuẩn WCAG AA, bấm mở toàn vùng ComboBox, hiệu ứng loading, vòng đời ViewModel an toàn và accessibility song ngữ",
                    "WCAG AA Light/Dark contrast, full-width ComboBox hit area, animated loading banners, lifecycle-safe ViewModels, and localized accessibility"),
            },
            "3.8.21" => new[]
            {
                L("whatsnew.v3821.1",
                    "Phiên bản mã nguồn mở GNU GPL v3.0 (mở khóa 100%) — sửa cảm biến user-mode, SMART NVMe, Anti-Fake/Surface và updater kiểm tra SHA-256",
                    "GNU GPL v3.0 open-source release (100% unlocked) — hardened sensors, NVMe SMART, Anti-Fake/Surface accuracy, and fail-closed SHA-256 updater"),
                L("whatsnew.v3821.2",
                    "Cải thiện chấm điểm Quick Test, kiểm tra sạc/pin/Wi-Fi/camera/loa và độ tin cậy báo cáo",
                    "Improved Quick Test scoring, charger/battery/Wi-Fi/camera/speaker diagnostics, and report accuracy"),
                L("whatsnew.v3821.3",
                    "Nâng cấp tương phản theme Sáng/Tối chuẩn WCAG AA, animation loading, bố cục responsive và hỗ trợ accessibility",
                    "Upgraded Light/Dark WCAG AA contrast, loading animations, responsive layouts, and accessibility"),
            },
            "3.8.20" => new[]
            {
                L("whatsnew.v3820.1",
                    "Mở nguồn GNU GPL v3.0 — 100% tính năng mở khóa, cập nhật trực tiếp từ GitHub Releases kèm kiểm tra SHA-256",
                    "Open-source GNU GPL v3.0 — 100% unlocked, direct GitHub Releases auto-updater with SHA-256 verification"),
                L("whatsnew.v3820.2",
                    "Gia cố bảo mật mở link HTTP(S), kiểm tra chữ ký số DiskSpd, lưu Settings DPAPI an toàn và tương thích Windows 11 24H2+",
                    "Hardened HTTP(S) URL handling, Authenticode-verified DiskSpd execution, atomic DPAPI Settings, and Windows 11 24H2+ WMI licensing check"),
                L("whatsnew.v3820.3",
                    "Gộp cảm biến phần cứng dùng chung, dọn rò rỉ tài nguyên và thêm nút tắt thống kê sử dụng ẩn danh trong Cài đặt",
                    "Unified hardware sensor provider, full IDisposable/async cleanup, and anonymous usage telemetry opt-out toggle in Settings"),
            },
            "3.8.19" => new[]
            {
                L("whatsnew.v3819.1",
                    "Mở nguồn theo giấy phép phi thương mại PolyForm Noncommercial 1.0.0 — mở khóa 100%, không quảng cáo, không key, không donate",
                    "Open-sourced under PolyForm Noncommercial 1.0.0 — 100% unlocked, zero ads, no license keys, no donations"),
                L("whatsnew.v3819.2",
                    "Sửa nhận diện CPU/phần cứng giả, DiskSpd parser, chọn ổ benchmark và điểm số trung thực khi bỏ qua bài test",
                    "Fixed false hardware detection, DiskSpd parsing, benchmark volume selection, and skipped-test scoring"),
                L("whatsnew.v3819.3",
                    "Cải thiện hủy RAM benchmark, xác nhận rõ khi cập nhật ứng dụng và hỗ trợ đầy đủ Windows x64 + ARM64",
                    "Improved RAM cancellation, explicit update confirmation, and Windows x64 + ARM64 builds"),
            },
            "3.8.18" => new[]
            {
                L("whatsnew.v3818.1",
                    "Mở nguồn cho cộng đồng theo giấy phép phi thương mại PolyForm Noncommercial 1.0.0",
                    "Open-sourced for the community under the PolyForm Noncommercial License 1.0.0"),
                L("whatsnew.v3818.2",
                    "Mở khóa toàn bộ tính năng — không key bản quyền, không giới hạn dùng thử",
                    "All diagnostic features unlocked — no license key and no trial limits"),
                L("whatsnew.v3818.3",
                    "Loại bỏ hoàn toàn quảng cáo, liên kết mua sắm, donate và watermark báo cáo",
                    "Removed all advertising, shopping links, donation prompts, and report watermarks"),
                L("whatsnew.v3818.4",
                    "Hoạt động hoàn toàn cục bộ, hỗ trợ BYOK AI Advisor (Groq, Cloudflare, OpenRouter, Gemini, Ollama)",
                    "Runs locally offline with optional bring-your-own-key AI Advisor (Groq, Cloudflare, OpenRouter, Gemini, Ollama)"),
                L("whatsnew.v3818.5",
                    "Hoàn toàn miễn phí cho nhu cầu cá nhân, học tập và đóng góp cộng đồng",
                    "Free for personal use, study, and community contributions (non-commercial only)"),
            },
            "3.8.17" => new[]
            {
                L("whatsnew.v3817.1",
                    "Đánh giá nguồn gốc panel từ EDID/Registry với mức độ tin cậy rõ ràng",
                    "Panel provenance assessment from EDID/Registry with explicit confidence"),
                L("whatsnew.v3817.2",
                    "Nhận diện dữ liệu màn hình máy ảo và tránh kết luận panel vật lý khi chưa đủ bằng chứng",
                    "Recognizes virtual-display data and avoids physical-panel claims without enough evidence"),
                L("whatsnew.v3817.3",
                    "Banner ảnh tĩnh có chuyển động native nhẹ và carousel chậm, tự dừng khi rê chuột",
                    "Still-image banners now use subtle native motion and a slow carousel that pauses on hover"),
                L("whatsnew.v3817.4",
                    "Tăng cường an toàn tải ảnh và vận hành chiến dịch từ máy chủ",
                    "Stronger image-delivery safety and server-managed campaign workflow"),
                L("whatsnew.v3817.5",
                    "License theo USB: Trial/Pro 1 USB, Shop 5 USB, không giới hạn máy test và có session chống dùng đồng thời",
                    "USB licensing: Trial/Pro 1 USB, Shop 5 USBs, unlimited tested machines, with concurrent-use session control"),
            },
            "3.8.16" => new[]
            {
                L("whatsnew.v3816.1",
                    "Xác minh license bằng chữ ký ECDSA P-256 chặt chẽ hơn",
                    "Stronger license verification with ECDSA P-256 signatures"),
                L("whatsnew.v3816.2",
                    "Ổn định kết nối license, Firebase validation và retry HTTP",
                    "More reliable licensing, Firebase validation, and HTTP retries"),
                L("whatsnew.v3816.3",
                    "Cải thiện accessibility và độ ổn định của giao diện",
                    "Improved accessibility and UI reliability"),
            },
            "3.8.15" => new[]
            {
                L("whatsnew.v3815.1",
                    "What's New hiển thị đúng tiếng Việt khi chọn VI",
                    "What's New shows Vietnamese when UI language is VI"),
                L("whatsnew.v3815.2",
                    "Bổ sung bản dịch đầy đủ cho các phiên bản gần đây",
                    "Full VI/EN strings for recent release notes"),
                L("whatsnew.v3815.3",
                    "Zoom-to-fit UI + fix crash khởi động (các bản trước)",
                    "Zoom-to-fit UI + startup crash fix (prior releases)"),
            },
            "3.8.14" => new[]
            {
                L("whatsnew.v3814.1",
                    "Giao diện zoom-to-fit: không phóng to quá mức, ít phải cuộn hơn",
                    "UI zoom-to-fit: no oversized scale / less scrolling"),
                L("whatsnew.v3814.2",
                    "Trang chủ và mọi màn denser theo mặc định",
                    "Home + all pages denser by default"),
                L("whatsnew.v3814.3",
                    "Kèm sửa crash khởi động (UiFontScale)",
                    "Startup crash fix (UiFontScale) included"),
            },
            "3.8.13" => new[]
            {
                L("whatsnew.v3813.1",
                    "Sửa crash khi mở app: trùng key UiFontScale",
                    "Fix crash on start: duplicate UiFontScale resource"),
                L("whatsnew.v3813.2",
                    "Bundle arm64/x64: thư mục extract đầy đủ trong dist",
                    "Proper arm64/x64 extract folders in dist"),
                L("whatsnew.v3813.3",
                    "Popup cập nhật không cắt chữ; khôi phục mutex sau update",
                    "Update dialog text wrap + mutex recovery"),
            },
            "3.8.12" => new[]
            {
                L("whatsnew.v3812.1",
                    "Popup cập nhật: chữ changelog không còn bị cắt",
                    "Update popup: text no longer clipped"),
                L("whatsnew.v3812.2",
                    "Khởi động sau update luôn được (mutex recovery)",
                    "Startup after update always works (mutex recovery)"),
                L("whatsnew.v3812.3",
                    "Auto-update tự mở lại app tin cậy hơn",
                    "Reliable auto-update restart"),
            },
            "3.8.11" => new[]
            {
                L("whatsnew.v3811.1",
                    "Sửa không mở được app: xóa mutex zombie sau update",
                    "Fix: app always starts (clear zombie mutex after update)"),
                L("whatsnew.v3811.2",
                    "Khôi phục: chạy với --force-start nếu vẫn bị chặn",
                    "Recovery: --force-start if launch still blocked"),
                L("whatsnew.v3811.3",
                    "Auto-update restart tin cậy (PowerShell)",
                    "Reliable auto-update restart (PowerShell)"),
            },
            "3.8.10" => new[]
            {
                L("whatsnew.v3810.1",
                    "Auto-update: cài xong tự mở lại bằng PowerShell tách process",
                    "Auto-update: restart via detached PowerShell (reliable)"),
                L("whatsnew.v3810.2",
                    "Log cập nhật: %TEMP%\\LaptopTester-update-apply.log",
                    "Update log: %TEMP%\\LaptopTester-update-apply.log"),
                L("whatsnew.v3810.3",
                    "Popup cập nhật bo góc + các sửa thuật toán trước đó",
                    "Rounded update dialog + prior accuracy fixes"),
            },
            "3.8.9" => new[]
            {
                L("whatsnew.v389.1",
                    "Popup cập nhật: bo góc 4 góc thật",
                    "Update dialog: true rounded corners"),
                L("whatsnew.v389.2",
                    "Sửa auto-update tự khởi động lại (từ 3.8.8)",
                    "Auto-update restart fix (from 3.8.8)"),
                L("whatsnew.v389.3",
                    "Cải thiện độ chính xác thuật toán",
                    "Algorithm accuracy improvements"),
            },
            "3.8.8" => new[]
            {
                L("whatsnew.v388.1",
                    "Sửa lỗi cập nhật: app tự mở lại sau khi cài",
                    "Fix update: app restarts after install"),
                L("whatsnew.v388.2",
                    "Log update tại logs/update-apply.log",
                    "Update log at logs/update-apply.log"),
                L("whatsnew.v388.3",
                    "Giữ các cải tiến thuật toán từ 3.8.7",
                    "Keeps algorithm improvements from 3.8.7"),
            },
            "3.8.7" => new[]
            {
                L("whatsnew.v387.1",
                    "Pin/SMART/VRAM/anti-fake chính xác hơn — không bịa health 100%",
                    "More accurate battery/SMART/VRAM/anti-fake — no invent 100% health"),
                L("whatsnew.v387.2",
                    "GPU DX12 thật + disclaimer; Shop Checkout nhanh hơn (song song)",
                    "Real DX12 GPU bench + disclaimer; faster parallel Shop Checkout"),
                L("whatsnew.v387.3",
                    "Anti-fake: ghi rõ không chứng minh 100% — vẫn cần kiểm tra vật lý",
                    "Anti-fake: not 100% proof — still verify physically"),
            },
            "3.8.6" => new[]
            {
                L("whatsnew.v386.1",
                    "Tự cập nhật: tải, cài và khởi động lại không cần bấm nút",
                    "Auto-update: download, install, and restart without clicking"),
                L("whatsnew.v386.2",
                    "Chữ lớn hơn trên màn hình độ phân giải cao / scale Windows thấp",
                    "Larger text on high-resolution / low-DPI-scaling displays"),
                L("whatsnew.v386.3",
                    "Popup cập nhật đồng bộ dark theme; tên app kèm version",
                    "Update dialog matches dark theme; app name includes version"),
            },
            "3.8.5" => new[]
            {
                L("whatsnew.v385.1",
                    "Bố cục gọn hơn trên laptop cửa hàng 720p–1080p (ít cuộn thừa)",
                    "Tighter layout on 720p–1080p shop laptops (less needless scroll)"),
                L("whatsnew.v385.2",
                    "Driver & Khởi động: chú thích mã lỗi / mức rủi ro (đã Việt hóa)",
                    "Driver & Startup: legends for error codes / risk levels"),
                L("whatsnew.v385.3",
                    "Hướng dẫn bản quyền Windows + link mua license chính hãng",
                    "Windows license guidance + genuine purchase links"),
                L("whatsnew.v385.4",
                    "Cảnh báo chỉ tải app từ nguồn chính thức GitHub (github.com/anlvdt/LaptopTester)",
                    "Download only from the official GitHub repository (github.com/anlvdt/LaptopTester)"),
                L("whatsnew.v385.5",
                    "Gợi ý trạng thái trống / đang tải thống nhất trên các màn test",
                    "Consistent empty/loading tips across test screens"),
                L("whatsnew.v385.6",
                    "Tách rõ: kích hoạt Windows vs license app LaptopTester Pro",
                    "Clear split: Windows activation vs LaptopTester Pro license"),
            },
            "3.8.4" or "3.8.3" => new[]
            {
                L("whatsnew.v384.1",
                    "Ctrl+K: bảng lệnh nhanh tới mọi test / hub",
                    "Ctrl+K command palette — jump to any test or hub"),
                L("whatsnew.v384.2",
                    "Dashboard: lộ trình gợi ý + trạng thái quét + skeleton loading",
                    "Dashboard recommended path + scan status + skeleton loading"),
                L("whatsnew.v384.3",
                    "Lịch sử & Báo cáo: empty state với bước tiếp theo rõ ràng",
                    "History & Report empty states with clear next actions"),
                L("whatsnew.v384.4",
                    "Thanh breadcrumb + nav icon khi màn hẹp",
                    "Breadcrumb status bar, responsive icon-only nav"),
                L("whatsnew.v384.5",
                    "Theme: Tối / Sáng / Theo hệ thống + hỗ trợ high-contrast",
                    "Theme: Dark / Light / System + high-contrast boost"),
            },
            _ => new[]
            {
                L("whatsnew.generic.1",
                    $"Đã cập nhật lên v{version}",
                    $"Updated to v{version}"),
                L("whatsnew.generic.2",
                    "Sửa lỗi và cải thiện hiệu năng",
                    "Bug fixes and performance improvements"),
                L("whatsnew.generic.3",
                    "Xem CHANGELOG để biết chi tiết đầy đủ",
                    "See CHANGELOG for full details"),
            }
        };
    }

    private static ILocalizationService? TryGetLocalization()
    {
        try
        {
            return App.Services?.GetService<ILocalizationService>();
        }
        catch
        {
            return null;
        }
    }
}
