# Tasks — Audit & Standards Compliance

## Implementation Plan

Các tasks được sắp xếp theo severity: Critical → High → Medium → Low. Mỗi task độc lập và có thể implement riêng lẻ.

---

## Phase 1: Critical Fixes

### Task 1: Xóa debug log files khỏi production code

**Ref**: Design C-01  
**Files**: `BatteryTestService.cs`  
**Effort**: Small

- [x] Xóa `Log()` helper function trong `DetectInstalledApps()`
- [x] Xóa tất cả `File.AppendAllText("app_debug.txt", ...)` calls
- [x] Xóa `_dbgPath` variable và tất cả `File.AppendAllText(_dbgPath, ...)` trong `StartStressTestAsync()`
- [x] Thay các log calls bằng `System.Diagnostics.Debug.WriteLine(...)` nếu cần giữ debug info
- [x] Verify không còn file I/O nào trong hot paths

---

### Task 2: Fix silent exception swallowing

**Ref**: Design C-02  
**Files**: `BatteryTestService.cs`, `UrlHelper.cs`  
**Effort**: Small

- [x] Tìm tất cả `catch { }` và `catch (Exception) { }` không có logging
- [x] Thay bằng `catch (Exception ex) { Debug.WriteLine($"[ClassName.MethodName] {ex.Message}"); }`
- [x] Với `UrlHelper.cs`: thêm fallback UI feedback khi URL open fails (MessageBox với URL để user copy)
- [x] Giữ nguyên các `catch (OperationCanceledException)` — đây là intentional

### Task 2b: Fix remaining silent catch blocks trong BatteryTestService

**Ref**: Design C-02  
**Files**: `BatteryTestService.cs`  
**Effort**: Small

Còn lại các `catch { }` chưa có logging trong các paths quan trọng:

- [x] Line ~1070: `SetForegroundWindow` helper — thêm `Debug.WriteLine($"[BatteryTestService.SetForeground] {ex.Message}")`
- [x] Line ~1286: keybd_event trong Office workload — thêm `Debug.WriteLine($"[BatteryTestService.OfficeWorkload] keybd_event: {ex.Message}")`
- [x] Line ~2050: `RunPowercfgQuery` — thêm `Debug.WriteLine($"[BatteryTestService.RunPowercfg] {ex.Message}")`
- [x] Line ~2068: `ParseDcTimeoutMinutes` — thêm `Debug.WriteLine($"[BatteryTestService.ParseDcTimeout] {ex.Message}")`
- [x] Line ~2197: `UnmuteSystemVolume` — thêm `Debug.WriteLine($"[BatteryTestService.UnmuteVolume] {ex.Message}")`
- [x] Giữ nguyên `catch { }` cho `File.Delete`, `thread.Join`, `Thread.BeginThreadAffinity` — đây là acceptable cleanup patterns
- _Requirements: REQ-9.4_

### Task 2c: Fix remaining silent catch blocks trong workload paths

**Ref**: Design C-02  
**Files**: `BatteryTestService.cs`  
**Effort**: Small

Còn lại các `catch { }` trong WMI queries và workload paths chưa có logging:

