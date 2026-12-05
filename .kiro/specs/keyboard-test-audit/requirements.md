# Requirements Document

## Introduction

Audit và sửa lỗi toàn diện cho Keyboard Test Modal (KeyboardTestView) và phần keyboard metrics trong QuickTestWizardView. Hiện tại có nhiều chuỗi hardcoded tiếng Anh không qua hệ thống localization, sử dụng emoji làm icon thay vì Segoe MDL2 Assets, và một số vấn đề UI/UX cần cải thiện. Spec này bao gồm việc thêm localization keys mới, thay thế emoji bằng icon font, và đảm bảo tính nhất quán với phần còn lại của ứng dụng.

## Glossary

- **KeyboardTestView**: UserControl hiển thị bàn phím ảo để test từng phím, nằm trong `src/LaptopTesterPro.UI/Views/KeyboardTestView.xaml`
- **QuickTestWizardView**: UserControl hiển thị wizard test nhanh, chứa panel keyboard metrics, nằm trong `src/LaptopTesterPro.UI/Views/QuickTestWizardView.xaml`
- **XAML_Resources**: Các file `Strings.en.xaml` và `Strings.vi.xaml` chứa cặp key-value cho localization
- **LocalizationService**: Class C# chứa dictionary in-code cho code-behind và service layer
- **Hardcoded_String**: Chuỗi text hiển thị cho người dùng được viết trực tiếp trong XAML hoặc C# thay vì tham chiếu qua localization key
- **Segoe_MDL2_Assets**: Font icon của Windows dùng cho WPF, thay thế emoji trong giao diện chuyên nghiệp
- **Fn_Lock_Banner**: Banner cảnh báo hiển thị khi phát hiện Fn Lock đang tắt, khiến F1-F12 gửi media commands

## Requirements

### Requirement 1: Localize hardcoded strings trong KeyboardTestView

**User Story:** Là người dùng Việt Nam, tôi muốn tất cả text trong Keyboard Test Modal hiển thị bằng ngôn ngữ đã chọn, để trải nghiệm nhất quán với phần còn lại của ứng dụng.

#### Acceptance Criteria

1. WHEN the Fn_Lock_Banner is displayed, THE KeyboardTestView SHALL show the warning title from XAML_Resources key `Keyboard.FnLockTitle` instead of hardcoded "Fn Lock is OFF"
2. WHEN the Fn_Lock_Banner is displayed, THE KeyboardTestView SHALL show the warning description from XAML_Resources key `Keyboard.FnLockDesc` instead of hardcoded English text
3. THE KeyboardTestView SHALL display the N-Key label from XAML_Resources key `Keyboard.NKey` instead of hardcoded "N-Key:"
4. THE KeyboardTestView SHALL display the Held label from XAML_Resources key `Keyboard.Held` instead of hardcoded "Held:"
5. THE KeyboardTestView SHALL display the Response label from XAML_Resources key `Keyboard.Response` instead of hardcoded "Response:"
6. THE XAML_Resources SHALL contain both English and Vietnamese translations for every newly added Keyboard localization key

### Requirement 2: Localize hardcoded strings trong QuickTestWizardView keyboard section

**User Story:** Là người dùng, tôi muốn phần keyboard metrics trong Quick Test cũng hiển thị đúng ngôn ngữ, để không bị lẫn lộn giữa tiếng Anh và tiếng Việt.

#### Acceptance Criteria

1. THE QuickTestWizardView SHALL display the N-Key Rollover label from XAML_Resources key `Keyboard.NKeyRollover` instead of hardcoded "N-Key Rollover"
2. THE QuickTestWizardView SHALL display the Response Time label from XAML_Resources key `Keyboard.ResponseTime` instead of hardcoded "Response Time"
3. THE QuickTestWizardView SHALL display the Fn Lock label from XAML_Resources key `Keyboard.FnLock` instead of hardcoded "Fn Lock"
4. THE QuickTestWizardView SHALL display the Fn Lock status text from XAML_Resources keys instead of hardcoded "✓ ON" and "⚠ OFF"
5. THE XAML_Resources SHALL contain both English and Vietnamese translations for every newly added QuickTest keyboard localization key

### Requirement 3: Thay thế emoji bằng Segoe MDL2 Assets icon

**User Story:** Là developer, tôi muốn giao diện sử dụng icon font nhất quán thay vì emoji, để ứng dụng trông chuyên nghiệp và hiển thị đồng nhất trên mọi máy.

#### Acceptance Criteria

1. WHEN the Fn_Lock_Banner displays a warning icon, THE KeyboardTestView SHALL use a Segoe MDL2 Assets glyph (e.g., `&#xE7BA;` Warning) instead of the emoji "⚠"
2. WHEN the Fn Lock status shows OFF in QuickTestWizardView, THE view SHALL use a Segoe MDL2 Assets glyph instead of the emoji "⚠"
3. WHEN the Fn Lock status shows ON in QuickTestWizardView, THE view SHALL use a Segoe MDL2 Assets glyph (e.g., `&#xE73E;` CheckMark) instead of the text "✓"

### Requirement 4: Đồng bộ localization keys mới vào LocalizationService

**User Story:** Là developer, tôi muốn các key mới được thêm vào cả XAML Resources và LocalizationService, để hai hệ thống luôn đồng bộ.

#### Acceptance Criteria

1. WHEN new Keyboard localization keys are added to XAML_Resources, THE LocalizationService SHALL contain corresponding entries in both `["en"]` and `["vi"]` dictionaries
2. THE LocalizationService keys SHALL follow lowercase dot notation convention (e.g., `keyboard.fnlocktitle`, `keyboard.nkey`)
3. THE XAML_Resources keys SHALL follow PascalCase dot notation convention (e.g., `Keyboard.FnLockTitle`, `Keyboard.NKey`)

### Requirement 5: Đảm bảo tính nhất quán UI với design system

**User Story:** Là người dùng, tôi muốn Keyboard Test Modal tuân thủ design system của ứng dụng, để giao diện đồng nhất và chuyên nghiệp.

#### Acceptance Criteria

1. THE Fn_Lock_Banner SHALL use DynamicResource color references instead of hardcoded hex colors for text (e.g., replace `Foreground="#F59E0B"` with `Foreground="{DynamicResource Warning}"`)
2. THE Fn_Lock_Banner background and border SHALL use DynamicResource references instead of hardcoded hex colors with alpha (e.g., replace `Background="#2EF59E0B"` with `Background="{DynamicResource WarningSubtle}"`)
3. WHEN the HelpArrow toggle is clicked, THE KeyboardTestView SHALL rotate the arrow icon to indicate expanded/collapsed state
