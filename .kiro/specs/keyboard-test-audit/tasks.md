# Implementation Plan: Keyboard Test Audit

## Overview

Thay thế hardcoded strings, emoji icons, và hex colors trong KeyboardTestView và QuickTestWizardView. Thêm localization keys mới vào cả XAML Resources và LocalizationService.

## Tasks

- [x] 1. Thêm localization keys mới vào XAML Resources
  - [x] 1.1 Thêm 10 keys mới vào `Strings.en.xaml`
    - Keyboard.FnLockTitle, Keyboard.FnLockDesc, Keyboard.NKey, Keyboard.Held, Keyboard.Response
    - Keyboard.NKeyRollover, Keyboard.ResponseTime, Keyboard.FnLock, Keyboard.FnLockOn, Keyboard.FnLockOff
    - Đặt trong section `<!-- Keyboard Test -->` cùng các keys hiện có
    - _Requirements: 1.6, 2.5_
  - [x] 1.2 Thêm 10 keys mới vào `Strings.vi.xaml`
    - Cùng keys như en, với Vietnamese translations theo bảng trong design.md
    - _Requirements: 1.6, 2.5_
  - [x] 1.3 Thêm 10 keys mới vào LocalizationService `["en"]` và `["vi"]` dictionaries
    - Lowercase dot notation: keyboard.fnlocktitle, keyboard.fnlockdesc, keyboard.nkey, keyboard.held, keyboard.response, keyboard.nkeyrollover, keyboard.responsetime, keyboard.fnlock, keyboard.fnlockon, keyboard.fnlockoff
    - Đặt trong section `// ===== KEYBOARD TEST =====`
    - _Requirements: 4.1, 4.2, 4.3_

- [x] 2. Cập nhật KeyboardTestView.xaml
  - [x] 2.1 Thay hardcoded strings bằng DynamicResource
    - "Fn Lock is OFF" → `{DynamicResource Keyboard.FnLockTitle}`
    - "F1-F12 keys are sending..." → `{DynamicResource Keyboard.FnLockDesc}`
    - "N-Key:" → `{DynamicResource Keyboard.NKey}`
    - "Held:" → `{DynamicResource Keyboard.Held}`
    - "Response:" → `{DynamicResource Keyboard.Response}`
    - _Requirements: 1.1, 1.2, 1.3, 1.4, 1.5_
  - [x] 2.2 Thay emoji ⚠ bằng Segoe MDL2 Assets icon
    - Thay `Text="⚠"` bằng `Text="&#xE7BA;" FontFamily="Segoe MDL2 Assets"`
    - _Requirements: 3.1_
  - [x] 2.3 Thay hardcoded hex colors bằng DynamicResource
    - `Foreground="#F59E0B"` → `Foreground="{DynamicResource Warning}"`
    - `Background="#2EF59E0B"` → `Background="{DynamicResource WarningSubtle}"`
    - `BorderBrush="#80F59E0B"` → `BorderBrush="{DynamicResource WarningLight}"`
    - _Requirements: 5.1, 5.2_
  - [x] 2.4 Fix HelpArrow toggle trong code-behind
    - Trong `OnHelpClick`, toggle `HelpArrow.Text` giữa `"\uE76C"` (down) và `"\uE76B"` (up)
    - _Requirements: 5.3_

- [x] 3. Cập nhật QuickTestWizardView.xaml
  - [x] 3.1 Thay hardcoded strings bằng DynamicResource
    - "N-Key Rollover" → `{DynamicResource Keyboard.NKeyRollover}`
    - "Response Time" → `{DynamicResource Keyboard.ResponseTime}`
    - "Fn Lock" → `{DynamicResource Keyboard.FnLock}`
    - _Requirements: 2.1, 2.2, 2.3_
  - [x] 3.2 Thay emoji/text icons bằng Segoe MDL2 Assets
    - "✓ ON" → `&#xE73E;` (CheckMark) + `{DynamicResource Keyboard.FnLockOn}`
    - "⚠ OFF" → `&#xE7BA;` (Warning) + `{DynamicResource Keyboard.FnLockOff}`
    - _Requirements: 2.4, 3.2, 3.3_

- [x] 4. Checkpoint - Build và verify
  - Build solution và verify không có errors
  - Ensure all tests pass, ask the user if questions arise.

- [x] 5. Write property tests
  - [x] 5.1 Write property test: New keyboard keys have both en and vi translations
    - **Property 1: New keyboard localization keys have both English and Vietnamese translations**
    - **Validates: Requirements 1.6, 2.5**
  - [x] 5.2 Write property test: New keyboard keys are synchronized between XAML and LocalizationService
    - **Property 2: New keyboard keys in LocalizationService are synchronized with XAML Resources**
    - **Validates: Requirements 4.1, 4.2, 4.3**

- [x] 6. Final checkpoint
  - Ensure all tests pass, ask the user if questions arise.

## Notes

- Tasks marked with `*` are optional — currently none are optional (comprehensive mode)
- Tất cả thay đổi XAML dùng DynamicResource (không phải StaticResource) để support theme switching
- LocalizationService keys dùng lowercase dot notation, XAML keys dùng PascalCase dot notation
- FsCheck đã có sẵn trong project test