- [x] Line ~386: WMI `BatteryStatus` ChargeRate query trong `GetBatteryInfo()` — thêm `Debug.WriteLine($"[BatteryTestService.GetBatteryInfo] WMI ChargeRate: {ex.Message}")`
- [x] Line ~500: WMI `BatteryStatus` DischargeRate query trong `MonitorBatteryDrain()` — thêm `Debug.WriteLine($"[BatteryTestService.MonitorDrain] WMI DischargeRate: {ex.Message}")`
- [x] Line ~1456: Browser workload loop catch — thêm `Debug.WriteLine($"[BatteryTestService.BrowserWorkload] {ex.Message}")`
- [x] Line ~1491: Office workload file I/O catch — thêm `Debug.WriteLine($"[BatteryTestService.OfficeWorkload] File I/O: {ex.Message}")`
- [x] Line ~1515: YouTube workload `StartTrackedProcess` catch — thêm `Debug.WriteLine($"[BatteryTestService.YouTubeWorkload] {ex.Message}")`
- [x] Line ~1627: WiFi WMI query catch trong `AutoConfigureForTest()` — thêm `Debug.WriteLine($"[BatteryTestService.AutoConfigure] WiFi WMI: {ex.Message}")`
- [x] Line ~1666: Bluetooth WMI query catch trong `AutoConfigureForTest()` — thêm `Debug.WriteLine($"[BatteryTestService.AutoConfigure] BT WMI: {ex.Message}")`
- [x] Line ~1670: Outer catch trong `AutoConfigureForTest()` — thêm `Debug.WriteLine($"[BatteryTestService.AutoConfigure] {ex.Message}")`
- [x] Lines ~2085, ~2107: Inner `catch { }` trong `SaveSystemSettings()` (power plan GUID, brightness WMI) — thêm `Debug.WriteLine` logging
- [x] Line ~2146: Inner `catch { }` trong `RestoreSystemSettings()` (brightness WMI) — thêm `Debug.WriteLine` logging
- _Requirements: REQ-9.4_

### Task 2d: Fix remaining silent catch blocks trong ReportService và HardwareService

**Ref**: Design C-02  
**Files**: `ReportService.cs`, `HardwareService.cs`  
**Effort**: Small

Còn lại các `catch { }` chưa có logging trong các services quan trọng:

- [x] `ReportService.cs` line ~91: `GetCpuInfoAsync()` và `GetRamInfoAsync()` — thêm `Debug.WriteLine($"[ReportService] Hardware info: {ex.Message}")`
- [x] `ReportService.cs` lines ~1389, ~1404: `GetSystemInfoAsync()` trong report generation — thêm `Debug.WriteLine($"[ReportService] SystemInfo: {ex.Message}")`
- [x] `HardwareService.cs` lines ~275, ~285, ~308, ~322: WMI RAM slot queries — thêm `Debug.WriteLine($"[HardwareService] WMI RAM: {ex.Message}")`
- [x] `HardwareService.cs` line ~434: GPU driver version catch — thêm `Debug.WriteLine($"[HardwareService] GPU driver: {ex.Message}")`
- [x] Giữ nguyên `catch { /* DXGI not available */ }` trong HardwareService — đây là acceptable platform fallback
- _Requirements: REQ-9.4_

### Task 2e: Fix file logging trong WorkflowSelectionViewModel và BatteryTestService stress paths

**Ref**: Design C-01, C-02  
**Files**: `WorkflowSelectionViewModel.cs`, `BatteryTestService.cs`  
**Effort**: Small

Còn lại các file-based logging chưa được xóa/thay thế:

- [x] `WorkflowSelectionViewModel.cs` line ~79: `File.AppendAllText("crash.log", ...)` trong constructor catch — thay bằng `Debug.WriteLine($"[WorkflowSelectionViewModel] CTOR ERROR: {ex.Message}")`
- [x] `BatteryTestService.cs` line ~726: `catch { /* use default */ }` trong quick capacity WMI read — thêm `Debug.WriteLine($"[BatteryTestService] Quick capacity WMI: {ex.Message}")`
- [x] `BatteryTestService.cs` lines ~774, ~796: `catch { /* ignore */ }` trong stress test wattage reads — thêm `Debug.WriteLine($"[BatteryTestService] Wattage read: {ex.Message}")`
- [x] `BatteryTestService.cs` lines ~862, ~894, ~907: `catch { /* WMI error */ }` và `catch { /* ignore */ }` trong battery drain monitoring — thêm `Debug.WriteLine` logging
- [x] `BatteryTestService.cs` lines ~959, ~994: `catch { /* ignore save errors */ }` và `catch { /* ignore */ }` trong progress save — thêm `Debug.WriteLine` logging
- [x] Giữ nguyên `App.xaml.cs` crash log — đây là intentional global exception handler, acceptable
- _Requirements: REQ-5.6, REQ-9.4_

