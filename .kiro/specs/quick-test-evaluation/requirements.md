# Requirements Document

## Introduction

Cải thiện logic đánh giá cho Quick Test Wizard để có hệ thống đánh giá riêng biệt, nhất quán và không xung đột với các bài test khác. Quick Test là bài kiểm tra nhanh với 9 bước, nếu đạt 100 điểm thì máy đã rất tốt. Cần thêm chức năng xuất báo cáo nhanh ngay trên trang Quick Test.

## Glossary

- **Quick_Test_Wizard**: Màn hình kiểm tra nhanh với 9 bước test cơ bản
- **Quick_Test_Score**: Điểm số từ 0-100 dựa trên kết quả 9 bước test
- **Quick_Report**: Báo cáo nhanh chỉ chứa kết quả từ Quick Test
- **Full_Report**: Báo cáo đầy đủ từ tất cả các bài test (workflow, manual tests)
- **Evaluation_System**: Hệ thống đánh giá tổng hợp kết quả test

## Requirements

### Requirement 1: Quick Test Evaluation Logic

**User Story:** As a user, I want Quick Test to have its own evaluation logic, so that the score accurately reflects the quick test results without mixing with other tests.

#### Acceptance Criteria

1. THE Quick_Test_Wizard SHALL calculate score based ONLY on its 9 test steps (Hardware, Storage, Battery, Display, Keyboard, Touchpad, Speaker, Microphone, Camera)
2. WHEN all 9 tests pass, THE Quick_Test_Wizard SHALL display score of 100 with verdict "Máy rất tốt"
3. WHEN score >= 80, THE Quick_Test_Wizard SHALL display verdict "Máy tốt - Đáng mua"
4. WHEN score >= 50 AND score < 80, THE Quick_Test_Wizard SHALL display verdict "Cần cân nhắc"
5. WHEN score < 50, THE Quick_Test_Wizard SHALL display verdict "Không nên mua"
6. THE Quick_Test_Wizard SHALL NOT use results from other test sources (workflow, manual tests)

### Requirement 2: Quick Report Export

**User Story:** As a user, I want to export a quick report directly from Quick Test Wizard, so that I can share the quick test results without navigating to Report page.

#### Acceptance Criteria

1. WHEN Quick Test completes, THE Quick_Test_Wizard SHALL display export buttons (PDF, HTML)
2. WHEN user clicks export button, THE Quick_Report SHALL contain ONLY Quick Test results
3. THE Quick_Report SHALL include: machine info, 9 test results, overall score, verdict
4. THE Quick_Report SHALL be clearly labeled as "Báo Cáo Kiểm Tra Nhanh" to distinguish from Full Report
5. THE Quick_Report SHALL use the same professional design as Full Report

### Requirement 3: Evaluation Consistency

**User Story:** As a user, I want consistent evaluation across all screens, so that I don't see conflicting assessments.

#### Acceptance Criteria

1. THE Evaluation_System SHALL use unified scoring rules across Quick Test, Report, and History
2. WHEN Quick Test score is 100, THE Report page SHALL show "Đạt" if viewing Quick Test results
3. THE History page SHALL display Quick Test sessions with their original Quick Test score
4. THE Evaluation_System SHALL clearly distinguish between Quick Test results and Full Test results
5. IF user runs both Quick Test and other tests, THE Report page SHALL allow viewing each separately

### Requirement 4: Score Calculation Transparency

**User Story:** As a user, I want to understand how my score is calculated, so that I can trust the evaluation.

#### Acceptance Criteria

1. THE Quick_Test_Wizard SHALL display running score that updates after each step
2. THE Quick_Test_Wizard SHALL show point deduction for each failed/warning test
3. WHEN a test fails, THE Quick_Test_Wizard SHALL show how many points were deducted
4. THE Quick_Report SHALL include score breakdown showing points per test

### Requirement 5: Test Result Isolation

**User Story:** As a user, I want Quick Test results to be stored separately, so that they don't interfere with other test results.

#### Acceptance Criteria

1. THE Quick_Test_Wizard SHALL save results to TestResultsStore with "QuickTest" source tag
2. THE Report page SHALL allow filtering by test source (Quick Test, Workflow, Manual)
3. WHEN generating report, THE Report_Service SHALL respect the selected test source filter
4. THE History page SHALL show test source type for each session
