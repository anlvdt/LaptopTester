# Design Document — Audit & Standards Compliance

## Overview

Tài liệu này ghi lại toàn bộ audit findings từ codebase scan, phân loại theo severity, và đưa ra recommendations cụ thể cho từng issue. Mục tiêu là đưa LaptopTesterPro lên chuẩn Windows Fluent Design, ISO 9241, ISO/IEC 25010, và WCAG 2.1 AA.

---

## Architecture Overview

```
LaptopTesterPro/
├── src/
│   ├── LaptopTesterPro.Core/          # Business logic, services
│   │   └── Services/
│   │       ├── BatteryTestService.cs  # ← debug logs, silent catches
│   │       ├── LicenseService.cs
│   │       └── ...
│   └── LaptopTesterPro.UI/            # WPF presentation layer
│       ├── Styles/
│       │   ├── Theme.xaml             # ← Spotify dark theme (primary)
│       │   └── FlatDesignColors.xaml  # ← legacy light theme (conflict)
│       ├── Views/
│       │   ├── UpdateDialog.xaml      # ← fully hardcoded hex colors
│       │   ├── SettingsView.xaml      # ← partial hardcoded (#0068FF, #1877F2)
│       │   ├── FullScreenTestWindow.xaml # ← hardcoded overlay colors
│       │   └── MainWindow.xaml        # ← hardcoded version "v3.3"
│       └── ViewModels/
```

**Theme system**: App dùng `Theme.xaml` (Spotify dark) làm primary theme. `FlatDesignColors.xaml` là legacy file từ giai đoạn đầu, hiện tại gây confusion nhưng không conflict trực tiếp vì `Theme.xaml` override hầu hết keys.

---

## Audit Findings

### CRITICAL

---

#### C-01: Debug Log Files trong Production Code

**File**: `BatteryTestService.cs`  
**Severity**: Critical  
**Standard**: ISO/IEC 25010 — Security (6.3.2), Maintainability (6.6)  
**Requirement**: REQ-5.6, REQ-9.4

**Evidence**:
```csharp
// DetectInstalledApps() — line ~490
void Log(string msg) 
{
    try { File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app_debug.txt"), ...); } catch { }
}

// StartStressTestAsync() — line ~560
var _dbgPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "workload_debug.txt");
try { File.AppendAllText(_dbgPath, $"[{DateTime.Now:HH:mm:ss}] SERVICE StartStressTestAsync ENTERED\n"); } catch { }
```

**Impact**: 
- Ghi file log vào thư mục exe trong production — vi phạm security (có thể chứa sensitive paths)
- Làm chậm app (file I/O đồng bộ trong hot path)
- Tạo rác file trong thư mục cài đặt của user

**Fix**: Xóa toàn bộ `app_debug.txt` và `workload_debug.txt` logging. Thay bằng `System.Diagnostics.Debug.WriteLine` (chỉ active trong Debug build) hoặc structured logging qua `ILogger`.

---

#### C-02: Silent Exception Swallowing

**Files**: `BatteryTestService.cs`, `ReportService.cs`, `ActiveWorkflowViewModel.cs`, `ReportViewModel.cs`  
**Severity**: Critical  
**Standard**: ISO/IEC 25010 — Reliability (6.4), Maintainability (6.6)  
**Requirement**: REQ-4.5, REQ-9.4

**Evidence** (BatteryTestService.cs):
```csharp
catch {
    // Intentionally empty - exception swallowed
}
```

**Impact**:
- Lỗi bị nuốt hoàn toàn — không có cách nào debug khi app misbehaves
- Vi phạm REQ-9.4: "ALL exception handlers SHALL NOT silently swallow exceptions without logging"
- Đặc biệt nguy hiểm trong battery stress test — lỗi có thể khiến test chạy sai mà không báo

**Fix**: Thay `catch { }` bằng `catch (Exception ex) { Debug.WriteLine($"[Context] {ex.Message}"); }` tối thiểu. Với critical paths, throw hoặc surface lỗi lên UI.

---

#### C-03: Hardcoded Colors trong UpdateDialog.xaml

**File**: `UpdateDialog.xaml`  
**Severity**: Critical  
**Standard**: Fluent Design System — Color tokens  
**Requirement**: REQ-1.2

