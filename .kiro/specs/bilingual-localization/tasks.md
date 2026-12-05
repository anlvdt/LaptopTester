# Implementation Plan: Chuẩn Hóa Song Ngữ Anh-Việt

## Overview

Bổ sung English dictionary cho LocalizationService, đồng bộ key giữa XAML Resources và C# dictionary, chuẩn hóa dấu tiếng Việt, extract hardcoded strings, và đảm bảo thuật ngữ nhất quán. Sử dụng FsCheck cho property-based testing.

## Tasks

- [x] 1. Bổ sung `["en"]` dictionary cho LocalizationService
  - [x] 1.1 Thêm `["en"]` dictionary vào `_translations` trong `LocalizationService.cs` với English translations cho mọi key hiện có trong `["vi"]` dictionary
    - Dịch tất cả ~400+ entries từ Vietnamese sang English
    - Đảm bảo mọi key trong `["vi"]` đều có trong `["en"]`
    - Tham khảo `Strings.en.xaml` cho các translations đã có sẵn
    - _Requirements: 2.1, 2.2_
  - [x] 1.2 Viết property test: Get() fallback chain correctness (Property 2)
    - **Property 2: Get() fallback chain correctness**
    - **Validates: Requirements 2.2, 2.3**
  - [x] 1.3 Viết property test: Get() always returns non-empty (Property 3)
    - **Property 3: Get() always returns non-empty for registered keys**
    - **Validates: Requirements 2.4**

- [x] 2. Checkpoint - Verify English dictionary
  - Ensure all tests pass, ask the user if questions arise.

- [x] 3. Đồng bộ key giữa XAML Resources và LocalizationService
  - [x] 3.1 Audit và bổ sung key thiếu trong LocalizationService (keys có trong XAML nhưng thiếu trong C#)
    - So sánh key sets giữa `Strings.en.xaml` và `LocalizationService["en"]`
    - Thêm missing keys vào cả `["en"]` và `["vi"]` dictionaries
    - _Requirements: 1.1, 1.2, 1.4_
  - [x] 3.2 Audit và bổ sung key thiếu trong XAML Resources (keys có trong C# nhưng thiếu trong XAML)
    - So sánh key sets giữa `LocalizationService` và `Strings.en.xaml` / `Strings.vi.xaml`
    - Thêm missing keys vào cả hai XAML files
    - _Requirements: 1.1, 1.2_
  - [x] 3.3 Viết property test: Key bijection between systems (Property 6)
    - **Property 6: Key bijection between systems**
    - **Validates: Requirements 4.4**

- [x] 4. Chuẩn hóa key convention và dấu tiếng Việt
  - [x] 4.1 Sửa các key không đúng convention trong cả hai hệ thống
    - XAML: PascalCase dot notation
    - C#: lowercase dot notation
    - Cập nhật references trong views/viewmodels nếu key bị rename
    - _Requirements: 4.1, 4.2, 4.3_
  - [x] 4.2 Chuẩn hóa NFC cho tất cả Vietnamese translations
    - Kiểm tra và sửa Vietnamese text trong `Strings.vi.xaml` và `LocalizationService["vi"]`
    - _Requirements: 3.1, 3.2, 3.3_
  - [x] 4.3 Viết property test: Key convention compliance (Property 5)
    - **Property 5: Key convention compliance**
    - **Validates: Requirements 4.1, 4.2, 4.3**
  - [x] 4.4 Viết property test: Vietnamese strings are NFC-normalized (Property 4)
    - **Property 4: Vietnamese strings are NFC-normalized**
    - **Validates: Requirements 3.3**

- [x] 5. Checkpoint - Verify sync and conventions
  - Ensure all tests pass, ask the user if questions arise.

- [x] 6. Extract hardcoded strings và chuẩn hóa thuật ngữ
  - [x] 6.1 Extract hardcoded Vietnamese strings từ XAML views và C# code
    - `Theme.xaml`: "Chọn ngày" → key `DatePicker.Placeholder` / `datepicker.placeholder`
    - `HardwareDatabase.cs`, `HardwareReferenceDatabase.cs`: Vietnamese strings → localization keys
    - `GameCompatibilityService.cs`: "Không chơi được" → key `game.notPlayable`
    - Thêm cả English và Vietnamese translations cho mỗi key mới
    - _Requirements: 5.1, 5.2, 5.3_
    - Note: HardwareDatabase.cs chứa interpolated AI descriptions phức tạp (data-layer), không extract. HardwareReferenceDatabase.cs không có Vietnamese strings.
  - [x] 6.2 Chuẩn hóa thuật ngữ theo canonical glossary
    - Đảm bảo "Pin" (không phải "pin" hay "Battery") cho Vietnamese battery references
    - Đảm bảo "Ổ Cứng" cho storage, "Màn Hình" cho display, v.v.
    - Kiểm tra consistency xuyên suốt cả hai hệ thống
    - _Requirements: 6.1, 6.2, 6.3_
  - [x] 6.3 Viết property test: Canonical terminology consistency (Property 7)
    - **Property 7: Canonical terminology consistency**
    - **Validates: Requirements 6.1, 6.2, 6.3**

- [x] 7. Viết sync audit utility và property test
  - [x] 7.1 Tạo `LocalizationAuditService` utility class để detect key mismatches giữa hai hệ thống
    - Method `AuditKeySync(xamlKeys, csKeys)` trả về danh sách missing keys với source location
    - Method `AuditConvention(keys, system)` trả về danh sách keys vi phạm convention
    - _Requirements: 1.1, 1.2, 1.3, 4.3_
  - [x] 7.2 Viết property test: Sync audit detects symmetric difference (Property 1)
    - **Property 1: Sync audit detects symmetric difference**
    - **Validates: Requirements 1.1, 1.2, 1.3**

- [x] 8. Final checkpoint - Ensure all tests pass
  - All 7 property tests pass: P1 (SyncAudit), P2 (FallbackChain), P3 (NonEmpty), P4 (NFC), P5 (Convention), P6 (Bijection), P7 (Terminology)

## Notes

- All tasks are required (comprehensive mode)
- Each task references specific requirements for traceability
- Checkpoints ensure incremental validation
- Property tests validate universal correctness properties using FsCheck
- Unit tests validate specific examples and edge cases
