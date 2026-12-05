# Implementation Plan: History & Report Improvements

## Overview

Cải thiện UI/UX và Logic cho History và Report features trong LaptopTester. Implementation sẽ cập nhật HistoryView, ReportView, HistoryViewModel, ReportViewModel, và ReportService.

## Tasks

- [x] 1. Cải thiện HistoryViewModel với sorting và quick filters
  - [x] 1.1 Add SortOption enum và CurrentSort property
    - Add enum với DateDesc, DateAsc, StatusDesc, MachineName
    - Add ApplySort method để sort sessions
    - _Requirements: 1.5_
  - [x] 1.2 Add QuickFilter command và logic
    - Add QuickFilterCommand với Today/Week/Month parameters
    - Calculate date ranges cho mỗi quick filter
    - _Requirements: 2.2_
  - [x] 1.3 Add ActiveFilters collection và UpdateActiveFilters method
    - Track active filters trong ObservableCollection
    - Update khi filters thay đổi
    - _Requirements: 2.3_
  - [x] 1.4 Write property test for sorting correctness
    - **Property 2: Sorting Correctness**
    - **Validates: Requirements 1.5**
  - [x] 1.5 Write property test for search filter correctness
    - **Property 3: Search Filter Correctness**
    - **Validates: Requirements 2.1**

- [x] 2. Cải thiện HistoryView.xaml UI
  - [x] 2.1 Update session card template với hardware summary
    - Add MachineModel display
    - Add CPU và RAM summary trong compact format
    - Add failed border indicator với converter
    - _Requirements: 1.1, 1.2, 1.3, 1.4_
  - [x] 2.2 Add quick filter buttons và sort dropdown
    - Add Today/Week/Month buttons
    - Add sort ComboBox với options
    - Add active filter tags display
    - _Requirements: 1.5, 2.2, 2.3_
  - [x] 2.3 Add VirtualizingStackPanel cho performance
    - Enable virtualization trên ItemsControl
    - _Requirements: 1.6_

- [x] 3. Cải thiện ReportViewModel
  - [x] 3.1 Add PassRate calculation và visual properties
    - Calculate pass rate percentage
    - Add PassRateColor property
    - Add OverallRating calculation
    - _Requirements: 4.1, 4.2, 4.4_
  - [x] 3.2 Add Notes property và IncludeNotesInExport option
    - Add Notes string property
    - Add IncludeNotesInExport boolean
    - Include notes trong export methods
    - _Requirements: 8.1, 8.2, 8.3_
  - [x] 3.3 Write property test for status-to-color mapping
    - **Property 1: Status-to-Visual Mapping Consistency**
    - **Validates: Requirements 1.4, 4.2**

- [x] 4. Cải thiện ReportView.xaml UI
  - [x] 4.1 Add visual pass rate indicator
    - Add progress ring hoặc progress bar
    - Bind to PassRate property
    - _Requirements: 4.1_
  - [x] 4.2 Add success celebration indicator
    - Show celebration icon khi all tests pass
    - _Requirements: 4.3_
  - [x] 4.3 Update notes section với better styling
    - Add notes TextBox với placeholder
    - Add include notes checkbox
    - _Requirements: 8.1, 8.3_

- [x] 5. Cải thiện ReportService PDF generation
  - [x] 5.1 Add cover page generation
    - Create ComposeCoverPage method
    - Include machine info, overall status, summary stats
    - _Requirements: 5.1, 5.3_
  - [x] 5.2 Add hardware specifications section
    - Include CPU, GPU, RAM, Storage details
    - _Requirements: 5.3_
  - [x] 5.3 Add visual summary chart
    - Add pass/fail/warning distribution visualization
    - _Requirements: 5.4_
  - [x] 5.4 Improve footer với page numbers
    - Add page X of Y format
    - Add generation timestamp
    - _Requirements: 5.5_
  - [x] 5.5 Add notes section to PDF
    - Include notes nếu IncludeNotes = true
    - _Requirements: 8.2_
  - [x] 5.6 Write property test for PDF B&W consistency
    - **Property 6: PDF Color and B&W Consistency**
    - **Validates: Requirements 5.6**

- [x] 6. Cải thiện ReportService HTML generation
  - [x] 6.1 Add responsive CSS và viewport meta
    - Add mobile-first responsive styles
    - Add viewport meta tag
    - _Requirements: 6.1_
  - [x] 6.2 Add collapsible sections
    - Add JavaScript cho toggle functionality
    - Group tests by category
    - _Requirements: 6.2_
  - [x] 6.3 Add print stylesheet
    - Add @media print styles
    - Ensure clean printing
    - _Requirements: 6.4_
  - [x] 6.4 Add notes section to HTML
    - Include notes nếu available
    - _Requirements: 8.2_
  - [x] 6.5 Write property test for HTML/PDF content consistency
    - **Property 7: HTML and PDF Content Consistency**
    - **Validates: Requirements 6.5**

- [x] 7. Checkpoint - Review History và Report improvements
  - Verify sorting và filtering hoạt động đúng
  - Verify PDF và HTML exports có đầy đủ content
  - Ensure all tests pass, ask the user if questions arise.

- [x] 8. Add Export Dialog (Optional Enhancement)
  - [x] 8.1 Create ExportDialog.xaml
    - Add format selection (PDF/HTML/JSON)
    - Add options (B&W, Include Notes, Include Hardware)
    - Add output location browser
    - _Requirements: 7.1, 7.2_
  - [x] 8.2 Create ExportDialogViewModel
    - Add export logic với progress indicator
    - Add estimated file size calculation
    - _Requirements: 7.3, 7.5_
  - [x] 8.3 Add batch export support
    - Allow selecting multiple sessions
    - Export each session to separate file
    - _Requirements: 7.4_
  - [x] 8.4 Write property test for batch export completeness
    - **Property 8: Batch Export Completeness**
    - **Validates: Requirements 7.4**

- [x] 9. Final Checkpoint
  - Verify all UI improvements
  - Verify all export formats work correctly
  - Test với real data
  - Ensure all tests pass, ask the user if questions arise.

## Notes

- All tasks including property tests are required
- PDF generation uses QuestPDF library
- HTML should be self-contained (no external dependencies)
- All exports should work offline
- Property tests ensure correctness of core logic

