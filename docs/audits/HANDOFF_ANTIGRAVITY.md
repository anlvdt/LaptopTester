# Bàn giao cho Antigravity: test toàn bộ thay đổi audit `1d9b05f` và release

| | |
|---|---|
| **Từ** | Claude Code, phiên `laptoptester-auditor` (macOS, không chạy được WPF) |
| **Cho** | Antigravity (Gemini), cần máy **Windows** có .NET 8 SDK |
| **Ngày** | 2026-12-10 |
| **Repo** | https://github.com/anlvdt/LaptopTester (`origin/main` = `1d9b05f`) |
| **Yêu cầu của Lê Ẩn** | "bàn giao toàn bộ lại cho Antigravity gemini neon test tất cả thay đổi và release" |

**Nói gọn:** 21 lỗi audit (2 P1, 9 P2, 10 P3) đã sửa trong 3 PR xếp chồng. Unit test trên CI đã xanh. Còn lại job E2E đỏ vì script E2E chưa được cập nhật cho bản thiết kế lại giao diện đã có sẵn trên `main` (mục 3.4). Việc của bạn: **viết lại phần E2E đó** (bạn có Windows để chạy thử), chạy toàn bộ test trên Windows, kiểm tra tay, rồi merge và release `5.0.1`. **Hỏi Lê Ẩn trước khi merge và trước khi release.**

---

## 1. Ba PR và thứ tự

| PR | Nhánh | Base hiện tại | Commit chính | Nội dung |
|---|---|---|---|---|
| https://github.com/anlvdt/LaptopTester/pull/3 | `claude/laptoptester-audit-1d9b05f-cec04f` | `main` | `244b637`, `8940dc9`, `b11d3a2` | Báo cáo audit, P1-01, P1-02, sửa 2 test và script E2E |
| https://github.com/anlvdt/LaptopTester/pull/4 | `claude/laptoptester-p2-fixes` | nhánh của #3 | `ac87187` + các merge từ #3 (mới nhất `5828315`) | P2-03 → P2-11 |
| https://github.com/anlvdt/LaptopTester/pull/5 | `claude/laptoptester-p3-fixes` | nhánh của #4 | `c65cfd0` + các merge từ #4 (mới nhất `30362d4`) + file này | P3-12 → P3-21 |

- Nhánh **`claude/laptoptester-p3-fixes`** chứa toàn bộ thay đổi. Test trên nhánh này là test được hết.
- Cả 3 PR đều `MERGEABLE`. `main` chưa tiến thêm kể từ khi tách nhánh.
- Mỗi PR có mô tả đầy đủ (bảng thay đổi, "Reviewer notes", "Test plan" chưa tick). Đọc chúng cùng file này.
- Báo cáo audit gốc: `docs/audits/AUDIT_1d9b05f.md` (mỗi lỗi có vị trí `file:dòng`, kịch bản hỏng, mức tin cậy).

## 2. Tình trạng CI

Lần chạy mới nhất trên #3 (commit `b11d3a2`):

| Job | Kết quả | Ghi chú |
|---|---|---|
| `build` (Build WPF Application, gồm toàn bộ unit test) | ✅ | Trước đó đỏ 1/1916 test → đã sửa, mục 3.1 |
| `cross-platform-build`, `functions` | ✅ | |
| `e2e-windows` (agent-desktop E2E) | ❌ | Qua onboarding (mục 3.2), giờ dừng ở bước 4: `Element not found (NativeId='MainNavWorkflow')` → **việc chính của bạn, mục 3.4** |

- `main` không bật bảo vệ nhánh, nên E2E đỏ không chặn merge về mặt kỹ thuật. Nhưng hãy để E2E xanh trước khi release. Workflow release có chạy test UI Automation (`MainWindowAutomation`) nhưng không chạy bộ E2E này.