---

### Task 3: Fix hardcoded colors trong UpdateDialog.xaml

**Ref**: Design C-03  
**Files**: `UpdateDialog.xaml`  
**Effort**: Medium

- [x] Thay `Background="#1a1a1a"` → `{DynamicResource AppBackground}`
- [x] Thay `Background="#242424"` (header/footer) → `{DynamicResource CardBackground}`
- [x] Thay `BorderBrush="#333"` → `{DynamicResource BorderBrush}`
- [x] Thay `Background="#22c55e"` (icon bg, update button) → `{DynamicResource Accent}`
- [x] Thay `Fill="#0a0a0a"` (icon path) → `White`
- [x] Thay `Foreground="#a1a1aa"` → `{DynamicResource TextMuted}`
- [x] Thay `Background="#1e3a2f"` (info box) → `{DynamicResource AccentSubtle}`
- [x] Thay `Foreground="#4ade80"` (info text) → `{DynamicResource AccentHover}`
- [x] Thay `BorderBrush="#444"` (later button) → `{DynamicResource BorderBrush}`
- [x] Thay `Fill="#71717a"` (close icon) → `{DynamicResource TextMuted}`
- [x] Thay `Foreground="White"` (update button text) → `White` (giữ nguyên — text on accent)
- [x] Thêm `AutomationProperties.Name` cho CloseBtn, LaterBtn, UpdateBtn
- [x] Thay `Foreground="#d4d4d8"` (changelog item text) → `{DynamicResource TextSecondary}`
- [x] Thay `Foreground="#0a0a0a"` (update button foreground) → `{DynamicResource AppBackground}`
- [x] Thay hover trigger `Value="#4ade80"` (UpdateBtn IsMouseOver) → `{DynamicResource AccentHover}`
- [x] Thay `Text="v3.3.0"` (VersionText) → bind `{Binding VersionDisplay}` từ code-behind hoặc DataContext
- _Requirements: REQ-1.2_

---

## Phase 2: High Priority Fixes

### Task 4: Fix hardcoded version string

**Ref**: Design H-01, M-04  
**Files**: `MainWindow.xaml`, `MainViewModel.cs`  
**Effort**: Small

- [x] Thêm `VersionDisplay` property vào `MainViewModel` (lấy từ `UpdateService.CurrentVersion` hoặc Assembly version)
- [x] Thay `Text="v3.3"` → `Text="{Binding VersionDisplay}"`
- [x] Thay `Title="LaptopTester v3.3"` → `Title="{Binding WindowTitle}"` (hoặc bind trong code-behind)

---

### Task 5: Fix ClickableCard ScaleTransform

**Ref**: Design H-02  
**Files**: `Theme.xaml`  
**Effort**: Small

- [x] Xóa `RenderTransformOrigin` setter khỏi `ClickableCard` style
- [x] Xóa `RenderTransform` setter (ScaleTransform) khỏi `ClickableCard` style
- [x] Xóa 2 `DoubleAnimation` (ScaleX, ScaleY) khỏi `MouseEnter` trigger
- [x] Xóa 2 `DoubleAnimation` (ScaleX, ScaleY) khỏi `MouseLeave` trigger
- [x] Giữ nguyên `ColorAnimation` cho Background và BorderBrush — đây là hover feedback đúng chuẩn
- [x] Thêm `BorderBrush` highlight khi hover (nếu chưa có): `To="{StaticResource BorderHoverColor}"`

---

### Task 6: Thêm brand color tokens + fix SettingsView

**Ref**: Design H-03  
**Files**: `Theme.xaml`, `SettingsView.xaml`  
**Effort**: Small

