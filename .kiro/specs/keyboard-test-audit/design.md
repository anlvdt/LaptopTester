# Design Document: Keyboard Test Audit

## Overview

Audit và sửa lỗi cho KeyboardTestView và QuickTestWizardView keyboard section. Thay thế tất cả hardcoded strings bằng localization keys, thay emoji bằng Segoe MDL2 Assets icon, và chuẩn hóa colors theo design system. Scope giới hạn ở 2 file XAML chính, 2 file XAML resources, và LocalizationService.

## Architecture

Không thay đổi kiến trúc. Chỉ cập nhật:
- `KeyboardTestView.xaml` — thay hardcoded strings + emoji + hex colors
- `QuickTestWizardView.xaml` — thay hardcoded strings + emoji
- `Strings.en.xaml` — thêm keys mới
- `Strings.vi.xaml` — thêm keys mới
- `LocalizationService.cs` — thêm keys mới vào cả `["en"]` và `["vi"]`

## Components and Interfaces

### Affected Files

| File | Changes |
|------|---------|
| `KeyboardTestView.xaml` | Replace 5 hardcoded strings, 1 emoji, 3 hex colors |
| `QuickTestWizardView.xaml` | Replace 5 hardcoded strings, 2 emoji/text icons |
| `Strings.en.xaml` | Add ~10 new keys |
| `Strings.vi.xaml` | Add ~10 new keys |
| `LocalizationService.cs` | Add ~10 new keys to both `["en"]` and `["vi"]` |

### New Localization Keys

| XAML Key | C# Key | English | Vietnamese |
|----------|--------|---------|------------|
| `Keyboard.FnLockTitle` | `keyboard.fnlocktitle` | Fn Lock is OFF | Fn Lock đang TẮT |
| `Keyboard.FnLockDesc` | `keyboard.fnlockdesc` | F1-F12 keys are sending media commands. Press Fn+Esc to toggle Fn Lock so function keys register correctly. | Phím F1-F12 đang gửi lệnh media. Nhấn Fn+Esc để bật Fn Lock để các phím chức năng hoạt động đúng. |
| `Keyboard.NKey` | `keyboard.nkey` | N-Key: | N-Key: |
| `Keyboard.Held` | `keyboard.held` | Held: | Đang giữ: |
| `Keyboard.Response` | `keyboard.response` | Response: | Phản hồi: |
| `Keyboard.NKeyRollover` | `keyboard.nkeyrollover` | N-Key Rollover | N-Key Rollover |
| `Keyboard.ResponseTime` | `keyboard.responsetime` | Response Time | Thời Gian Phản Hồi |
| `Keyboard.FnLock` | `keyboard.fnlock` | Fn Lock | Fn Lock |
| `Keyboard.FnLockOn` | `keyboard.fnlockon` | ON | BẬT |
| `Keyboard.FnLockOff` | `keyboard.fnlockoff` | OFF | TẮT |

### Icon Replacements

| Location | Current | Replacement |
|----------|---------|-------------|
| KeyboardTestView Fn Lock Banner | Emoji `⚠` | `&#xE7BA;` (Warning, Segoe MDL2 Assets) |
| QuickTestWizardView Fn Lock OFF | `⚠ OFF` | `&#xE7BA;` + localized "OFF" |
| QuickTestWizardView Fn Lock ON | `✓ ON` | `&#xE73E;` (CheckMark) + localized "ON" |

### Color Replacements (KeyboardTestView Fn Lock Banner)

| Current | Replacement |
|---------|-------------|
| `Foreground="#F59E0B"` | `Foreground="{DynamicResource Warning}"` |
| `Background="#2EF59E0B"` | `Background="{DynamicResource WarningSubtle}"` |
| `BorderBrush="#80F59E0B"` | `BorderBrush="{DynamicResource Warning}"` with `Opacity="0.5"` or use `WarningLight` |

### HelpArrow Toggle Improvement

Current: Arrow text changes between `&#xE76C;` (ChevronDown) but doesn't toggle.
Fix: In `OnHelpClick`, update `HelpArrow.Text` to toggle between `&#xE76C;` (down) and `&#xE76B;` (up).

## Data Models

Không thay đổi data models.

## Correctness Properties

*A property is a characteristic or behavior that should hold true across all valid executions of a system — essentially, a formal statement about what the system should do. Properties serve as the bridge between human-readable specifications and machine-verifiable correctness guarantees.*

### Property 1: New keyboard localization keys have both English and Vietnamese translations

*For any* newly added keyboard localization key in XAML_Resources, both `Strings.en.xaml` and `Strings.vi.xaml` SHALL contain a non-empty value for that key.

**Validates: Requirements 1.6, 2.5**

### Property 2: New keyboard keys in LocalizationService are synchronized with XAML Resources

*For any* newly added keyboard localization key in XAML_Resources (matching pattern `Keyboard.*`), a corresponding lowercase dot notation key SHALL exist in LocalizationService with non-empty values in both `["en"]` and `["vi"]` dictionaries.

**Validates: Requirements 4.1, 4.2, 4.3**

## Error Handling

- Nếu localization key không tìm thấy, WPF DynamicResource sẽ hiển thị empty string (hành vi mặc định)
- LocalizationService `Get()` method đã có fallback chain: current language → English → raw key

## Testing Strategy

### Property-Based Testing

- Sử dụng FsCheck (đã có trong project) cho property tests
- Minimum 100 iterations per property test
- Mỗi property test reference design document property number

### Unit Tests

- Verify specific XAML keys exist in both language files
- Verify LocalizationService returns non-empty for new keys
- Verify no hardcoded strings remain in target views (grep-based check)

### Test Configuration

- Framework: xUnit + FsCheck (existing setup)
- Tag format: **Feature: keyboard-test-audit, Property {N}: {title}**