- `build-wpf.yml` chỉ chạy cho PR vào `main`/`master` → #4 và #5 **chưa có check nào**, chỉ có khi đổi base sang `main`.
- `e2e-agent-desktop.yml` chạy cho PR, push và chạy tay (`release_tag` để test bản ZIP đã phát hành).

## 3. Lỗi CI: đã sửa (3.1, 3.2) và việc còn lại (3.4)

3.1 và 3.2 đã sửa trong `b11d3a2` trên nhánh của #3 và merge lên #4, #5. CI xác nhận 3.1 xanh và E2E đã qua bước onboarding.

### 3.1 Test `VerdictBands_HasFailedCritical_TrimsAndNormalizesStatus` (lỗi do P1-01, chỉ sửa test)

`src/LaptopTesterPro.Tests/Services/EvaluationServiceTests.cs` dòng ~437–445:

```csharp
["Battery"] = " failed "
...
VerdictBands.HasFailedCritical(statuses).Should().BeTrue();   // CI: found False
```

Từ P1-01, Pin là linh kiện "fixable-major" (giới hạn verdict ở Fair 74), không còn là deal-breaker. Test này chỉ cần kiểm tra việc trim/normalize chuỗi trạng thái, nên đã đổi sang một deal-breaker:

```csharp
["Storage"] = " failed "
```

Deal-breaker hiện tại: Storage, Keyboard, Hardware, Anti-Fake. Đây đúng là thay đổi chính sách, **không** sửa `VerdictBands` để test xanh. Tôi đã quét các test khác; không còn test nào giả định Pin là nghiêm trọng (CI cũng chỉ báo 1 test đỏ).

### 3.2 E2E đợi `OnboardingShopPersonaButton` (có sẵn trên `main`, không do 3 PR gây ra)

Log: `[FAIL] Timed out (10s) waiting for UI element (NativeId='OnboardingShopPersonaButton')`.

- Commit `0d4c341` (thiết kế lại Fluent 2, đã nằm trên `main` qua merge `1d9b05f`) biến onboarding thành **một màn hình duy nhất**. `src/LaptopTesterPro.UI/Views/OnboardingView.xaml` giờ chỉ có 2 AutomationId: `OnboardingView` và `OnboardingNextButton`. Nút sau (chữ "Bắt đầu ngay") gọi `SkipCommand` và vào thẳng Dashboard.
- `scripts/e2e-agent-desktop.ps1` dòng ~894–902 vẫn đi luồng cũ: Next → đợi `OnboardingShopPersonaButton` → `OnboardingBackButton` → `OnboardingSkipButton`.
- Lần chạy E2E xanh gần nhất trên `main` là 2026-12-08, trước khi bản thiết kế lại được merge.

Đã sửa script cho khớp UI mới:

```powershell
# Onboarding is a single screen now: "Start now" (OnboardingNextButton) goes straight to the dashboard
[void](Click-Target -NativeId "OnboardingNextButton")
$dashSnap = Wait-ForNode -NativeId "MainNavHome" -TimeoutSec 15
```

Đã bỏ các dòng đợi persona, click Back/Skip và `Record-VisitedView ... OnboardingView_Step1_Persona`; giữ phần kiểm tra `ShellBackButton` và ảnh `01-onboarding-step0.png`. Không còn chỗ nào trong repo dùng các ID đã mất.

Lưu ý: `OnboardingViewModel` vẫn còn logic persona (bước 0–4, `SelectPersona`) nhưng view không còn hiển thị. Đó là chuyện của bản thiết kế lại, không thuộc phạm vi lần này.

### 3.3 Nếu phải sửa thêm: đưa bản sửa lên cả 3 nhánh

```bash
git switch claude/laptoptester-audit-1d9b05f-cec04f
# sửa, commit
git switch claude/laptoptester-p2-fixes && git merge --no-edit claude/laptoptester-audit-1d9b05f-cec04f
git switch claude/laptoptester-p3-fixes && git merge --no-edit claude/laptoptester-p2-fixes
git push origin claude/laptoptester-audit-1d9b05f-cec04f claude/laptoptester-p2-fixes claude/laptoptester-p3-fixes
```