- [x] Thêm vào `Theme.xaml`:
  ```xml
  <Color x:Key="BrandZaloColor">#0068FF</Color>
  <Color x:Key="BrandFacebookColor">#1877F2</Color>
  <SolidColorBrush x:Key="BrandZalo" Color="{StaticResource BrandZaloColor}"/>
  <SolidColorBrush x:Key="BrandFacebook" Color="{StaticResource BrandFacebookColor}"/>
  ```
- [x] Thay `Background="#0068FF"` → `{DynamicResource BrandZalo}` trong SettingsView.xaml
- [x] Thay `Background="#1877F2"` → `{DynamicResource BrandFacebook}` trong SettingsView.xaml

> Note: Theme.xaml có duplicate entries cho BrandZaloColor, BrandFacebookColor, OverlayDarkColor, OverlayLightColor — cần cleanup.

### Task 6b: Cleanup duplicate resource keys trong Theme.xaml

**Ref**: Design H-03, M-01  
**Files**: `Theme.xaml`  
**Effort**: Tiny

- [x] Xóa duplicate `<Color x:Key="BrandZaloColor">` (xuất hiện 2 lần)
- [x] Xóa duplicate `<Color x:Key="BrandFacebookColor">` (xuất hiện 2 lần)
- [x] Xóa duplicate `<SolidColorBrush x:Key="BrandZalo">` (xuất hiện 2 lần)
- [x] Xóa duplicate `<SolidColorBrush x:Key="BrandFacebook">` (xuất hiện 2 lần)
- [x] Xóa duplicate `<Color x:Key="OverlayDarkColor">` (xuất hiện 2 lần)
- [x] Xóa duplicate `<Color x:Key="OverlayLightColor">` (xuất hiện 2 lần)
- [x] Xóa duplicate `<SolidColorBrush x:Key="OverlayDark">` (xuất hiện 2 lần)
- [x] Xóa duplicate `<SolidColorBrush x:Key="OverlayLight">` (xuất hiện 2 lần)
- _Requirements: REQ-1.2, REQ-9_

---

### Task 7: Thêm AutomationProperties.Name cho navigation tabs

**Ref**: Design H-04  
**Files**: `MainWindow.xaml`  
**Effort**: Small

- [x] Thêm `AutomationProperties.Name` cho tất cả navigation RadioButtons:
  - Dashboard: `AutomationProperties.Name="Navigate to Dashboard"`
  - WorkflowSelection: `AutomationProperties.Name="Navigate to Workflow"`
  - HardwareHub: `AutomationProperties.Name="Navigate to Hardware"`
  - DeviceHub: `AutomationProperties.Name="Navigate to Devices"`
  - Report: `AutomationProperties.Name="Navigate to Report"`
  - History: `AutomationProperties.Name="Navigate to History"`

---

### Task 8: Fix UrlHelper silent failure

**Ref**: Design H-05  
**Files**: `UrlHelper.cs`  
**Effort**: Small

- [x] Wrap `explorer.exe` call trong try-catch với `Debug.WriteLine` logging
- [x] Nếu open fails, show `MessageBox` với URL text để user copy thủ công
- [x] Đảm bảo không crash app khi URL open fails

---

## Phase 3: Medium Priority

### Task 9: Fix hardcoded overlay colors trong FullScreenTestWindow

**Ref**: Design M-01  
**Files**: `FullScreenTestWindow.xaml`, `Theme.xaml`  
**Effort**: Small

- [x] Thêm `OverlayLight` token vào Theme.xaml: `<Color x:Key="OverlayLightColor">#99FFFFFF</Color>`
- [x] Thay `Background="#CC000000"` → `{DynamicResource OverlayDark}`
- [x] Thay `Background="#99FFFFFF"` → `{DynamicResource OverlayLight}`