**Evidence**:
```xml
Background="#1a1a1a"
BorderBrush="#333"
Background="#242424"
Background="#22c55e"   <!-- hardcoded green — không phải Accent token -->
Fill="#0a0a0a"
Foreground="#a1a1aa"
Background="#1e3a2f"
Foreground="#4ade80"
BorderBrush="#444"
Background="#22c55e"
Foreground="#0a0a0a"
```

**Impact**:
- Toàn bộ dialog dùng hardcoded hex — không theo theme system
- Nếu theme thay đổi, dialog sẽ trông lạc lõng
- `#22c55e` (Tailwind green-500) ≠ `#1DB954` (Spotify green = Accent token)

**Fix**: Thay tất cả hardcoded hex bằng DynamicResource tokens từ Theme.xaml. Map cụ thể:
- `#1a1a1a` → `{DynamicResource AppBackground}`
- `#242424` → `{DynamicResource CardBackground}`
- `#333`, `#444` → `{DynamicResource BorderBrush}`
- `#22c55e`, `#4ade80` → `{DynamicResource Accent}`, `{DynamicResource AccentHover}`
- `#0a0a0a` → `White` (text on accent button)
- `#a1a1aa` → `{DynamicResource TextMuted}`
- `#1e3a2f` → `{DynamicResource AccentSubtle}`
- `#71717a` → `{DynamicResource TextMuted}`

---

### HIGH

---

#### H-01: Hardcoded Version String trong MainWindow.xaml

**File**: `MainWindow.xaml`  
**Severity**: High  
**Standard**: ISO/IEC 25010 — Maintainability  
**Requirement**: REQ-9.8

**Evidence**:
```xml
Title="LaptopTester v3.3"
...
<TextBlock Text="v3.3" FontSize="14" FontWeight="Medium" Foreground="{DynamicResource TextMuted}"/>
```

**Impact**: Version string phải update thủ công mỗi release — dễ quên, dễ sai. `UpdateService.CurrentVersion` đã có giá trị đúng.

**Fix**: Bind `Text` vào `{Binding VersionDisplay}` từ MainViewModel (đã có property này trong SettingsViewModel, cần expose ở MainViewModel hoặc dùng static).

---

#### H-02: ClickableCard dùng ScaleTransform

**File**: `Theme.xaml` — `ClickableCard` style  
**Severity**: High  
**Standard**: ui-ux-pro-max rules — "no scale transforms that shift layout"  
**Requirement**: REQ-1.5

**Evidence**:
```xml
<DoubleAnimation Storyboard.TargetProperty="RenderTransform.ScaleX" To="1.02" Duration="0:0:0.2"/>
<DoubleAnimation Storyboard.TargetProperty="RenderTransform.ScaleY" To="1.02" Duration="0:0:0.2"/>
```

**Impact**: Scale 1.02 làm card "phình ra" khi hover, có thể overlap adjacent elements và gây layout shift.

**Fix**: Thay ScaleTransform bằng `BorderBrush` + `Background` color transition (đã có `ColorAnimation` trong cùng trigger — chỉ cần xóa `DoubleAnimation` scale).

---

#### H-03: Hardcoded Brand Colors trong SettingsView.xaml

**File**: `SettingsView.xaml`  
**Severity**: High  
**Standard**: Fluent Design — Color tokens  
**Requirement**: REQ-1.2

**Evidence**:
```xml
<Border Background="#0068FF" ...>  <!-- Zalo blue — hardcoded -->
<Border Background="#1877F2" ...>  <!-- Facebook blue — hardcoded -->
```

**Impact**: Brand colors (Zalo, Facebook) không có trong Theme.xaml. Tuy nhiên đây là intentional brand colors — cần thêm vào Theme.xaml như named tokens thay vì hardcode inline.

**Fix**: Thêm `BrandZalo` và `BrandFacebook` color tokens vào Theme.xaml (tương tự `BrandMomo`, `BrandMBBank`, `BrandShopee` đã có). Sau đó dùng `{DynamicResource BrandZalo}` trong SettingsView.

---

#### H-04: Missing AutomationProperties.Name trên Interactive Elements