Không rebase, không force-push (các PR đang mở và đã có review history).

### 3.4 Viết lại E2E cho bản thiết kế lại (việc chính, chưa làm)

**Bối cảnh.** Commit `0d4c341` (thiết kế lại Fluent 2, đã trên `main` qua merge `1d9b05f`) đổi điều hướng, nhưng `scripts/e2e-agent-desktop.ps1` (~1500 dòng) chưa được cập nhật. Lần chạy E2E xanh cuối cùng trên `main` là 2026-12-08, trước bản thiết kế lại. Đây không phải lỗi của 3 PR audit, nhưng phải sửa để CI xanh.

**Điều hướng hiện tại của app:**

- Thanh nav chỉ còn 4 tab: `MainNavHome`, `MainNavHardware`, `MainNavReport`, `MainNavHistory`, cộng `ShellSettings`, `ShellCommandPalette`, `ShellBackButton`.
- `MainNavHardware` mở `HardwareHubView`. Trang này chứa **cả** các ô phần cứng (`HardwareHub*Tile`) **và** các ô thiết bị (`DeviceHubKeyboardTile`, `DeviceHubCameraTile`…, phần "Section 2" của `HardwareHubView.xaml`, DataContext là `DeviceHubViewModel`). Nút lọc: `ToolsFilterDevices`.
- Dashboard: chọn mục đích (`DashboardIntentBuyUsedButton`, `DashboardIntentHealthButton`, `DashboardIntentFullButton`) rồi `DashboardStartGuidedCheckButton` → **GuidedCheck**. Ngoài ra có `DashboardViewAllToolsButton` (→ HardwareHub), `DashboardQuickReportButton`, các nút nhanh `DashboardQuick{Battery,Storage,Display,Keyboard,Audio,Driver}`.
- GuidedCheck thay cho Shop Checkout, Workflow có hướng dẫn và Quick Test Wizard. Các trang `WorkflowSelection`, `ShopCheckout`, `QuickTest`, `ActiveWorkflow` vẫn còn trong code (`MainViewModel` vẫn điều hướng tới được; `WinPeSelfTestRunner` gọi `NavigateAsync(NavigationPages.WorkflowSelection)`), nhưng **không còn nút nào trên giao diện**, kể cả trong command palette.

**5 ID script dùng mà app không còn** (đã đối chiếu toàn bộ 108 ID của script với các `AutomationId` trong `src/LaptopTesterPro.UI`):

| ID | Dòng trong script | Cách sửa |
|---|---|---|
| `MainNavDevices` | ~914, ~1040, ~1118 | Bước 4: bỏ dòng này. Bước 6: thay bằng `MainNavHardware`, đợi `HardwareHubView` (hoặc `DeviceHubKeyboardTile`) thay cho `DeviceHubView` |
| `DeviceHubAntiFakeTile`, `DeviceHubBiosTile` | ~1033, ~1035 | Bỏ 2 dòng (đã test qua `HardwareHubAntiFakeTile`/`HardwareHubBiosTile` ở bước 5); đổi chú thích "12 cards" thành 10 |
| `MainNavWorkflow` | ~912, ~1126, ~1190 | Bước 4: bỏ dòng này. Bước 7: viết lại (xem dưới) |
| `DashboardQuickTestButton` | ~1210 | Bước 7c: viết lại (xem dưới) |

**Bước 7 (dòng ~1121–1235) phải viết lại.** Nó test Shop Checkout (7a), Workflow Buy Used + hủy (7b) và Quick Test Wizard (7c) qua các màn hình không còn lối vào. Đề xuất:

