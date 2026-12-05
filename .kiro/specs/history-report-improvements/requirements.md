# Requirements Document

## Introduction

Cải thiện UI/UX và Logic cho tính năng Lịch sử (History) và Báo cáo (Report) trong LaptopTester. Tập trung vào việc nâng cao trải nghiệm người dùng, tối ưu hóa xuất báo cáo PDF/HTML, và cải thiện logic xử lý dữ liệu.

## Glossary

- **History_View**: Màn hình hiển thị danh sách các phiên kiểm tra đã thực hiện
- **Report_View**: Màn hình hiển thị kết quả kiểm tra và cho phép xuất báo cáo
- **Test_Session**: Một phiên kiểm tra laptop hoàn chỉnh với tất cả kết quả
- **Report_Service**: Service xử lý việc tạo và xuất báo cáo PDF/HTML/JSON
- **Export_Format**: Định dạng xuất báo cáo (PDF, HTML, JSON)

## Requirements

### Requirement 1: Cải thiện History List UI

**User Story:** As a user, I want to see test history in a cleaner, more informative layout, so that I can quickly find and review past test sessions.

#### Acceptance Criteria

1. THE History_View SHALL display session cards with improved visual hierarchy
2. WHEN displaying session info, THE card SHALL show machine model alongside machine name
3. THE session card SHALL display hardware summary (CPU, RAM) in a compact format
4. WHEN a session has failed tests, THE card SHALL have a subtle error indicator border
5. THE History_View SHALL support sorting by date, status, or machine name
6. THE session list SHALL use virtualization for performance with large datasets

### Requirement 2: Cải thiện History Search và Filter

**User Story:** As a user, I want to quickly filter and search through my test history, so that I can find specific test sessions efficiently.

#### Acceptance Criteria

1. THE search box SHALL support real-time filtering as user types
2. THE filter panel SHALL include a "Today", "This Week", "This Month" quick filter buttons
3. WHEN multiple filters are active, THE UI SHALL display active filter tags
4. THE clear filters button SHALL reset all filters and show all sessions
5. THE History_View SHALL remember filter state when navigating away and back

### Requirement 3: Cải thiện History Details Panel

**User Story:** As a user, I want to see detailed test results in a well-organized panel, so that I can understand the test outcomes clearly.

#### Acceptance Criteria

1. THE details panel SHALL display test results grouped by category (Hardware, Devices)
2. WHEN a test has details/notes, THE panel SHALL show expandable detail section
3. THE details panel SHALL show test duration for each test if available
4. THE panel SHALL include a "Re-run this test" button for failed tests
5. THE details panel SHALL have smooth slide-in animation when opening

### Requirement 4: Cải thiện Report Summary UI

**User Story:** As a user, I want to see a clear summary of test results, so that I can quickly understand the overall laptop condition.

#### Acceptance Criteria

1. THE Report_View SHALL display a visual pass rate indicator (progress ring or bar)
2. THE summary section SHALL show overall status with clear color coding
3. WHEN all tests pass, THE UI SHALL display a success celebration indicator
4. THE Report_View SHALL show estimated laptop value/condition rating
5. THE summary SHALL include comparison with previous test if available

### Requirement 5: Cải thiện PDF Report Layout

**User Story:** As a user, I want professional-looking PDF reports, so that I can share or print test results professionally.

#### Acceptance Criteria

1. THE PDF report SHALL include a cover page with machine info and overall status
2. THE PDF SHALL use consistent typography and spacing throughout
3. WHEN exporting PDF, THE report SHALL include hardware specifications section
4. THE PDF SHALL include a visual summary chart (pass/fail/warning distribution)
5. THE PDF footer SHALL include page numbers and generation timestamp
6. THE PDF SHALL support both color and black-and-white print-friendly versions

### Requirement 6: Cải thiện HTML Report Layout

**User Story:** As a user, I want responsive HTML reports, so that I can view test results on any device.

#### Acceptance Criteria

1. THE HTML report SHALL be responsive and mobile-friendly
2. THE HTML SHALL include collapsible sections for each test category
3. WHEN viewing on mobile, THE layout SHALL stack vertically
4. THE HTML SHALL include a print stylesheet for clean printing
5. THE HTML report SHALL match the PDF report content and structure

### Requirement 7: Export Options Enhancement

**User Story:** As a user, I want flexible export options, so that I can choose the best format for my needs.

#### Acceptance Criteria

1. THE Report_View SHALL provide a unified export dialog with all format options
2. WHEN exporting, THE user SHALL be able to choose output location
3. THE export dialog SHALL show estimated file size before export
4. THE export SHALL support batch export of multiple sessions from History
5. THE export progress SHALL be displayed with a progress indicator
6. IF export fails, THE system SHALL show clear error message with retry option

### Requirement 8: Report Notes và Annotations

**User Story:** As a user, I want to add notes to my test reports, so that I can include additional context or observations.

#### Acceptance Criteria

1. THE Report_View SHALL include a notes section for user comments
2. THE notes SHALL be saved and included in exported reports
3. WHEN exporting, THE user SHALL be able to choose whether to include notes
4. THE notes section SHALL support basic formatting (bold, bullet points)
5. THE History details SHALL display saved notes from previous sessions