**Files**: Nhiều Views  
**Severity**: High  
**Standard**: WCAG 2.1 SC 4.1.2 — Name, Role, Value  
**Requirement**: REQ-2.1

**Evidence** (MainWindow.xaml — navigation RadioButtons):
```xml
<RadioButton ... Command="{Binding NavigateToCommand}" CommandParameter="WorkflowSelection">
    <!-- Không có AutomationProperties.Name -->
```

**Impact**: Screen readers không thể announce navigation tabs. Chỉ có một số buttons (Back, Settings, Minimize, Maximize, Close) đã có `AutomationProperties.Name`.

**Fix**: Thêm `AutomationProperties.Name` vào tất cả navigation RadioButtons. Có thể dùng `AutomationProperties.LabeledBy` pointing đến TextBlock content nếu muốn dynamic.

---

#### H-05: UrlHelper.cs Silent Exception Swallow

**File**: `UrlHelper.cs`  
**Severity**: High  
**Standard**: ISO/IEC 25010 — Reliability  
**Requirement**: REQ-9.4

**Evidence** (từ context trước):
```csharp
catch { }  // URL open failure bị swallow hoàn toàn
```

**Impact**: Khi URL không mở được, user không nhận được feedback gì. Đặc biệt quan trọng vì đây là critical path (mua license, liên hệ support).

**Fix**: Catch exception, log `Debug.WriteLine`, và optionally show MessageBox với fallback URL để user copy thủ công.

---

### MEDIUM

---

#### M-01: Hardcoded Overlay Colors trong FullScreenTestWindow.xaml

**File**: `FullScreenTestWindow.xaml`  
**Severity**: Medium  
**Standard**: Fluent Design — Color tokens  
**Requirement**: REQ-1.2

**Evidence**:
```xml
Background="#99FFFFFF"   <!-- semi-transparent white overlay -->
Background="#CC000000"   <!-- semi-transparent black overlay -->
```

**Impact**: Overlay colors không theo theme. `#CC000000` đã có token `OverlayDark` trong Theme.xaml.

**Fix**: 
- `#CC000000` → `{DynamicResource OverlayDark}`
- `#99FFFFFF` → Thêm token `OverlayLight` vào Theme.xaml với value `#99FFFFFF`

---

#### M-02: Missing ToolTip trên Navigation RadioButtons

**File**: `MainWindow.xaml`  
**Severity**: Medium  
**Standard**: ISO 9241-11 — Discoverability  
**Requirement**: REQ-2.2

**Evidence**: Navigation tabs đã có `ToolTip` binding (`Nav.Home.Tooltip`, `Nav.Workflow.Tooltip`, etc.) — nhưng cần verify các tooltip strings tồn tại trong cả `Strings.vi.xaml` và `Strings.en.xaml`.

**Fix**: Verify và thêm missing tooltip strings vào resource files.

---

#### M-03: Dual Theme System Confusion

**Files**: `Theme.xaml`, `FlatDesignColors.xaml`  
**Severity**: Medium  
**Standard**: ISO/IEC 25010 — Maintainability  
**Requirement**: REQ-9

**Evidence**: Hai file theme song song:
- `Theme.xaml`: Spotify dark theme — primary, được dùng
- `FlatDesignColors.xaml`: Legacy light theme — còn tồn tại, gây confusion

**Impact**: Developer mới không biết file nào là source of truth. Có thể vô tình edit file sai.

**Fix**: Thêm comment rõ ràng vào đầu `FlatDesignColors.xaml` đánh dấu là DEPRECATED. Hoặc xóa nếu không còn được reference.

---

#### M-04: Window Title Hardcoded Version

**File**: `MainWindow.xaml`  
**Severity**: Medium (duplicate của H-01 nhưng riêng cho Title attribute)  
**Standard**: ISO/IEC 25010 — Maintainability

**Evidence**:
```xml
Title="LaptopTester v3.3"
```

**Fix**: Bind `Title` vào `{Binding WindowTitle}` từ MainViewModel.

---

### LOW

---

#### L-01: WMI Debug.WriteLine trong BatteryTestService

**File**: `BatteryTestService.cs`  
**Severity**: Low  
**Standard**: Code quality  
**Requirement**: REQ-9.4