1. Thay bằng luồng GuidedCheck: Home → chọn một mục đích → `DashboardStartGuidedCheckButton` → đợi view GuidedCheck → chạy đến verdict → xuất/lưu History (giữ phần mở rồi hủy SaveFileDialog nếu GuidedCheck có nút xuất HTML) → quay lại. Đọc `src/LaptopTesterPro.UI/Views/GuidedCheckView.xaml` để lấy AutomationId; nếu nút quan trọng thiếu AutomationId, thêm vào XAML (chỉ thêm ID, không đổi hành vi).
2. Kiểm tra GuidedCheck có giữ được những gì 7a–7c từng phủ không: chạy chẩn đoán tự động, các bước ngoại vi có thể bỏ qua, verdict, xuất báo cáo, lưu History, hủy giữa chừng. Phần nào không còn trong sản phẩm thì bỏ khỏi E2E và ghi lại trong PR.
3. Không thêm lại nút điều hướng cho các trang cũ chỉ để E2E chạy được. Đó là quyết định sản phẩm; hỏi Lê Ẩn nếu thấy cần.

**Cách làm:**

- Làm trên nhánh của #3 (`claude/laptoptester-audit-1d9b05f-cec04f`, đã có phần sửa onboarding), rồi merge lên #4, #5 như mục 3.3.
- Build Release rồi chạy cục bộ: `./scripts/e2e-agent-desktop.ps1 -ExePath <exe> -AgentDesktopPath <agent-desktop.exe> -OutputDir e2e-artifacts`, giống bước "Run headless agent-desktop E2E suite" trong `.github/workflows/e2e-agent-desktop.yml`.
- Script có thể còn lệch ở các bước sau bước 7 (8–12) mà chỉ lộ ra khi chạy tới. Chạy hết, sửa từng chỗ.
- Khi lỗi, xem `e2e-artifacts/last-failed-snapshot.json` (cây accessibility lúc lỗi) và ảnh chụp.
- Bước cuối (12, Zero-Error Log Gate) đòi log của app không có lỗi, nên mọi exception mà luồng mới gây ra đều làm đỏ.

## 4. Chạy test trên Windows

Trên nhánh `claude/laptoptester-p3-fixes`, đúng như workflow release chạy:

```powershell
dotnet build src/LaptopTesterPro.sln -c Release
dotnet test src/LaptopTesterPro.Tests/LaptopTesterPro.Tests.csproj -c Release --no-build --filter "FullyQualifiedName!~MainWindowAutomation"
dotnet test src/LaptopTesterPro.Tests/LaptopTesterPro.Tests.csproj -c Release --no-build --filter "FullyQualifiedName~MainWindowAutomation"
```

Sau đó chạy self-test WinPE: `scripts/Run-WinPE-SelfTest.cmd`, hoặc chạy exe với `--winpe-selftest` (runner: `src/LaptopTesterPro.UI/Services/WinPeSelfTestRunner.cs`).

**Test mới thêm:**

| Test | Kiểm tra |
|---|---|
| `BatteryVerdictConsistencyTests`, `ZeroChargeConfirmationTests` | P1-01, P1-02 |
| `P2AuditFixTests`, `RelocalizationTests`, các case Auto-Fit trong `ResponsiveViewportTests` | P2 |
| `P3AuditFixTests` | P3-12, P3-14, P3-20 (gồm tính tỉ lệ tương phản WCAG) |
| `SettingsServiceDpapiTests.TryUnprotectToken_ForeignDpapiBlob_ReturnsEmptyNotCiphertext` | P3-19 |
| `GitHubStarServiceTests.ResolveOnPath_SkipsRelativeEntriesSoCurrentDirectoryIsNeverSearched` | P3-15 |

**Test đổi kỳ vọng có chủ đích** (đừng "sửa ngược" về như cũ):