> Note: FullScreenTestWindow đã dùng `{DynamicResource OverlayDark}` và `{DynamicResource OverlayLight}` — task hoàn thành. Tuy nhiên `Foreground="{DynamicResource OverlayLight}"` được dùng cho text (không phải background) — cần verify đây là intentional.

---

### Task 10: Verify và thêm missing tooltip strings

**Ref**: Design M-02  
**Files**: `Strings.vi.xaml`, `Strings.en.xaml`  
**Effort**: Small

- [x] Verify các keys: `Nav.Home.Tooltip`, `Nav.Workflow.Tooltip`, `Nav.Hardware.Tooltip`, `Nav.Devices.Tooltip`, `Nav.Report.Tooltip`, `Nav.History.Tooltip`
- [x] Thêm missing keys vào cả hai resource files

---

### Task 11: Deprecate FlatDesignColors.xaml

**Ref**: Design M-03  
**Files**: `FlatDesignColors.xaml`  
**Effort**: Tiny

- [x] Kiểm tra xem `FlatDesignColors.xaml` có còn được reference ở đâu không
- [x] Nếu không còn reference: xóa file
- [x] Nếu còn reference: thêm comment `<!-- DEPRECATED: Use Theme.xaml instead -->` và tạo task riêng để migrate

> File chỉ tồn tại trong `DO NOT USE/` folder, không có trong `src/` — task hoàn thành.

---

### Task 11b: Fix hardcoded colors trong BatteryStressWidget.xaml

**Ref**: Design C-03 (extended)  
**Files**: `BatteryStressWidget.xaml`  
**Effort**: Small

Widget dùng local resource keys thay vì DynamicResource từ Theme.xaml:

- [x] Xóa local resource definitions (`WBg`, `WBorder`, `WSurface`, `WText`, `WTextSec`, `WMuted`, `WAccent`, `WWarn`, `WInfo`) trong `Window.Resources`
- [x] Thay tất cả `{StaticResource WBg}` → `{DynamicResource AppBackground}`
- [x] Thay `{StaticResource WBorder}` → `{DynamicResource BorderBrush}`
- [x] Thay `{StaticResource WSurface}` → `{DynamicResource Surface}`
- [x] Thay `{StaticResource WText}` → `{DynamicResource TextPrimary}`
- [x] Thay `{StaticResource WTextSec}` → `{DynamicResource TextSecondary}`
- [x] Thay `{StaticResource WMuted}` → `{DynamicResource TextMuted}`
- [x] Thay `{StaticResource WAccent}` → `{DynamicResource Accent}`
- [x] Thay `{StaticResource WWarn}` → `{DynamicResource Warning}` (hoặc tương đương trong Theme.xaml)
- [x] Thay `{StaticResource WInfo}` → `{DynamicResource Info}` (hoặc tương đương trong Theme.xaml)
- _Requirements: REQ-1.2_

---

## Phase 4: Low Priority

### Task 12: Fix emoji trong battery warning strings

**Ref**: Design L-03  
**Files**: `BatteryTestService.cs`, `BatteryTestViewModel.cs`, `LicenseViewModel.cs`, `AntiFakeViewModel.cs`  
**Effort**: Small

- [x] Thay `"⚠️ Battery EEPROM..."` → `"[WARNING] Battery EEPROM..."` trong `BatteryTestService.cs`
- [x] Thay `"ℹ️ Battery health..."` → `"[INFO] Battery health..."` trong `BatteryTestService.cs`
- [x] Thay `"⚠️ Battery health..."` → `"[WARNING] Battery health..."` trong `BatteryTestService.cs`
- [x] Thay `"ℹ️ Battery manufacturer..."` → `"[INFO] Battery manufacturer..."` trong `BatteryTestService.cs`
- [x] Thay emoji `⚠️` và `✅` trong `BatteryTestViewModel.cs` (StatusMessage, BatteryOriginWarning, TestResultSummary) — _Requirements: REQ-1.4_
- [x] Thay emoji `⚠️` trong `LicenseViewModel.cs` (StatusMessage) — _Requirements: REQ-1.4_
- [x] Thay emoji `⚠️` và `✅` trong `AntiFakeViewModel.cs` (StatusMessage) — _Requirements: REQ-1.4_

