# Design Document: Cải Thiện UpgradeDialog

## Overview

UpgradeDialog hiện tại (`src/LaptopTesterPro.UI/Views/UpgradeDialog.xaml`) có 3 vấn đề chính:

1. **Hardcoded Vietnamese** — Trial email panel chứa 7+ strings hardcoded tiếng Việt (prompt, buttons, error messages, status messages). Code-behind `ShowDialog()` cũng có defaultMessage hardcoded.
2. **Không tuân thủ Flat Design** — Sử dụng `LinearGradientBrush` cho header và icon, `DropShadowEffect` cho outer border, trái với flat design system đã áp dụng cho toàn app.
3. **Typography không chuẩn** — FontSize 13 cho body/buttons (spec yêu cầu 14), FontSize 18 cho title (spec yêu cầu 20).

**Giải pháp:** Thay hardcoded strings bằng DynamicResource bindings, bỏ gradients/shadows, chuẩn hóa font sizes, và đồng bộ keys mới vào cả XAML Resources và LocalizationService.

## Architecture

Không thay đổi kiến trúc. UpgradeDialog vẫn là modal Window được gọi từ ViewModels qua static method `ShowDialog()`. Chỉ thay đổi nội dung XAML và code-behind.

```mermaid
graph TD
    A[ViewModels] -->|ShowDialog| B[UpgradeDialog]
    B -->|DynamicResource| C[Strings.en.xaml / Strings.vi.xaml]
    B -->|FindResource| C
    D[LocalizationService] -->|upgrade.* keys| E["en/vi dictionaries"]
```

## Components and Interfaces

### 1. UpgradeDialog.xaml — XAML Changes

**Localization bindings mới cho Trial Email Panel:**

| Hardcoded string | Thay bằng DynamicResource key |
|---|---|
| `"Nhập email để bắt đầu dùng thử 7 ngày:"` | `Upgrade.TrialEmailPrompt` |
| `"Bắt đầu dùng thử"` | `Upgrade.StartTrialButton` |
| `"Quay lại"` | `Upgrade.BackButton` |

**Flat Design changes:**

