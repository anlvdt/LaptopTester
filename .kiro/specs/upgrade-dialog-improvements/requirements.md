# Requirements Document

## Introduction

Cải thiện UpgradeDialog của LaptopTesterPro để tuân thủ Flat Design System và hệ thống song ngữ Anh-Việt. Hiện tại dialog có hardcoded Vietnamese strings trong trial email panel và code-behind, sử dụng gradients/shadows không đúng flat design, và font sizes chưa chuẩn theo design spec. Mục tiêu là localize toàn bộ strings, áp dụng flat design, và chuẩn hóa typography.

## Glossary

- **UpgradeDialog**: Window `UpgradeDialog.xaml` hiển thị khi user truy cập tính năng Pro bị khóa, cho phép dùng thử hoặc mua license
- **Trial_Email_Panel**: Panel nhập email để kích hoạt trial 7 ngày, hiện ẩn mặc định và hiện khi user click "Dùng thử"
- **Flat_Design_System**: Hệ thống thiết kế 2D, minimalist, không shadows/gradients, sử dụng Color_Palette đã định nghĩa trong FlatDesignColors.xaml
- **XAML_Resources**: Các file `Strings.en.xaml` và `Strings.vi.xaml` chứa cặp key-value cho localization
- **LocalizationService**: Class C# chứa dictionary in-code cho code-behind localization
- **ShowDialog_Method**: Static method `UpgradeDialog.ShowDialog()` dùng để hiển thị dialog từ ViewModels

## Requirements

### Requirement 1: Localize hardcoded strings trong UpgradeDialog XAML

**User Story:** Là người dùng, tôi muốn trial email panel hiển thị đúng ngôn ngữ đã chọn, để trải nghiệm nhất quán khi dùng English hoặc Vietnamese.

#### Acceptance Criteria

1. THE UpgradeDialog trial email prompt text SHALL use a DynamicResource binding to XAML_Resources key `Upgrade.TrialEmailPrompt` instead of hardcoded Vietnamese
2. THE UpgradeDialog "Bắt đầu dùng thử" button SHALL use a DynamicResource binding to XAML_Resources key `Upgrade.StartTrialButton` instead of hardcoded Vietnamese
3. THE UpgradeDialog "Quay lại" button SHALL use a DynamicResource binding to XAML_Resources key `Upgrade.BackButton` instead of hardcoded Vietnamese
4. THE XAML_Resources SHALL contain both English and Vietnamese translations for every new Upgrade dialog key

### Requirement 2: Localize hardcoded strings trong UpgradeDialog code-behind

**User Story:** Là người dùng, tôi muốn error messages và status messages trong trial flow hiển thị đúng ngôn ngữ, để tôi hiểu được thông báo lỗi.

#### Acceptance Criteria

1. WHEN email validation fails due to empty input, THE UpgradeDialog SHALL display a localized error message from XAML_Resources key `Upgrade.ErrorEmailRequired`
2. WHEN email validation fails due to invalid format, THE UpgradeDialog SHALL display a localized error message from XAML_Resources key `Upgrade.ErrorEmailInvalid`
3. WHEN trial activation is in progress, THE UpgradeDialog SHALL display a localized status message from XAML_Resources key `Upgrade.TrialActivating`
4. WHEN LicenseService is unavailable, THE UpgradeDialog SHALL display a localized error message from XAML_Resources key `Upgrade.ErrorSystemService`
5. THE ShowDialog_Method default message SHALL use a localized string from XAML_Resources instead of hardcoded Vietnamese

### Requirement 3: Áp dụng Flat Design System cho UpgradeDialog

**User Story:** Là người dùng, tôi muốn UpgradeDialog có giao diện nhất quán với phần còn lại của ứng dụng, để trải nghiệm chuyên nghiệp và đồng bộ.

#### Acceptance Criteria

1. THE UpgradeDialog header SHALL NOT use LinearGradientBrush backgrounds
2. THE UpgradeDialog icon border SHALL NOT use LinearGradientBrush backgrounds
3. THE UpgradeDialog outer border SHALL NOT use DropShadowEffect
4. THE UpgradeDialog SHALL use colors from the defined Flat_Design_System Color_Palette (Primary #3B82F6, Border #E2E8F0, etc.)
5. THE UpgradeDialog buttons SHALL use flat button styles (PrimaryButton, SecondaryButton) without shadows or gradients

### Requirement 4: Chuẩn hóa Typography theo Design Spec

**User Story:** Là người dùng, tôi muốn text trong UpgradeDialog có kích thước nhất quán với design system, để giao diện dễ đọc.

#### Acceptance Criteria

1. THE UpgradeDialog body text SHALL use FontSize 14 (body standard) instead of FontSize 13
2. THE UpgradeDialog feature name title SHALL use FontSize 20 (H2 standard) instead of FontSize 18
3. THE UpgradeDialog button text SHALL use FontSize 14 (body standard) instead of FontSize 13
4. THE UpgradeDialog small/label text SHALL use FontSize 12 (small standard)

### Requirement 5: Đồng bộ localization keys mới vào LocalizationService

**User Story:** Là developer, tôi muốn các key mới cho UpgradeDialog cũng có trong LocalizationService, để code-behind có thể truy cập translations khi cần.

#### Acceptance Criteria

1. THE LocalizationService SHALL contain English and Vietnamese translations for all new Upgrade dialog keys added to XAML_Resources
2. THE new keys in LocalizationService SHALL follow lowercase dot notation convention (e.g., `upgrade.trialEmailPrompt`)
3. THE new keys in XAML_Resources SHALL follow PascalCase dot notation convention (e.g., `Upgrade.TrialEmailPrompt`)