- Pin hỏng không còn đỏ: `ReportServiceBuyerTests.BuyerVerdict_CriticalFailure_IsRed`, `BuyerChecklistService_CriticalFail…`, test Quick HTML trong `ScoringReportsUpdaterAuditFixTests` dùng **Storage** hỏng. History mapper kỳ vọng `verdictFair`.
- Các fixture EliteBook (`SmarterTrackingV41Tests`, `GuidedExperienceV50Tests`, `PhysicalHardwareFixesTests`) dùng `ZeroChargeTestScope` (P1-02).
- Điểm History 80 → 85 (Warning tính nửa điểm, P2-11). SATA 250 MB/s → Basic, thêm case 380 → Standard (P2-06). Mock charger dùng overload `AssessAdapter(readings, percent, capacityWh)` (P2-08). Hai test đọc mã nguồn tìm `lw`/`lh` trong `MainWindow.xaml.cs` (P2-07).
- `GitHubStarServiceTests` fallback trình duyệt: `HasStarredRepo == false` (P3-15). `V61UxPolishTests`: "Panel (BOE)" / "Tấm nền (BOE)" (P3-16). Màu báo cáo dùng `VerdictBands.ReportColorBad/Good` (P3-20). `EvaluationServiceTests` gọi thẳng `VerdictBands.ApplyCriticalFloorCap` (P3-18).

Nếu test đỏ: ghi tên + thông báo lỗi, xác định thay đổi nào gây ra (mục 5), sửa trên **nhánh của PR chứa thay đổi đó**, rồi merge lên như 3.3. Nếu không chắc lỗi do code hay do kỳ vọng test, hỏi Lê Ẩn thay vì đoán.

## 5. Từng thay đổi và cách kiểm tra tay

### PR #3 — P1

| Lỗi | Thay đổi | Kiểm tra tay |
|---|---|---|
| **P1-01** Pin hỏng: Vàng ở 3 nơi, "Không nên mua" ở 5 nơi | `VerdictBands` tách deal-breaker (Storage, Keyboard, Hardware, Anti-Fake) với fixable-major (Pin). Pin hỏng giới hạn verdict ở **Fair (74)** trên mọi đường: Quick Test/`EvaluationService`, `TestSessionReportMapper`, `ReportService` (buyer, quick), `BuyerChecklistService`, `ShopCheckoutService`, GuidedCheck, Report. `TotalScore` giữ điểm thô. | Máy có pin hỏng, phần khác tốt: GuidedCheck, file xuất, History, checklist người mua **đều** ra Fair/Vàng |
| **P1-02** Một lần đọc 0% khi cắm sạc đã báo pin hỏng | `ZeroChargeConfirmation`: chỉ báo bất thường sau **2 phút** ở 0% trên AC và không có dòng sạc. Trong lúc chờ: Warning "0% khi cắm sạc, chưa sạc — kiểm tra lại sau N phút" (key `battery.zeroChargePending`). Điện áp < 6 V vẫn báo ngay. | Máy pin 0% vừa cắm sạc: Vàng "kiểm tra lại"; chạy lại sau ≥ 2 phút vẫn 0% → Failed; pin đang sạc bình thường → xanh |

### PR #4 — P2