| Element | Hiện tại | Thay đổi |
|---|---|---|
| Header Border.Background | `LinearGradientBrush` (#1A1DB954 → #0D1DB954) | `SolidColorBrush` — dùng `{DynamicResource InfoLightBrush}` hoặc subtle tint từ palette |
| Icon Border.Background | `LinearGradientBrush` (#1DB954 → #17A34A) | `SolidColorBrush` — dùng `{DynamicResource PrimaryBrush}` (#3B82F6) |
| Outer Border.Effect | `DropShadowEffect` BlurRadius=40 | Xóa hoàn toàn — flat design không dùng shadows |

**Typography changes:**

| Element | Hiện tại | Thay đổi |
|---|---|---|
| FeatureNameText FontSize | 18 | 20 (H2) |
| MessageText FontSize | 13 | 14 (Body) |
| Button FontSize | 13 | 14 (Body) |
| Feature list items FontSize | 12 | 12 (giữ nguyên — Small) |
| Trial email prompt FontSize | 12 | 12 (giữ nguyên — Small) |

### 2. UpgradeDialog.xaml.cs — Code-Behind Changes

**Localized error/status messages:**

Thay hardcoded strings bằng `FindResource()`:

```csharp
// Before:
TrialStatusText.Text = "Vui lòng nhập email";

// After:
TrialStatusText.Text = FindResource("Upgrade.ErrorEmailRequired") as string ?? "Please enter email";
```

Danh sách thay đổi:

| Hardcoded string | Resource key |
|---|---|
| `"Vui lòng nhập email"` | `Upgrade.ErrorEmailRequired` |
| `"Email không hợp lệ"` | `Upgrade.ErrorEmailInvalid` |
| `"Đang đăng ký trial..."` | `Upgrade.TrialActivating` |
| `"Lỗi hệ thống: không tìm thấy LicenseService"` | `Upgrade.ErrorSystemService` |
| `"Lỗi: {ex.Message}"` | `Upgrade.ErrorGeneric` (format string) |
| `ShowDialog()` defaultMessage | `Upgrade.DefaultMessage` (format string with `{0}` for feature name) |

### 3. XAML Resources — New Keys

**Strings.vi.xaml** — thêm keys mới:

```xml
<system:String x:Key="Upgrade.TrialEmailPrompt">Nhập email để bắt đầu dùng thử 7 ngày:</system:String>
<system:String x:Key="Upgrade.StartTrialButton">Bắt đầu dùng thử</system:String>
<system:String x:Key="Upgrade.BackButton">Quay lại</system:String>
<system:String x:Key="Upgrade.ErrorEmailRequired">Vui lòng nhập email</system:String>
<system:String x:Key="Upgrade.ErrorEmailInvalid">Email không hợp lệ</system:String>
<system:String x:Key="Upgrade.TrialActivating">Đang đăng ký trial...</system:String>
<system:String x:Key="Upgrade.ErrorSystemService">Lỗi hệ thống: không tìm thấy dịch vụ license</system:String>
<system:String x:Key="Upgrade.ErrorGeneric">Lỗi: {0}</system:String>
<system:String x:Key="Upgrade.DefaultMessage">Tính năng "{0}" chỉ dành cho phiên bản Pro. Dùng thử miễn phí 7 ngày hoặc mua license để mở khóa tất cả tính năng.</system:String>
```

**Strings.en.xaml** — thêm keys mới:

```xml
<system:String x:Key="Upgrade.TrialEmailPrompt">Enter email to start your 7-day free trial:</system:String>
<system:String x:Key="Upgrade.StartTrialButton">Start trial</system:String>
<system:String x:Key="Upgrade.BackButton">Back</system:String>
<system:String x:Key="Upgrade.ErrorEmailRequired">Please enter your email</system:String>
<system:String x:Key="Upgrade.ErrorEmailInvalid">Invalid email address</system:String>
<system:String x:Key="Upgrade.TrialActivating">Activating trial...</system:String>
<system:String x:Key="Upgrade.ErrorSystemService">System error: license service not found</system:String>
<system:String x:Key="Upgrade.ErrorGeneric">Error: {0}</system:String>
<system:String x:Key="Upgrade.DefaultMessage">The "{0}" feature is for the Pro version only. Try free for 7 days or buy a license to unlock all features.</system:String>
```

### 4. LocalizationService — New Keys

Thêm vào cả `["vi"]` và `["en"]` dictionaries:

```csharp
// vi
["upgrade.trialEmailPrompt"] = "Nhập email để bắt đầu dùng thử 7 ngày:",
["upgrade.startTrialButton"] = "Bắt đầu dùng thử",
["upgrade.backButton"] = "Quay lại",
["upgrade.errorEmailRequired"] = "Vui lòng nhập email",
["upgrade.errorEmailInvalid"] = "Email không hợp lệ",
["upgrade.trialActivating"] = "Đang đăng ký trial...",
["upgrade.errorSystemService"] = "Lỗi hệ thống: không tìm thấy dịch vụ license",
["upgrade.errorGeneric"] = "Lỗi: {0}",
["upgrade.defaultMessage"] = "Tính năng \"{0}\" chỉ dành cho phiên bản Pro. Dùng thử miễn phí 7 ngày hoặc mua license để mở khóa tất cả tính năng.",

// en
["upgrade.trialEmailPrompt"] = "Enter email to start your 7-day free trial:",
["upgrade.startTrialButton"] = "Start trial",
["upgrade.backButton"] = "Back",
["upgrade.errorEmailRequired"] = "Please enter your email",
["upgrade.errorEmailInvalid"] = "Invalid email address",
["upgrade.trialActivating"] = "Activating trial...",
["upgrade.errorSystemService"] = "System error: license service not found",
["upgrade.errorGeneric"] = "Error: {0}",
["upgrade.defaultMessage"] = "The \"{0}\" feature is for the Pro version only. Try free for 7 days or buy a license to unlock all features.",
```

## Data Models

Không có data model mới. Sử dụng cấu trúc hiện có.

## Correctness Properties

*A property is a characteristic or behavior that should hold true across all valid executions of a system — essentially, a formal statement about what the system should do. Properties serve as the bridge between human-readable specifications and machine-verifiable correctness guarantees.*

### Property 1: Upgrade key parity across localization systems

*For any* Upgrade-prefixed key in XAML Resources (both `Strings.en.xaml` and `Strings.vi.xaml`), there SHALL exist a corresponding lowercase dot notation key in both the `["en"]` and `["vi"]` dictionaries of LocalizationService, and vice versa.

**Validates: Requirements 1.4, 5.1, 5.2, 5.3**

Note: Key convention compliance (PascalCase for XAML, lowercase for C#) and NFC normalization are already validated by existing bilingual-localization properties P4, P5, P6. No new properties needed for those.

## Error Handling

| Tình huống | Xử lý |
|---|---|
| Resource key không tồn tại (FindResource returns null) | Fallback về English hardcoded string qua `?? "fallback"` |
| Format string thiếu parameter | `string.Format` sẽ throw — wrap trong try/catch, fallback về raw message |

## Testing Strategy

### Property-Based Testing

Sử dụng **FsCheck** kết hợp xUnit (giống bilingual-localization spec).

Cấu hình: mỗi property test chạy tối thiểu 100 iterations.

Annotation format:
```
// Feature: upgrade-dialog-improvements, Property 1: Upgrade key parity across localization systems
// Validates: Requirements 1.4, 5.1, 5.2, 5.3
```

### Unit Tests

Unit tests cho:
- Verify specific new keys exist in both XAML files
- Verify `ShowDialog()` uses localized default message
- Verify no `LinearGradientBrush` or `DropShadowEffect` in UpgradeDialog.xaml
- Verify font sizes match spec (14 body, 20 H2, 12 small)

### Test Coverage Plan

| Property | Test Type | Mô tả |
|---|---|---|
| P1 | Property (FsCheck) | For all Upgrade.* keys, verify parity across XAML and LocalizationService |
| — | Unit test | Verify specific new keys exist with correct translations |
| — | Unit test | Verify XAML structure (no gradients, no shadows, correct font sizes) |
