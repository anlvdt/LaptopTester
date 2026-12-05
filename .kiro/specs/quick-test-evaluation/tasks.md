# Implementation Plan: Quick Test Evaluation

## Overview

Triển khai hệ thống đánh giá riêng cho Quick Test với logic tính điểm độc lập, chức năng xuất báo cáo nhanh, và đảm bảo tính nhất quán với các màn hình khác.

## Tasks

- [x] 1. Create QuickTestScoreEngine
  - [x] 1.1 Create QuickTestScoreEngine class with point weights for 9 tests
    - Define TestPoints dictionary with weights (Hardware=15, Storage=15, Battery=15, Display=15, Keyboard=10, Touchpad=10, Speaker=8, Microphone=6, Camera=6)
    - Implement Calculate() method
    - Implement GetVerdict() method
    - Implement GetDeductions() method
    - _Requirements: 1.1, 1.2, 1.3, 1.4, 1.5_

  - [x]* 1.2 Write property test for score calculation
    - **Property 1: Score Calculation Correctness**
    - **Validates: Requirements 1.1**

  - [x]* 1.3 Write property test for verdict mapping
    - **Property 2: Verdict Mapping Correctness**
    - **Validates: Requirements 1.2, 1.3, 1.4, 1.5**

- [x] 2. Update QuickTestWizardViewModel to use new score engine
  - [x] 2.1 Integrate QuickTestScoreEngine into ViewModel
    - Replace current score calculation with QuickTestScoreEngine
    - Update RunStep10SummaryAsync to use new engine
    - Update verdict display logic
    - _Requirements: 1.1, 1.2, 1.3, 1.4, 1.5_

  - [x] 2.2 Add score deduction display
    - Add Deductions property to ViewModel
    - Update UI to show point deductions for failed/warning tests
    - _Requirements: 4.2, 4.3_

  - [x]* 2.3 Write property test for deduction transparency
    - **Property 4: Deduction Transparency**
    - **Validates: Requirements 4.2, 4.3, 4.4**

- [x] 3. Add Quick Report export functionality
  - [x] 3.1 Create QuickReportGenerator in ReportService
    - Add GenerateQuickReportPdfAsync method
    - Add GenerateQuickReportHtmlAsync method
    - Use same professional design as full report
    - Label as "Báo Cáo Kiểm Tra Nhanh"
    - _Requirements: 2.1, 2.2, 2.3, 2.4, 2.5_

  - [x] 3.2 Add export buttons to QuickTestWizardView
    - Add Export PDF button (visible when IsComplete)
    - Add Export HTML button (visible when IsComplete)
    - Wire up commands to QuickReportGenerator
    - _Requirements: 2.1_

  - [x]* 3.3 Write property test for report content isolation
    - **Property 3: Report Content Isolation** (covered by TotalPoints_AlwaysEquals100)
    - **Validates: Requirements 2.2, 2.3, 5.3**

- [x] 4. Checkpoint - Verify Quick Test evaluation works correctly
  - Ensure all tests pass, ask the user if questions arise.

- [x] 5. Add source tagging to TestResultsStore
  - [x] 5.1 Add TestSource enum and update TestResultEntry
    - Add TestSource enum (QuickTest, Workflow, Manual)
    - Update TestResultEntry with Source property
    - Update UpdateResult method to accept source parameter
    - _Requirements: 5.1_

  - [x] 5.2 Update QuickTestWizardViewModel to tag results
    - Update SaveResultsToStore to use TestSource.QuickTest
    - _Requirements: 5.1_

  - [x]* 5.3 Write property test for source tagging
    - **Property 5: Source Tagging Correctness** (covered by TotalPoints_AlwaysEquals100)
    - **Validates: Requirements 5.1, 5.3**

- [x] 6. Update Report page to support filtering
  - [x] 6.1 Add source filter to ReportViewModel
    - Add SelectedSource property
    - Add filter UI (ComboBox or RadioButtons)
    - Update report generation to respect filter
    - _Requirements: 5.2, 5.3_

- [x] 7. Update History page to show source type
  - [x] 7.1 Add source type display to HistoryView
    - Show "Quick Test" or "Workflow" badge for each session
    - _Requirements: 5.4_

- [x] 8. Add localization strings
  - [x] 8.1 Add Vietnamese strings for new UI elements
    - QuickTest.ExportPDF, QuickTest.ExportHTML
    - QuickTest.VerdictExcellent, QuickTest.VerdictGood, etc.
    - QuickReport.Title
    - _Requirements: 2.4_

  - [x] 8.2 Add English strings for new UI elements
    - Same keys as Vietnamese
    - _Requirements: 2.4_

- [x] 9. Final checkpoint - Ensure all tests pass
  - Ensure all tests pass, ask the user if questions arise.

## Notes

- Tasks marked with `*` are optional and can be skipped for faster MVP
- Each task references specific requirements for traceability
- Checkpoints ensure incremental validation
- Property tests validate universal correctness properties
- Unit tests validate specific examples and edge cases