| Lỗi | Thay đổi | Kiểm tra tay |
|---|---|---|
| **P2-03** GuidedCheck dùng lại trạng thái cũ | `GuidedCheckViewModel.Activate()` mỗi lần quay lại; dispose khi về Home | GuidedCheck → Settings → quay lại → đổi ngôn ngữ: không lỗi, không dữ liệu cũ |
| **P2-04** Đổi ngôn ngữ không cập nhật chữ tạo trong code | `LocalizedTextTracker` dựng lại chữ khi `LanguageChanged` ở Battery, Charger, Storage, Display, AntiFake, History | Chạy từng test rồi đổi VI ↔ EN: chữ kết quả đổi theo |
| **P2-05** Tiếng Anh cứng trong Core | Cảnh báo tốc độ ổ và lỗi đối chiếu CPU của AntiFake thành key EN/VI | Chạy Storage/AntiFake ở VI: không còn câu tiếng Anh |
| **P2-06** SATA SSD "Basic" ở chỗ này, "Good" ở chỗ kia | `StorageSpeedGrading` trong Core dùng chung cho gauge và advisor | SanDisk SD6SN1M ~380 MB/s → Standard ở cả hai |
| **P2-07** Auto-Fit thích ứng hai lần, chữ mờ | `UiLayoutDensity.ResolveEffectiveLayout`: density theo kích thước sau transform, bỏ tăng font 4K khi đang scale, `Ideal` text formatting | Cửa sổ 1352×718, 960×680 @125%, 4K @100%: bố cục hợp lý, chữ sắc nét |
| **P2-08** Sạc 45 W không bao giờ đạt | Chấm công suất theo C-rate so với dung lượng pin và % hiện tại (25 W vào pin 44 Wh là đạt). Không biết dung lượng → giữ ngưỡng W cũ. | Test sạc với adapter 45 W: không bị đánh trượt vô lý |
| **P2-09** Mọi lỗi driver bị gọi là Code 28 vô hại | Code 10/43 = có thể hỏng phần cứng: điểm nặng gấp đôi, có lời khuyên riêng trong GuidedCheck, liệt kê trong báo cáo người mua | Thiết bị Code 43 (nếu có) hiện cảnh báo phần cứng |
| **P2-10** "HP HP EliteBook" | `DeviceName.Combine` / `SystemInfo.DisplayName` bỏ hãng lặp (Hewlett-Packard → HP, Dell Inc. → Dell) | Tên máy trong PDF/HTML không lặp hãng |
| **P2-11** Ba công thức điểm khác nhau | `VerdictBands.ScoreFromCounts` (Warning = nửa điểm, Skipped bỏ qua) cho History và checklist; ngưỡng đỏ GuidedCheck = `PoorMin` (40) | History và checklist cùng điểm cho cùng một phiên |

Thêm: Shop Checkout chỉ có pin bất thường (ví dụ WinPE) trước đây ra 0 điểm/Đỏ; giờ chấm phần còn lại, giữ Fair (74).

### PR #5 — P3

| Lỗi | Thay đổi | Kiểm tra tay |
|---|---|---|
| **P3-12** Ổ SATA bị nhận là NVMe | Bus SATA (BusType 11) đã xác nhận → luôn "SATA SSD" (`StorageTestService.DetectDriveType`) | Máy có SSD SATA (vd. SK hynix HFS…): hiện SATA |
| **P3-13** Không hủy được quét | `AntiFakeViewModel` / `LicenseCheckViewModel` có `Deactivate()`, gọi từ `MainViewModel.CleanupCurrentView`. Connectivity có `HasScannedOnce`. | Bắt đầu quét AntiFake/License, chuyển trang, quay lại: không treo, không ghi đè kết quả. Mở Connectivity nhiều lần trên máy không radio: chỉ quét 1 lần |
| **P3-14** Máy ảo bị báo "giả mạo, rủi ro cao" | Chỉ báo VM là thông tin, không tính vào rủi ro; `AntiFakeReport.IsVirtualMachine`; AntiFake hiện Warning "không phải máy thật"; Shop Checkout thêm dòng lưu ý thay vì Critical | Chạy trong VM (Hyper-V/VMware): Warning, không phải giả mạo |
| **P3-15** Gọi `gh` theo tên trần; ghi "đã star" khi chưa chắc | `ResolveOnPath`: chỉ tìm trong các thư mục PATH tuyệt đối. Chỉ ghi đã star khi `gh` star thành công; mở trình duyệt thì không. | Bấm Star khi không có `gh`: mở GitHub nhưng nút vẫn mời star |
| **P3-16** Tấm nền không rõ bị gọi là "LCD" | "Panel (BOE)" / "Tấm nền (BOE)" (key `display.panelWithVendor`) | Trang Display |
| **P3-17** Test không build trên macOS/Linux | `RankAdapter` chuyển sang `GpuBenchmarkService.Ranking.cs` dùng chung | — |
| **P3-18** Code chết | Xóa `IEvaluationService` (+ đăng ký DI), `AnalyzeDisplay` và helper, wrapper `ApplyCriticalFloorCap` | Build sạch là đủ |
| **P3-19** Lỗi DPAPI biến chuỗi mã hóa thành API key | Thực tế loader đã chặn sẵn; thêm `TryUnprotectToken` để không thể trả ciphertext | Copy `settings.json` từ máy khác: Settings hiện banner nhập lại key, không gửi ciphertext |
| **P3-20** Màu báo cáo không đạt WCAG AA | Màu riêng cho báo cáo `#15803D` / `#A16207` / `#B91C1C` / `#B45309` (≥ 4,9:1 trên nền trắng) cho chữ verdict, banner, màu trạng thái. Màu trên màn hình giữ nguyên. | Xuất PDF/HTML: chữ verdict đậm, dễ đọc |
| **P3-21** Cửa sổ kéo nhỏ hơn mức tối thiểu | `WM_GETMINMAXINFO` đặt `ptMinTrackSize` từ `MinWidth/MinHeight` × DPI | Kéo cửa sổ nhỏ hơn 640×360 ở 100% và 150%: bị chặn |

