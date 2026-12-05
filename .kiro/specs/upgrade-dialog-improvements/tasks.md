# Implementation Plan: Cải Thiện UpgradeDialog

## Overview

Localize hardcoded strings, áp dụng flat design, chuẩn hóa typography cho UpgradeDialog. Thêm localization keys mới vào XAML Resources và LocalizationService.

## Tasks

- [x] 1. Thêm localization keys mới vào XAML Resources
  - [x] 1.1 Thêm 9 keys mới vào `Strings.vi.xaml` (Upgrade.TrialEmailPrompt, Upgrade.StartTrialButton, Upgrade.BackButton, Upgrade.ErrorEmailRequired, Upgrade.ErrorEmailInvalid, Upgrade.TrialActivating, Upgrade.ErrorSystemService, Upgrade.ErrorGeneric, Upgrade.DefaultMessage)
    - Thêm vào section Dialog localization keys, sau các Upgrade.* keys hiện có
    - _Requirements: 1.4_
  - [x] 1.2 Thêm 9 keys mới vào `Strings.en.xaml` với English translations tương ứng
    - Thêm vào cùng section, cùng thứ tự với vi file
    - _Requirements: 1.4_

- [x] 2. Thêm localization keys mới vào LocalizationService
  - [x] 2.1 Thêm 9 keys mới vào `["vi"]` dictionary trong `LocalizationService.cs` (upgrade.trialEmailPrompt, upgrade.startTrialButton, upgrade.backButton, upgrade.errorEmailRequired, upgrade.errorEmailInvalid, upgrade.trialActivating, upgrade.errorSystemService, upgrade.errorGeneric, upgrade.defaultMessage)
    - Lowercase dot notation convention
    - _Requirements: 5.1, 5.2_
  - [x] 2.2 Thêm 9 keys mới vào `["en"]` dictionary trong `LocalizationService.cs`
    - _Requirements: 5.1, 5.2_
  - [x] 2.3 Viết property test: Upgrade key parity across localization systems (Property 1)
    - **Property 1: Upgrade key parity across localization systems**
    - **Validates: Requirements 1.4, 5.1, 5.2, 5.3**

- [x] 3. Cập nhật UpgradeDialog.xaml — Localize trial email panel
  - [x] 3.1 Thay hardcoded strings trong Trial Email Panel bằng DynamicResource bindings
    - `"Nhập email để bắt đầu dùng thử 7 ngày:"` → `{DynamicResource Upgrade.TrialEmailPrompt}`
    - `"Bắt đầu dùng thử"` → `{DynamicResource Upgrade.StartTrialButton}`
    - `"Quay lại"` → `{DynamicResource Upgrade.BackButton}`
    - _Requirements: 1.1, 1.2, 1.3_

- [x] 4. Cập nhật UpgradeDialog.xaml.cs — Localize code-behind strings
  - [x] 4.1 Thay hardcoded error/status messages bằng FindResource()
    - `"Vui lòng nhập email"` → `FindResource("Upgrade.ErrorEmailRequired")`
    - `"Email không hợp lệ"` → `FindResource("Upgrade.ErrorEmailInvalid")`
    - `"Đang đăng ký trial..."` → `FindResource("Upgrade.TrialActivating")`
    - `"Lỗi hệ thống: không tìm thấy LicenseService"` → `FindResource("Upgrade.ErrorSystemService")`
    - `$"Lỗi: {ex.Message}"` → `string.Format(FindResource("Upgrade.ErrorGeneric"), ex.Message)`
    - _Requirements: 2.1, 2.2, 2.3, 2.4_
  - [x] 4.2 Localize ShowDialog() default message
    - Thay hardcoded Vietnamese defaultMessage bằng format string từ resource
    - _Requirements: 2.5_

- [x] 5. Áp dụng Flat Design System cho UpgradeDialog.xaml
  - [x] 5.1 Bỏ LinearGradientBrush và DropShadowEffect
    - Header Border.Background: thay gradient bằng `{DynamicResource InfoLightBrush}` hoặc subtle solid color
    - Icon Border.Background: thay gradient bằng `{DynamicResource PrimaryBrush}`
    - Outer Border.Effect: xóa DropShadowEffect
    - _Requirements: 3.1, 3.2, 3.3_
  - [x] 5.2 Chuẩn hóa Typography theo design spec
    - FeatureNameText: FontSize 18 → 20
    - MessageText: FontSize 13 → 14
    - Button FontSize: 13 → 14
    - _Requirements: 4.1, 4.2, 4.3, 4.4_

- [x] 6. Checkpoint - Build verification
  - Build project để verify XAML syntax và C# compilation
  - Ensure all tests pass, ask the user if questions arise.

## Notes

- All tasks are required (comprehensive mode)
- Each task references specific requirements for traceability
- Property test validates key parity — other properties (convention, NFC, bijection) already covered by bilingual-localization spec
- Checkpoints ensure incremental validation
