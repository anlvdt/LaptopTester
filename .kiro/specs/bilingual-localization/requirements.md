# Requirements Document

## Introduction

Chuẩn hóa hệ thống song ngữ Anh-Việt (có dấu) cho ứng dụng LaptopTester. Hiện tại ứng dụng có hai hệ thống localization song song: (1) XAML ResourceDictionary (`Strings.en.xaml`, `Strings.vi.xaml`) dùng cho UI binding, và (2) C# `LocalizationService` với dictionary in-code chỉ có tiếng Việt, fallback về key khi chọn English. Mục tiêu là đồng bộ hai hệ thống, đảm bảo mọi key đều có bản dịch Anh-Việt đầy đủ, chính xác dấu tiếng Việt, và loại bỏ các string hardcode còn sót.

## Glossary

- **XAML_Resources**: Các file `Strings.en.xaml` và `Strings.vi.xaml` trong thư mục `Resources/`, chứa cặp key-value dùng cho WPF data binding
- **LocalizationService**: Class C# `LocalizationService` trong `LaptopTesterPro.Core`, chứa dictionary in-code dùng cho code-behind và service layer
- **String_Key**: Định danh duy nhất cho một chuỗi dịch, ví dụ `"Nav.Home"` (XAML) hoặc `"nav.home"` (C#)
- **Vietnamese_Diacritics**: Hệ thống dấu tiếng Việt bao gồm dấu thanh (sắc, huyền, hỏi, ngã, nặng) và dấu chữ (ă, â, đ, ê, ô, ơ, ư)
- **Sync_Audit**: Quá trình so sánh và đối chiếu key giữa hai hệ thống localization
- **Key_Convention**: Quy tắc đặt tên key — PascalCase dot notation cho XAML (e.g., `Nav.Home`), lowercase dot notation cho C# (e.g., `nav.home`)

## Requirements

### Requirement 1: Đồng bộ key giữa XAML Resources và LocalizationService

**User Story:** Là developer, tôi muốn hai hệ thống localization có cùng bộ key, để tránh tình trạng UI hiển thị khác với logic code-behind.

#### Acceptance Criteria

1. THE Sync_Audit SHALL identify all String_Key entries present in XAML_Resources but missing from LocalizationService
2. THE Sync_Audit SHALL identify all String_Key entries present in LocalizationService but missing from XAML_Resources
3. WHEN a String_Key exists in one system but not the other, THE Sync_Audit SHALL report the missing key with its source location
4. THE LocalizationService SHALL contain translations in both English and Vietnamese for every String_Key that exists in XAML_Resources

### Requirement 2: Bổ sung bản dịch English cho LocalizationService

**User Story:** Là developer, tôi muốn LocalizationService có dictionary English đầy đủ, để khi chuyển sang English thì service layer trả về bản dịch thay vì trả về key.

#### Acceptance Criteria

1. THE LocalizationService SHALL contain an `["en"]` dictionary with English translations for every String_Key in the `["vi"]` dictionary
2. WHEN the current language is set to English, THE LocalizationService SHALL return the English translation instead of the raw key
3. WHEN a String_Key is missing from the current language dictionary, THE LocalizationService SHALL fall back to the English dictionary before returning the raw key
4. THE LocalizationService `Get` method SHALL return a non-empty translated string for every registered String_Key regardless of the current language setting

### Requirement 3: Chuẩn hóa dấu tiếng Việt

**User Story:** Là người dùng Việt Nam, tôi muốn tất cả text tiếng Việt hiển thị đúng dấu, để giao diện chuyên nghiệp và dễ đọc.

#### Acceptance Criteria

1. THE XAML_Resources Vietnamese file SHALL contain Vietnamese_Diacritics for all Vietnamese text values
2. THE LocalizationService Vietnamese dictionary SHALL contain Vietnamese_Diacritics for all Vietnamese text values
3. WHEN a Vietnamese translation contains a word that requires diacritics, THE translation SHALL use the correct Unicode diacritical marks (NFC normalization)
4. IF a Vietnamese translation is missing diacritics for a word that requires diacritics, THEN THE Sync_Audit SHALL flag the entry as needing correction

### Requirement 4: Chuẩn hóa convention đặt tên key

**User Story:** Là developer, tôi muốn tất cả String_Key tuân theo một convention nhất quán, để dễ bảo trì và tránh trùng lặp.

#### Acceptance Criteria

1. THE XAML_Resources SHALL use PascalCase dot notation for all String_Key entries (e.g., `"Nav.Home"`, `"Dashboard.Title"`)
2. THE LocalizationService SHALL use lowercase dot notation for all String_Key entries (e.g., `"nav.home"`, `"dashboard.title"`)
3. WHEN a String_Key does not follow the Key_Convention of its system, THE Sync_Audit SHALL flag the entry as non-compliant
4. THE system SHALL maintain a one-to-one correspondence between XAML_Resources keys and LocalizationService keys based on Key_Convention

### Requirement 5: Loại bỏ hardcoded strings

**User Story:** Là developer, tôi muốn tất cả user-facing strings được quản lý qua hệ thống localization, để chuyển ngôn ngữ hoạt động hoàn chỉnh.

#### Acceptance Criteria

1. WHEN a XAML view contains a hardcoded user-facing string (not bound to a resource key), THE Sync_Audit SHALL flag the string for extraction
2. WHEN a C# code file contains a hardcoded user-facing string displayed to the user, THE Sync_Audit SHALL flag the string for extraction
3. THE system SHALL provide both English and Vietnamese translations for every newly extracted String_Key

### Requirement 6: Đảm bảo tính nhất quán nội dung dịch

**User Story:** Là người dùng, tôi muốn cùng một khái niệm được dịch giống nhau ở mọi nơi trong ứng dụng, để tránh nhầm lẫn.

#### Acceptance Criteria

1. WHEN multiple String_Key entries refer to the same UI concept (e.g., battery, storage, display), THE translations SHALL use identical terminology for that concept
2. THE Vietnamese translations SHALL use the canonical terms defined in the glossary for technical concepts (e.g., "Ổ Cứng" cho storage, "Pin" cho battery, "Màn Hình" cho display)
3. THE English translations SHALL use the canonical terms defined in the glossary for technical concepts (e.g., "Storage" consistently, "Battery" consistently, "Display" consistently)
