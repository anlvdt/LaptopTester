# Design Document: Chuẩn Hóa Song Ngữ Anh-Việt

## Overview

Hệ thống localization hiện tại của LaptopTester có hai cơ chế song song:

1. **XAML ResourceDictionary** (`Strings.en.xaml`, `Strings.vi.xaml`) — dùng cho WPF UI binding qua `{DynamicResource Key.Name}`. Khi chuyển ngôn ngữ, `App.xaml.cs` swap toàn bộ ResourceDictionary trong `MergedDictionaries`.

2. **LocalizationService** (C# in-code dictionary) — dùng cho ViewModel/code-behind qua `_localization.Get("key.name")`. Hiện chỉ có dictionary `["vi"]`, fallback logic đã có sẵn (`Get` method thử `_currentLanguage` → `"en"` → raw key) nhưng `["en"]` dictionary chưa tồn tại.

**Vấn đề chính:**
- LocalizationService thiếu `["en"]` dictionary → English mode trả về raw key
- Key sets giữa XAML và C# không đồng bộ (khác convention, thiếu key)
- Một số Vietnamese translations thiếu dấu hoặc dùng thuật ngữ không nhất quán
- Còn hardcoded strings rải rác trong views và services

**Giải pháp:** Bổ sung `["en"]` dictionary cho LocalizationService, đồng bộ key coverage giữa hai hệ thống, chuẩn hóa dấu tiếng Việt, và extract hardcoded strings.

## Architecture

Kiến trúc localization giữ nguyên dual-system approach hiện tại (XAML Resources + LocalizationService) vì mỗi hệ thống phục vụ mục đích khác nhau:

```mermaid
graph TD
    A[XAML Views] -->|DynamicResource| B[Strings.en.xaml / Strings.vi.xaml]
    C[ViewModels / Services] -->|_localization.Get| D[LocalizationService]
    E[App.xaml.cs] -->|OnLanguageChanged| B
    E -->|OnLanguageChanged| D
    D -->|Get fallback chain| F["vi dict → en dict → raw key"]
    
    subgraph "Key Convention"
        B -->|PascalCase| G["Nav.Home, Dashboard.Title"]
        D -->|lowercase| H["nav.home, dashboard.title"]
    end
```

**Quyết định thiết kế:**
- Giữ nguyên dual-system thay vì merge thành một, vì XAML binding cần ResourceDictionary và ViewModel cần C# dictionary
- Giữ nguyên key convention riêng biệt (PascalCase cho XAML, lowercase cho C#) vì đây là convention chuẩn của từng hệ thống
- Mapping 1:1 giữa hai hệ thống dựa trên case-insensitive dot notation

## Components and Interfaces

### 1. LocalizationService — Bổ sung `["en"]` dictionary

Thêm `["en"]` dictionary vào `_translations` với cùng bộ key như `["vi"]`. Không cần thay đổi interface `ILocalizationService` hay method `Get()` vì fallback logic đã đúng.

```csharp
private readonly Dictionary<string, Dictionary<string, string>> _translations = new()
{
    ["vi"] = new Dictionary<string, string>
    {
        ["nav.home"] = "Trang Chủ",
        // ... existing vi entries
    },
    ["en"] = new Dictionary<string, string>
    {
        ["nav.home"] = "Home",
        // ... new en entries matching every vi key
    }
};
```

### 2. XAML Resources — Đồng bộ key coverage

Đảm bảo mọi key trong `Strings.en.xaml` cũng có trong `Strings.vi.xaml` và ngược lại. Hiện tại hai file XAML đã khá đồng bộ, nhưng cần audit để tìm key thiếu.

### 3. Key Mapping Convention

| Hệ thống | Convention | Ví dụ |
|-----------|-----------|-------|
| XAML Resources | PascalCase dot notation | `Nav.Home`, `Dashboard.Title` |
| LocalizationService | lowercase dot notation | `nav.home`, `dashboard.title` |

Mapping rule: `xamlKey.ToLowerInvariant() == csKey`

### 4. Hardcoded String Extraction

Các hardcoded strings cần extract:
- `Theme.xaml`: `"Chọn ngày"` → thêm key `DatePicker.Placeholder`
- `HardwareDatabase.cs`, `HardwareReferenceDatabase.cs`: Các string Vietnamese trong service layer → thêm key tương ứng vào LocalizationService
- `GameCompatibilityService.cs`: `"Không chơi được"` → thêm key `game.notPlayable`

### 5. Vietnamese Diacritics Normalization

Tất cả Vietnamese text phải dùng Unicode NFC normalization. Kiểm tra bằng cách so sánh `string.Normalize(NormalizationForm.FormC)` với giá trị gốc.

## Data Models

Không có data model mới. Hệ thống sử dụng `Dictionary<string, Dictionary<string, string>>` hiện có trong LocalizationService và `ResourceDictionary` của WPF.

### Canonical Terminology Glossary

| Concept | Vietnamese | English |
|---------|-----------|---------|
| Battery | Pin | Battery |
| Storage | Ổ Cứng | Storage |
| Display | Màn Hình | Display |
| Keyboard | Bàn Phím | Keyboard |
| Temperature | Nhiệt Độ | Temperature |
| Benchmark | Benchmark | Benchmark |
| Anti-Fake | Chống Giả | Anti-Fake |
| Speaker | Loa | Speaker |
| Camera | Camera | Camera |
| Microphone | Microphone | Microphone |
| Touchpad | Touchpad | Touchpad |
| WiFi | WiFi | WiFi |
| Bluetooth | Bluetooth | Bluetooth |
| USB Ports | Cổng USB | USB Ports |
| Settings | Cài Đặt | Settings |
| History | Lịch Sử | History |
| Report | Báo Cáo | Report |
| Workflow | Quy Trình | Workflow |


## Correctness Properties

*A property is a characteristic or behavior that should hold true across all valid executions of a system — essentially, a formal statement about what the system should do. Properties serve as the bridge between human-readable specifications and machine-verifiable correctness guarantees.*

### Property 1: Sync audit detects symmetric difference

*For any* two sets of localization keys (XAML keys and LocalizationService keys), the sync audit SHALL correctly identify every key present in one set but missing from the other, reporting the source location for each missing key.

**Validates: Requirements 1.1, 1.2, 1.3**

### Property 2: Get() fallback chain correctness

*For any* registered String_Key and any language setting, calling `Get(key)` SHALL return: (1) the value from the current language dictionary if present, (2) the value from the English dictionary if the current language lacks the key, (3) the raw key only if no dictionary contains it.

**Validates: Requirements 2.2, 2.3**

### Property 3: Get() always returns non-empty for registered keys

*For any* String_Key that exists in at least one language dictionary, and *for any* supported language setting, `Get(key)` SHALL return a non-empty string.

**Validates: Requirements 2.4**

### Property 4: Vietnamese strings are NFC-normalized

*For any* Vietnamese translation value in LocalizationService, normalizing the string to Unicode NFC form SHALL produce an identical string (i.e., all Vietnamese text is already in NFC).

**Validates: Requirements 3.3**

### Property 5: Key convention compliance

*For any* key in XAML Resources, the key SHALL match PascalCase dot notation (`^[A-Z][a-zA-Z0-9]*(\.[A-Z][a-zA-Z0-9]*)*$`). *For any* key in LocalizationService, the key SHALL match lowercase dot notation (`^[a-z][a-z0-9]*(\.[a-z][a-zA-Z0-9]*)*$`).

**Validates: Requirements 4.1, 4.2, 4.3**

### Property 6: Key bijection between systems

*For any* XAML Resource key, there SHALL exist exactly one corresponding LocalizationService key equal to `xamlKey.ToLowerInvariant()`, and vice versa.

**Validates: Requirements 4.4**

### Property 7: Canonical terminology consistency

*For any* localization key that maps to a known technical concept (e.g., battery, storage, display), the Vietnamese translation SHALL contain the canonical Vietnamese term from the glossary, and the English translation SHALL contain the canonical English term.

**Validates: Requirements 6.1, 6.2, 6.3**

## Error Handling

| Tình huống | Xử lý |
|-----------|-------|
| Key không tồn tại trong cả hai dictionary | `Get()` trả về raw key (behavior hiện tại, giữ nguyên) |
| Language code không hợp lệ | Fallback về `"en"` dictionary |
| XAML resource file không load được | `App.xaml.cs` catch exception, giữ nguyên language hiện tại |
| Vietnamese string không NFC | Audit tool flag, developer sửa thủ công |

## Testing Strategy

### Property-Based Testing

Sử dụng **FsCheck** (thư viện PBT cho .NET/C#) kết hợp với xUnit.

Cấu hình: mỗi property test chạy tối thiểu 100 iterations.

Mỗi property test sẽ được annotate với comment:
```
// Feature: bilingual-localization, Property N: [property text]
// Validates: Requirements X.Y
```

### Unit Tests

Unit tests bổ sung cho:
- Specific examples: kiểm tra một số key cụ thể trả về đúng giá trị
- Edge cases: key rỗng, key có ký tự đặc biệt, language code không hợp lệ
- Integration: verify XAML resource loading hoạt động đúng khi switch language

### Test Coverage Plan

| Property | Test Type | Mô tả |
|----------|-----------|--------|
| P1 | Property (FsCheck) | Generate random key sets, verify audit output |
| P2 | Property (FsCheck) | Generate random keys + language settings, verify fallback |
| P3 | Property (FsCheck) | For all registered keys × all languages, Get returns non-empty |
| P4 | Property (FsCheck) | For all vi values, NFC normalization is identity |
| P5 | Property (FsCheck) | For all keys in each system, regex convention matches |
| P6 | Property (FsCheck) | For all XAML keys, lowercase version exists in C# dict and vice versa |
| P7 | Property (FsCheck) | For concept-mapped keys, canonical terms present in translations |
