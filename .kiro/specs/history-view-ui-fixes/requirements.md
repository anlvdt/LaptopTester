# Requirements Document

## Introduction

Sửa các vấn đề UI/UX trong History View (Lịch Sử Test) được phát hiện qua phân tích screenshot. Tập trung vào cải thiện độ tương phản, khả năng nhìn thấy của các thành phần, và trải nghiệm người dùng tổng thể trong dark theme.

## Glossary

- **History_View**: Màn hình hiển thị danh sách các phiên kiểm tra đã thực hiện
- **DatePicker**: Control chọn ngày với calendar popup
- **Calendar_Popup**: Popup hiển thị lịch khi click vào DatePicker
- **ComboBox**: Dropdown control cho việc chọn filter/sort
- **Action_Button**: Các nút icon nhỏ (export, delete) ở bên phải mỗi session card
- **Placeholder_Text**: Text hiển thị khi input/dropdown chưa có giá trị

## Requirements

### Requirement 1: Cải thiện Calendar Popup Contrast

**User Story:** As a user, I want to clearly see dates in the calendar popup, so that I can easily select the date I need.

#### Acceptance Criteria

1. THE Calendar_Popup SHALL have sufficient background contrast against the dark theme (#181818 minimum)
2. WHEN displaying dates, THE Calendar_Popup SHALL use TextPrimary (#FFFFFF) for day numbers
3. THE current date (today) SHALL be clearly highlighted with AccentSubtle background and Accent text
4. WHEN a date is selected, THE Calendar_Popup SHALL show it with Accent background and white text
5. THE Calendar_Popup header (month/year navigation) SHALL use TextPrimary for text
6. THE Calendar_Popup navigation arrows SHALL be clearly visible with TextSecondary color

### Requirement 2: Cải thiện DatePicker Placeholder Contrast

**User Story:** As a user, I want to clearly see the placeholder text in date pickers, so that I understand what input is expected.

#### Acceptance Criteria

1. THE DatePicker placeholder text SHALL use TextSecondary (#B3B3B3) instead of TextMuted (#727272)
2. WHEN no date is selected, THE DatePicker SHALL display "Chọn ngày" with sufficient contrast
3. THE DatePicker border SHALL be visible with BorderBrush (#282828) in normal state
4. WHEN focused, THE DatePicker border SHALL change to Accent color for clear feedback

### Requirement 3: Cải thiện ComboBox Labels và Placeholders

**User Story:** As a user, I want to understand what each dropdown is for, so that I can use filters effectively.

#### Acceptance Criteria

1. THE Sort ComboBox SHALL have a visible label "Sắp xếp:" above or beside it
2. THE Status Filter ComboBox SHALL have a visible label "Trạng thái:" above or beside it
3. WHEN no option is selected, THE ComboBox SHALL display placeholder text with TextSecondary color
4. THE ComboBox dropdown arrow SHALL be clearly visible with TextSecondary color
5. THE ComboBox border SHALL be visible in normal state with BorderBrush color

### Requirement 4: Cải thiện Action Buttons Visibility

**User Story:** As a user, I want to clearly see the action buttons on each session card, so that I can easily export or delete sessions.

#### Acceptance Criteria

1. THE Action_Button icons SHALL use TextSecondary (#B3B3B3) color instead of TextMuted
2. WHEN hovering over Action_Button, THE icon SHALL change to TextPrimary (#FFFFFF)
3. THE Action_Button SHALL have a subtle background on hover (Surface color)
4. THE Action_Button SHALL have visible focus state for keyboard navigation
5. THE Action_Button tooltip SHALL appear quickly (300ms delay) to explain the action

### Requirement 5: Cải thiện Empty State Handling

**User Story:** As a user, I want to see clear status information for all sessions, so that I understand the test results at a glance.

#### Acceptance Criteria

1. WHEN a session has no test results, THE card SHALL display "Chưa có kết quả" status badge
2. THE empty state badge SHALL use InfoSubtle background with Info text color
3. THE session card SHALL always display at least one status badge (passed/warning/failed/empty)
4. IF all test counts are zero, THE card SHALL show a single "Không có test" indicator

### Requirement 6: Cải thiện Overall Visual Consistency

**User Story:** As a user, I want a consistent visual experience, so that the interface feels polished and professional.

#### Acceptance Criteria

1. ALL placeholder text in History_View SHALL use TextSecondary color for consistency
2. ALL icon buttons SHALL use the same hover/focus behavior
3. THE filter section border SHALL be visible with BorderBrush color
4. WHEN filters are active, THE filter tags SHALL have sufficient contrast (AccentSubtle bg, Accent text)
5. THE date range separator "-" SHALL use TextSecondary instead of TextMuted for visibility