## 6. Merge và release (sau khi mọi thứ xanh và Lê Ẩn đồng ý)

### 6.1 Merge

1. CI #3 xanh, **kể cả E2E** → merge #3 vào `main` (merge commit, không squash, để #4/#5 không bị lệch lịch sử).
2. #4: đổi base sang `main` (`gh pr edit 4 --repo anlvdt/LaptopTester --base main`), chờ CI xanh, merge.
3. #5: làm tương tự.

### 6.2 Release

Workflow `.github/workflows/release.yml`, chạy tay trên `main`:

```bash
gh workflow run release.yml --repo anlvdt/LaptopTester --ref main -f version=5.0.1 -f changelog="$(cat changelog.txt)"
```

Workflow **tự làm hết**, không sửa số phiên bản bằng tay:

1. Kiểm tra semver.
2. `scripts/bump-version.py`: cập nhật `VERSION`, `LaptopTesterPro.UI.csproj`, `UpdateService.CurrentVersion`, thêm mục vào `CHANGELOG.md`.
3. Build, chạy test non-UI rồi test UI Automation (`MainWindowAutomation`).
4. Publish single-file self-contained cho `win-x64` và `win-arm64`, nén ZIP.
5. Quét malware bắt buộc (`scripts/scan-release-malware.ps1`, ClamAV) và tạo `SHA256SUMS.txt`. **Fail-closed:** có phát hiện hoặc lỗi là dừng, theo `docs/RELEASE_SECURITY_POLICY.md`.
6. Tạo GitHub Release `v5.0.1` (`--latest`) kèm 2 ZIP, báo cáo quét và checksum.
7. Commit `chore: release v5.0.1` và push lên `main`.

Lưu ý:

- Hiện tại là `5.0.0` (release `v5.0.0`, 2026-12-09). Đề xuất **`5.0.1`** vì chỉ sửa lỗi. Lê Ẩn chốt số phiên bản.
- `LaptopTesterPro.Core.csproj` cũng có `<Version>5.0.0</Version>` nhưng script không cập nhật. Không ảnh hưởng chạy; nếu muốn đồng bộ, báo Lê Ẩn.
- Tiêu đề release do workflow đặt là `LaptopTester v5.0.1`, không có phụ đề như các bản trước. Nếu muốn phụ đề, sửa sau bằng `gh release edit`, sau khi hỏi.
- Đọc `docs/RELEASE_SECURITY_POLICY.md` trước: không bao giờ bảo người dùng tắt Defender; mọi cảnh báo antivirus phải xử lý, không được bỏ qua.
- Sau release: chạy `e2e-agent-desktop.yml` với `release_tag=v5.0.1` để test chính bản ZIP đã phát hành.

### 6.3 Changelog đề xuất (mỗi dòng một mục, theo phong cách `CHANGELOG.md` hiện có)

