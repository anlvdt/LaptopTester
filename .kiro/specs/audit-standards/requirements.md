# Requirements Document — Audit & Standards Compliance

## Introduction

LaptopTesterPro là ứng dụng WPF (.NET 8) chạy trên Windows, dùng để kiểm tra laptop cũ/refurbished tại Việt Nam và toàn cầu. Audit này đánh giá toàn bộ codebase theo các tiêu chuẩn quốc tế và thực tiễn tốt nhất, từ đó đưa ra danh sách cải tiến ưu tiên.

---

## Glossary

- **Fluent Design**: Ngôn ngữ thiết kế của Microsoft cho Windows 10/11 — light, depth, motion, material, scale
- **ISO 9241**: Tiêu chuẩn quốc tế về ergonomics của human-system interaction
- **ISO/IEC 25010**: Tiêu chuẩn chất lượng phần mềm — 8 đặc tính: functional suitability, performance, compatibility, usability, reliability, security, maintainability, portability
- **WCAG 2.1**: Web Content Accessibility Guidelines — áp dụng cho desktop app theo ISO 9241-171
- **IEC 62394**: Tiêu chuẩn về service diagnostic software cho consumer electronics
- **MVVM**: Model-View-ViewModel pattern — kiến trúc chuẩn cho WPF
- **WMI**: Windows Management Instrumentation — API đọc hardware info
- **Tester**: Kỹ thuật viên kiểm tra laptop tại cửa hàng/trung tâm bảo hành

---

## Requirements

### Requirement 1: Thiết kế UI theo chuẩn Windows Fluent Design

**User Story:** As a Windows user, I want the app to feel native and consistent with Windows 11 design language, so that I can use it intuitively without learning a new UI paradigm.

#### Acceptance Criteria

1. THE App SHALL use Segoe UI Variable as primary font (Windows 11 system font)
2. THE App SHALL maintain consistent color token usage — no hardcoded hex values in Views
3. WHEN a button is focused via keyboard, THE App SHALL display a visible focus ring (2px accent border) per WCAG 2.1 SC 2.4.7
4. THE App SHALL use Segoe MDL2 Assets or Segoe Fluent Icons for all iconography — no emoji as UI icons
5. THE App SHALL provide smooth transitions (150–300ms) for state changes per Fluent motion guidelines
6. THE App SHALL support window resize down to MinWidth=900, MinHeight=600 without layout breakage
7. WHEN WindowStyle=None is used, THE App SHALL implement custom title bar with minimize/maximize/close controls
8. THE App SHALL use CornerRadius consistent with Windows 11 (4–8px for cards, 6px for buttons)

---

### Requirement 2: Accessibility theo ISO 9241-171 và WCAG 2.1 AA

**User Story:** As a user with visual or motor impairments, I want to navigate the app using keyboard only, so that I can use the app without a mouse.

#### Acceptance Criteria

1. ALL interactive elements SHALL have AutomationProperties.Name set for screen reader support
2. ALL buttons SHALL have ToolTip defined for discoverability
3. THE App SHALL support Tab key navigation through all interactive elements in logical order
4. WHEN color is used to convey status (pass/fail/warning), THE App SHALL also use text or icon to convey the same information (not color alone)
5. THE App SHALL maintain minimum contrast ratio 4.5:1 for normal text (WCAG 2.1 SC 1.4.3)
6. THE App SHALL maintain minimum contrast ratio 3:1 for large text (≥18px bold or ≥24px regular)
7. ALL images and icons SHALL have accessible names or be marked as decorative
8. THE App SHALL respect Windows system accessibility settings (high contrast, large text)

---

### Requirement 3: Usability theo ISO 9241-11 (Effectiveness, Efficiency, Satisfaction)

**User Story:** As a laptop technician in Vietnam, I want to complete a full laptop diagnostic in under 10 minutes, so that I can serve more customers per day.

#### Acceptance Criteria

1. THE App SHALL display current test progress with percentage and estimated time remaining
2. WHEN a test completes, THE App SHALL show result immediately without requiring user action
3. THE App SHALL provide contextual help (collapsible guide) for each test module
4. WHEN an error occurs during testing, THE App SHALL display a clear, actionable error message in Vietnamese
5. THE App SHALL remember last used settings between sessions (language, theme preferences)
6. THE QuickTest Wizard SHALL complete all critical tests in a single guided flow without navigation
7. WHEN running on battery, THE App SHALL warn user if battery is below 30% before starting stress test
8. THE App SHALL provide a summary score (0–100) with clear verdict after completing tests

---

### Requirement 4: Reliability theo ISO/IEC 25010

**User Story:** As a technician, I want the app to never crash during testing, so that I don't lose test data mid-session.

#### Acceptance Criteria

1. ALL WMI queries SHALL have timeout (≤3 seconds) and graceful fallback on failure
2. ALL async operations SHALL handle OperationCanceledException gracefully
3. WHEN a hardware component is not detected, THE App SHALL display "Not Available" instead of crashing
4. THE App SHALL not block the UI thread for more than 100ms at any time
5. ALL file I/O operations SHALL be wrapped in try-catch with user-visible error feedback
6. THE App SHALL save test progress to disk every 60 seconds during long-running tests
7. WHEN the app is closed during a stress test, THE App SHALL restore system settings (brightness, power plan, volume)
8. THE App SHALL handle WMI namespace not found (root\wmi) gracefully on minimal Windows installations

