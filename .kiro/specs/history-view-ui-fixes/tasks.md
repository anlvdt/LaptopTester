# Implementation Plan: History View UI Fixes

## Overview

Triển khai các sửa đổi UI/UX cho History View để cải thiện độ tương phản, khả năng nhìn thấy của các thành phần, và trải nghiệm người dùng trong dark theme.

## Tasks

- [x] 1. Cải thiện Calendar Styles trong Theme.xaml
  - Cập nhật DarkCalendar style với background #181818
  - Cập nhật CalendarDayButton style với Foreground TextPrimary
  - Cải thiện IsToday trigger với AccentSubtle background, Accent text, FontWeight Bold
  - Cải thiện IsSelected trigger với Accent background, White text
  - Cập nhật CalendarItem style cho header
  - _Requirements: 1.1, 1.2, 1.3, 1.4, 1.5, 1.6_

- [x] 2. Cải thiện DatePicker Placeholder trong Theme.xaml
  - Cập nhật DatePickerTextBox watermark Foreground từ TextMuted sang TextSecondary
  - Đảm bảo placeholder "Chọn ngày" hiển thị rõ ràng
  - Verify focus state với Accent border
  - _Requirements: 2.1, 2.2, 2.3, 2.4_

- [x] 3. Thêm Labels cho ComboBox trong HistoryView.xaml
  - Thêm label "Sắp xếp:" cho Sort ComboBox
  - Thêm label "Trạng thái:" cho Status Filter ComboBox
  - Sử dụng SmallText style với TextSecondary color
  - Đảm bảo alignment và spacing phù hợp
  - _Requirements: 3.1, 3.2, 3.3, 3.4, 3.5_

- [x] 4. Cải thiện DarkIconButton Style trong Theme.xaml
  - Thêm Foreground property với TextSecondary color
  - Cập nhật hover trigger để đổi Foreground sang TextPrimary
  - Thêm ToolTipService.InitialShowDelay = 300
  - Đảm bảo ContentPresenter kế thừa Foreground
  - _Requirements: 4.1, 4.2, 4.3, 4.4, 4.5_

- [x] 5. Thêm Empty State Badge trong HistoryView.xaml
  - Thêm computed property HasNoTests vào TestSession model hoặc ViewModel
  - Thêm empty state badge với InfoSubtle background và Info text
  - Hiển thị "Không có test" khi tất cả counts = 0
  - Đảm bảo badge hiển thị đúng vị trí trong Stats Badges section
  - _Requirements: 5.1, 5.2, 5.3, 5.4_

- [x] 6. Cải thiện Visual Consistency trong HistoryView.xaml
  - Đổi date range separator từ "-" thành "đến"
  - Cập nhật separator Foreground sang TextSecondary
  - Verify tất cả placeholder text sử dụng TextSecondary
  - Verify filter tags có đủ contrast
  - _Requirements: 6.1, 6.2, 6.3, 6.4, 6.5_

- [x] 7. Checkpoint - Build và Test
  - Build solution và verify không có errors
  - Chạy ứng dụng và kiểm tra visual changes
  - Verify Calendar popup contrast
  - Verify DatePicker placeholder visibility
  - Verify Action buttons visibility
  - Verify Empty state badge hiển thị đúng

- [x] 8. Write Property Tests
  - [x] 8.1 Write property test for session status badge display
    - **Property 1: Session Cards Always Display Status**
    - **Validates: Requirements 5.1, 5.3, 5.4**
  
  - [x] 8.2 Write unit tests for contrast compliance
    - Test Calendar styles have correct colors
    - Test DatePicker placeholder uses TextSecondary
    - Test DarkIconButton uses TextSecondary
    - **Validates: Requirements 1.1, 1.2, 2.1, 4.1, 6.1**

- [x] 9. Final Checkpoint ✅
  - Ensure all tests pass (94/94 passed)
  - Verify all visual changes match design
  - Ask user if questions arise

## Notes

- Sử dụng FsCheck cho property-based testing
- Tất cả color values phải reference DynamicResource để support theme switching
- Đảm bảo accessibility với FocusVisualStyle trên tất cả interactive elements
- Test trên cả light và dark theme nếu có