```
**Battery verdict consistency**: A failed battery is now treated as a replaceable part and caps the verdict at Fair on every screen and export, instead of "Do Not Buy" in some places.
**0% on AC confirmation**: A battery reading 0% on the charger is flagged only after 2 minutes with no charge current; until then it shows "re-check in N min".
**Scoring and reports**: One score formula across History, buyer checklist and GuidedCheck; no more repeated brand names ("HP HP"); driver Code 10/43 flagged as a possible hardware fault.
**Charger and storage**: Charge power graded against the battery's capacity (45 W adapters no longer fail unfairly); SATA SSDs no longer mis-detected as NVMe or graded inconsistently.
**Language switching**: Test results, advice and History filters follow the VI/EN switch.
**Auto-Fit**: No more double scaling or blurry text on large and high-DPI screens.
**Virtual machines**: Reported as "not valid for judging a physical laptop" instead of spoofing.
**Accessibility**: PDF/HTML report verdict colors now meet WCAG AA contrast.
**Hygiene**: Safer `gh` lookup; GitHub star recorded only when it actually happens; window can no longer be resized below its minimum; AntiFake/License scans stop when you leave the page.
```

## 7. Hạn chế đã biết (không chặn release)

- **P3-13:** dịch vụ AntiFake/License không nhận token hủy; quét vẫn chạy ngầm đến hết, chỉ bỏ kết quả.
- **P3-21:** lần mở đầu vẫn canh giữa màn hình chính (chưa có handle cửa sổ lúc đó). Fix kích thước tối thiểu chưa kiểm tra trên Windows.
- **P3-14:** dòng cảnh báo VM trong Shop Checkout chỉ có tiếng Anh, như các dòng rủi ro khác ở đó.
- **P2:** rời GuidedCheck giữa chừng vẫn hủy âm thầm; VM Shop Checkout/Quick Test vẫn bị DI giữ; kết quả cũ trong `TestResultsStore` giữ ngôn ngữ cũ; lời khuyên AI không dịch lại; chưa có luật "sạc chậm ≥ 2 phút".
- **P1-02:** không tự đọc lại sau 2 phút; người dùng phải chạy lại.
- GitNexus `detect_changes` đánh giá #3 high, #4 và #5 critical, nhưng chạy trên index cũ nên chỉ để tham khảo.

## 8. Lưu ý khi sửa code

- **Giữ kiểu xuống dòng:** phần lớn file là CRLF, một số file lẫn. Kiểm tra `git diff --stat` so với `git diff --stat --ignore-cr-at-eol`: hai con số phải bằng nhau.
- **Localization:** thêm key vào **cả** `LocalizationData.En.cs` và `LocalizationData.Vi.cs` (hiện 3205 key mỗi file, không trùng).
- **GitNexus** (theo `CLAUDE.md`): chạy `impact` trước khi sửa symbol, `detect_changes` trước khi commit. Index đang cũ; chạy `node .gitnexus/run.cjs analyze` hoặc `npx gitnexus analyze` để cập nhật.
- Trên macOS/Linux, #3 và #4 báo 4 lỗi `RankAdapter` trong `GpuBenchmarkServiceTests` (P3-17, đã sửa ở #5). Trên Windows không có lỗi này.
- Commit kết thúc bằng dòng attribution của agent bạn, nếu quy ước của bạn có.

## 9. Khi nào phải dừng và hỏi Lê Ẩn

- Khi viết lại E2E mà thấy GuidedCheck thiếu một luồng quan trọng mà Shop Checkout/Workflow/Quick Test từng có (có thể là lỗi sản phẩm của bản thiết kế lại).

- Trước khi merge bất kỳ PR nào.
- Trước khi chạy workflow release (chốt số phiên bản và changelog).
- Khi một test đỏ mà không rõ lỗi do code hay do kỳ vọng test.
- Khi quét malware báo phát hiện, hoặc workflow release dừng ở bước commit/push lên `main`. Không force-push.

Báo lại Lê Ẩn khi xong: kết quả test (số qua/đỏ), kết quả kiểm tra tay, link 3 PR đã merge, link release.