**Evidence**:
```csharp
catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"WMI BatteryStaticData: {ex.Message}"); }
```

**Impact**: `Debug.WriteLine` là acceptable (chỉ active trong Debug build). Tuy nhiên format không nhất quán — một số dùng `Debug.WriteLine`, một số dùng file logging (C-02).

**Fix**: Standardize tất cả WMI exception logging về `Debug.WriteLine` format nhất quán: `$"[BatteryTestService] WMI {queryName}: {ex.Message}"`.

---

#### L-02: Magic Numbers trong BatteryTestService

**File**: `BatteryTestService.cs`  
**Severity**: Low  
**Standard**: ISO/IEC 25010 — Maintainability  
**Requirement**: REQ-9.8

**Evidence**:
```csharp
const double avgPowerW = 15.0;      // inline constant
const double typicalBatteryWh = 50.0; // inline constant
const double typicalChargeRateW = 35.0; // inline constant
```

**Impact**: Constants được define inline trong methods thay vì class-level named constants. Khó tìm và update.

**Fix**: Move lên class-level constants với descriptive names.

---

#### L-03: Emoji trong Warning Strings

**File**: `BatteryTestService.cs`  
**Severity**: Low  
**Standard**: ui-ux-pro-max — "No emoji icons"  
**Requirement**: REQ-1.4

**Evidence**:
```csharp
batteryOriginWarning = "⚠️ Battery EEPROM fault detected...";
batteryOriginWarning = "ℹ️ Battery health...";
```

**Impact**: Emoji trong warning strings — những strings này có thể được hiển thị trong UI. Vi phạm "no emoji as UI icons" rule.

**Fix**: Thay emoji bằng text prefix hoặc dùng icon trong UI layer thay vì embed trong string.

---

## Design Decisions

### Về Theme System

Giữ nguyên Spotify dark theme (`Theme.xaml`) làm single source of truth. Không implement light mode trong scope này — quá lớn và không phải priority của app (app dùng trong môi trường shop, thường dark mode).

### Về UpdateDialog

UpdateDialog dùng `WindowStyle=None` + `AllowsTransparency=True` — đây là intentional design cho dialog overlay effect. Giữ nguyên approach, chỉ thay hardcoded colors bằng DynamicResource.

### Về ClickableCard Scale

Thay ScaleTransform bằng `BorderBrush` highlight + subtle `Background` change. Giữ `ColorAnimation` đã có, chỉ xóa `DoubleAnimation` scale. Kết quả: hover effect vẫn smooth nhưng không shift layout.

### Về Debug Logs

`System.Diagnostics.Debug.WriteLine` là acceptable pattern cho WMI exception logging — chỉ active trong Debug build, không ghi file. File-based logging (`app_debug.txt`, `workload_debug.txt`) phải xóa hoàn toàn.

---

## Token Mapping Reference

Bảng mapping từ hardcoded hex → DynamicResource token:

| Hardcoded | Token | Giá trị |
|-----------|-------|---------|
| `#121212` | `AppBackground` | App background |
| `#181818` | `CardBackground` | Card background |
| `#282828` | `CardHover` | Card hover state |
| `#212121` | `Surface` | Surface/input bg |
| `#1DB954` | `Accent` | Spotify green |
| `#1ED760` | `AccentHover` | Accent hover |
| `#169C46` | `AccentDark` | Accent pressed |
| `#1A3D2A` | `AccentSubtle` | Accent background |
| `#282828` | `BorderBrush` | Default border |
| `#FFFFFF` | `TextPrimary` | Primary text |
| `#B3B3B3` | `TextSecondary` | Secondary text |
| `#727272` | `TextMuted` | Muted/label text |
| `#CC000000` | `OverlayDark` | Dark overlay |
| `#A50064` | `BrandMomo` | Momo pink |
| `#1E4DB7` | `BrandMBBank` | MB Bank blue |
| `#EE4D2D` | `BrandShopee` | Shopee orange |
| `#0068FF` | `BrandZalo` | ← CẦN THÊM vào Theme.xaml |
| `#1877F2` | `BrandFacebook` | ← CẦN THÊM vào Theme.xaml |