---

### Requirement 5: Security theo ISO/IEC 25010

**User Story:** As a software vendor, I want the license system to be tamper-resistant, so that unauthorized copies cannot be used commercially.

#### Acceptance Criteria

1. THE LicenseService SHALL encrypt license data using AES-256 before writing to disk
2. THE LicenseService SHALL detect clock tampering by comparing system time with last-known time
3. THE LicenseService SHALL bind trial to machine hardware ID (CPU + Motherboard + BIOS serial)
4. WHEN running as Administrator, THE App SHALL NOT use UseShellExecute=true with URL strings directly
5. THE App SHALL NOT store API keys or secrets in plaintext in source code
6. THE App SHALL NOT log personally identifiable information (email, license key) to debug files
7. THE LicenseService SHALL validate server response integrity before accepting license activation
8. THE App SHALL use HTTPS for all network communications

---

### Requirement 6: Diagnostic Accuracy theo IEC 62394 và Industry Standards

**User Story:** As a buyer of a used laptop, I want accurate hardware diagnostics, so that I can make an informed purchase decision.

#### Acceptance Criteria

1. THE BatteryTestService SHALL report battery health as (FullChargeCapacity / DesignCapacity × 100%)
2. WHEN battery health > 110%, THE App SHALL flag as possible aftermarket/recelled battery
3. THE StorageTestService SHALL read SMART data and flag drives with reallocated sectors > 0
4. THE App SHALL detect CPU throttling (performance < 80% of rated TDP) and report as warning
5. THE AntiFakeService SHALL cross-reference reported specs against known hardware database
6. WHEN hardware specs cannot be verified, THE App SHALL display confidence level (High/Medium/Low)
7. THE App SHALL distinguish between "test not run" and "test failed" in all reports
8. THE EvaluationService SHALL use proportional scoring — skipped tests SHALL NOT penalize the score

---

### Requirement 7: Localization và Internationalization

**User Story:** As a Vietnamese technician, I want the app in Vietnamese, so that I can understand all test results without translation.

#### Acceptance Criteria

1. ALL user-visible strings SHALL be defined in resource dictionaries (Strings.vi.xaml, Strings.en.xaml)
2. THE App SHALL support runtime language switching without restart
3. ALL numeric values SHALL use culture-appropriate formatting (decimal separator, thousand separator)
4. ALL date/time values SHALL display in user's local timezone
5. THE App SHALL default to Vietnamese (vi-VN) on Vietnamese Windows installations
6. WHEN a localization key is missing, THE App SHALL display the key name as fallback (not crash)
7. THE App SHALL support UTF-8 encoding for all file I/O (Vietnamese diacritics)

---

### Requirement 8: Performance theo ISO/IEC 25010

**User Story:** As a technician, I want the app to start quickly and respond instantly, so that I don't waste time waiting.

#### Acceptance Criteria

1. THE App SHALL display the main window within 3 seconds of launch on a mid-range laptop
2. THE App SHALL initialize hardware detection on a background thread (not UI thread)
3. WHEN loading hardware info, THE App SHALL show skeleton loading placeholders
4. THE App SHALL not consume more than 200MB RAM during normal operation (non-stress-test)
5. THE App SHALL release all resources (WMI connections, file handles) when navigating away from a view
6. ALL WMI queries SHALL be executed in parallel where possible to reduce total load time
7. THE App SHALL cache hardware info for 60 seconds to avoid redundant WMI queries

---

### Requirement 9: Maintainability và Code Quality

**User Story:** As a developer, I want the codebase to be clean and well-structured, so that I can add new test modules without breaking existing ones.

#### Acceptance Criteria

1. ALL services SHALL be registered via dependency injection (not instantiated directly in ViewModels)
2. ALL ViewModels SHALL use ICommand pattern (RelayCommand/AsyncRelayCommand) — no code-behind logic
3. THE App SHALL have no duplicate code for URL opening (centralized in UrlHelper)
4. ALL exception handlers SHALL NOT silently swallow exceptions without logging
5. THE App SHALL have unit tests covering EvaluationService scoring logic
6. ALL public service methods SHALL have XML documentation comments
7. THE App SHALL have no compiler warnings in Release build
8. ALL magic numbers (timeouts, thresholds) SHALL be defined as named constants

---

### Requirement 10: Trải nghiệm người dùng Việt Nam (Vietnam-specific UX)

**User Story:** As a Vietnamese laptop shop owner, I want the app to understand Vietnamese market context, so that the valuations and recommendations are relevant to local prices.

#### Acceptance Criteria

1. THE ValuationService SHALL use VND (Vietnamese Dong) as default currency for Vietnamese locale
2. THE App SHALL include Vietnamese laptop brands common in Vietnam market (Asus, Acer, Dell, HP, Lenovo, MSI)
3. THE AntiFakeService SHALL detect common fake/upgraded specs seen in Vietnamese second-hand market
4. THE ReportService SHALL generate reports in Vietnamese with proper diacritics
5. THE App SHALL include guidance specific to Vietnamese buying/selling context in help texts
6. WHEN detecting battery chemistry, THE App SHALL note that most laptops in Vietnam use Li-ion or Li-Po
7. THE App SHALL support export to PDF with Vietnamese font rendering (Unicode)