### Task 12b: Fix emoji trong service-layer strings

**Ref**: Design L-03  
**Files**: `LocalizationService.cs`, `ExpertAdvisorService.cs`, `BluetoothTestService.cs`, `CameraTestService.cs`, `DisplayTestService.cs`, `AntiFakeService.cs`  
**Effort**: Medium

- [x] `LocalizationService.cs`: Thay `⚠️`, `✅`, `ℹ️` trong advisor/battery/physical/license/featureGate strings bằng text prefix `[WARNING]`, `[OK]`, `[INFO]` — _Requirements: REQ-1.4_
- [x] `ExpertAdvisorService.cs`: Thay `⚠️` và `ℹ️` trong storage speed warnings và thermal throttling messages — _Requirements: REQ-1.4_
- [x] `BluetoothTestService.cs`: Thay `✅`, `ℹ️`, `⚠️` trong Bluetooth version capability strings — _Requirements: REQ-1.4_
- [x] `CameraTestService.cs`: Thay `⚠️` trong camera resolution warning string — _Requirements: REQ-1.4_
- [x] `DisplayTestService.cs`: Thay `ℹ️` trong panel age warning string — _Requirements: REQ-1.4_
- [x] `AntiFakeService.cs`: Thay `⚠️` trong spoofing detection strings — _Requirements: REQ-1.4_

---

### Task 13: Move inline constants lên class level

**Ref**: Design L-02  
**Files**: `BatteryTestService.cs`  
**Effort**: Small

- [x] Move `avgPowerW = 15.0` → `private const double DEFAULT_AVG_POWER_W = 15.0;`
- [x] Move `typicalBatteryWh = 50.0` → `private const double DEFAULT_BATTERY_WH = 50.0;`
- [x] Move `typicalChargeRateW = 35.0` → `private const double DEFAULT_CHARGE_RATE_W = 35.0;`

---

### Task 14: Standardize Debug.WriteLine format

**Ref**: Design L-01  
**Files**: `BatteryTestService.cs`  
**Effort**: Tiny

- [x] Đổi tất cả `Debug.WriteLine($"WMI XYZ: {ex.Message}")` → `Debug.WriteLine($"[BatteryTestService] WMI XYZ: {ex.Message}")`

---

## Summary

| Phase | Tasks | Severity | Status |
|-------|-------|----------|--------|
| 1 | 1 | Critical | ✅ Done |
| 1 | 2 | Critical | ✅ Done (UrlHelper + main catches) |
| 1 | 2b | Critical | ✅ Done (SetForeground, keybd_event, RunPowercfg, ParseDcTimeout, UnmuteVolume) |
| 1 | 2c | Critical | ✅ Done (WMI query catches + workload path catches) |
| 1 | 2d | Critical | ✅ Done (silent catches in ReportService + HardwareService) |
| 1 | 2e | Critical | ✅ Done (file logging in WorkflowSelectionViewModel + remaining BatteryTestService stress paths) |
| 1 | 3 | Critical | ✅ Done |
| 2 | 4–8 | High | ✅ Done |
| 2 | 6b | High | ✅ Done (duplicate keys already clean — verified single occurrences in src/) |
| 3 | 9–10 | Medium | ✅ Done |
| 3 | 11 | Medium | ✅ Done (file not in src/) |
| 3 | 11b | Medium | ✅ Done (BatteryStressWidget.xaml migrated to DynamicResource theme tokens) |
| 4 | 12 | Low | ✅ Done (ViewModels clean) |
| 4 | 12b | Low | ✅ Done (service-layer strings clean) |
| 4 | 13–14 | Low | ✅ Done |

**All tasks complete.**
