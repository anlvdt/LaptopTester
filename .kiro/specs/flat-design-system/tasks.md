# Implementation Plan: Flat Design System for LaptopTesterPro

## Overview

Implement Flat Design System cho ứng dụng LaptopTesterPro WPF. Tasks được chia thành các bước incremental, bắt đầu từ core styles rồi áp dụng vào từng view.

## Tasks

- [x] 1. Tạo FlatDesignColors.xaml với Color Palette mới
  - Tạo file `src/LaptopTesterPro.UI/Styles/FlatDesignColors.xaml`
  - Define tất cả colors: Primary, Secondary, CTA, Background, Text, Status, Border
  - Define SolidColorBrush cho mỗi color
  - _Requirements: 1.1, 1.2, 1.3, 1.4, 1.5, 1.6, 1.7, 1.8, 1.9, 1.10_

- [x] 2. Cập nhật Typography trong App.xaml
  - [x] 2.1 Define FontFamily resources (Fira Sans, Fira Code với fallbacks)
    - Add UIFont và CodeFont FontFamily definitions
    - Add font size constants (H1, H2, H3, Body, Small)
    - _Requirements: 2.1, 2.2, 2.3, 2.4_
  - [x] 2.2 Tạo TextBlock styles (H1Style, H2Style, H3Style, BodyStyle, CodeStyle)
    - Define styles sử dụng font resources
    - _Requirements: 2.1, 2.2, 2.5_

- [x] 3. Tạo FlatDesignButtons.xaml với Button Styles
  - [x] 3.1 Implement FlatPrimaryButton style
    - Background #3B82F6, no shadow, CornerRadius 6px
    - Hover: opacity 0.9, transition effect
    - _Requirements: 3.1, 3.5, 3.6, 3.7_
  - [x] 3.2 Implement FlatSecondaryButton, FlatCTAButton, FlatDangerButton styles
    - Secondary: Background #F1F5F9, Border #E2E8F0
    - CTA: Background #F97316
    - Danger: Background #EF4444
    - _Requirements: 3.2, 3.3, 3.4_
  - [x] 3.3 Write property test: No shadows in button styles
    - **Property 2: No Shadows in Design System**
    - **Validates: Requirements 3.6**

- [x] 4. Tạo FlatDesignCards.xaml với Card và Badge Styles
  - [x] 4.1 Implement FlatCard và FlatHoverCard styles
    - Background #FFFFFF, Border #E2E8F0, CornerRadius 8px, no shadow
    - Hover: Border changes to #CBD5E1
    - _Requirements: 5.1, 5.2, 5.3, 5.4, 5.5_
  - [x] 4.2 Implement Badge styles (Success, Warning, Danger, Info)
    - Success: Background #DCFCE7, Text #166534
    - Warning: Background #FEF9C3, Text #854D0E
    - Danger: Background #FEE2E2, Text #991B1B
    - Info: Background #DBEAFE, Text #1E40AF
    - _Requirements: 6.1, 6.2, 6.3, 6.4, 6.5_

- [x] 5. Cập nhật NavigationStyles.xaml
  - [x] 5.1 Update FlatNavButton style với colors mới
    - Normal: Text #374151, Background transparent
    - Hover: Background #F8FAFC
    - Selected: Background #EFF6FF, Border #3B82F6, Text #3B82F6
    - _Requirements: 4.1, 4.2, 4.3, 4.4, 4.5, 4.6_
  - [x] 5.2 Update NavGroupHeader style
    - Color #3B82F6, FontWeight SemiBold
    - _Requirements: 4.7_
  - [x] 5.3 Write property test: Hover effects don't cause layout shift
    - **Property 4: Hover Effects Don't Cause Layout Shift**
    - **Validates: Requirements 9.2, 9.3**

- [x] 6. Cập nhật App.xaml để merge new style files
  - Add MergedDictionaries cho FlatDesignColors, FlatDesignButtons, FlatDesignCards
  - Update existing color definitions để sử dụng new palette
  - _Requirements: 1.1-1.10_

- [x] 7. Checkpoint - Verify core styles compile
  - Ensure all style files load without errors
  - Build project để verify XAML syntax

- [x] 8. Cập nhật MainWindow.xaml
  - [x] 8.1 Update Window Background và Sidebar colors
    - Window Background: #F8FAFC
    - Sidebar Background: #FFFFFF
    - _Requirements: 7.1, 7.2, 7.3_
  - [x] 8.2 Update Header logo area với Primary color
    - Logo background: #3B82F6
    - _Requirements: 7.4_
  - [x] 8.3 Update Navigation items để sử dụng FlatNavButton style
    - Replace existing NavBtnStyle references
    - _Requirements: 4.1-4.7_

- [x] 9. Cập nhật Icon styles trong Icons.xaml
  - [x] 9.1 Update icon Stroke colors
    - Normal: #6B7280
    - Active: #3B82F6
    - _Requirements: 10.1, 10.2_
  - [x] 9.2 Ensure consistent StrokeThickness và no Fill
    - StrokeThickness: 1.5
    - Remove any Fill properties
    - _Requirements: 10.3, 10.4_
  - [x] 9.3 Write property test: Icons follow outline style
    - **Property 3: Icons Follow Outline Style**
    - **Validates: Requirements 10.3, 10.4**

- [x] 10. Checkpoint - Verify MainWindow renders correctly
  - Build và run app
  - Verify navigation sidebar displays correctly
  - Verify color scheme matches design

- [x] 11. Cập nhật DashboardView.xaml
  - Replace inline colors với StaticResource references
  - Apply FlatCard styles to cards
  - Apply badge styles to status indicators
  - _Requirements: 8.1, 8.2, 8.3, 8.4_

- [x] 12. Cập nhật HardwareView.xaml
  - Apply FlatCard styles
  - Update text colors
  - _Requirements: 8.1, 8.2, 8.3_

- [x] 13. Cập nhật AntiFakeView.xaml
  - Apply FlatCard và badge styles
  - Update button styles
  - _Requirements: 8.1, 8.2, 8.3, 8.4_

- [x] 14. Cập nhật Test Views (Keyboard, Touchpad, Camera, Microphone)
  - [x] 14.1 KeyboardTestView.xaml - Apply flat styles
  - [x] 14.2 TouchpadTestView.xaml - Apply flat styles
  - [x] 14.3 CameraTestView.xaml - Apply flat styles
  - [x] 14.4 MicrophoneTestView.xaml - Apply flat styles
  - _Requirements: 8.1, 8.2, 8.3, 8.4_

- [x] 15. Cập nhật Audio/Display Views (Speaker, Display)
  - [x] 15.1 SpeakerTestView.xaml - Apply flat styles
  - [x] 15.2 DisplayTestView.xaml - Apply flat styles
  - _Requirements: 8.1, 8.2, 8.3, 8.4_

- [x] 16. Cập nhật Connectivity Views (WiFi, Bluetooth, USB)
  - [x] 16.1 WiFiTestView.xaml - Apply flat styles
  - [x] 16.2 BluetoothTestView.xaml - Apply flat styles
  - [x] 16.3 USBTestView.xaml - Apply flat styles
  - _Requirements: 8.1, 8.2, 8.3, 8.4_

- [x] 17. Cập nhật Power/Storage Views (Battery, Temperature, Storage)
  - [x] 17.1 BatteryTestView.xaml - Apply flat styles
  - [x] 17.2 TemperatureView.xaml - Apply flat styles
  - [x] 17.3 StorageTestView.xaml - Apply flat styles
  - _Requirements: 8.1, 8.2, 8.3, 8.4_

- [x] 18. Cập nhật Utility Views (Benchmark, Report, License, Physical, BIOS)
  - [x] 18.1 BenchmarkView.xaml - Apply flat styles
  - [x] 18.2 ReportView.xaml - Apply flat styles
  - [x] 18.3 LicenseCheckView.xaml - Apply flat styles
  - [x] 18.4 PhysicalInspectionView.xaml - Apply flat styles
  - [x] 18.5 BIOSCheckView.xaml - Apply flat styles
  - _Requirements: 8.1, 8.2, 8.3, 8.4_

- [x] 19. Final Checkpoint - Full application test
  - Build và run complete application
  - Navigate through all views
  - Verify consistent styling across all screens
  - Ensure all tests pass, ask the user if questions arise

- [x] 20. Chuẩn hóa tiếng Việt có dấu và Font Size theo spec
  - [x] 20.1 Cập nhật tất cả views với tiếng Việt có dấu đầy đủ
    - KeyboardTestView: "Test Bàn Phím", "Tiến độ", "Phím vừa nhấn", "Chưa test", "Đang nhấn", "Đã test"
    - CameraTestView: "Kiểm Tra Camera", "Chụp Ảnh", "Kiểm Tra Vật Cản", "Làm Mới", "Thông tin Camera", "Điều khiển"
    - MicrophoneTestView: "Kiểm Tra Microphone", "Ghi Âm", "Phát Lại", "Hướng dẫn"
    - SpeakerTestView: "Kiểm Tra Loa", "Loa Trái", "Loa Phải", "Phát Loa Trái/Phải", "Đánh Dấu OK"
    - WiFiTestView: "Kiểm Tra WiFi", "Mạng", "Tín hiệu", "Quét Mạng", "Test Tốc Độ"
    - BluetoothTestView: "Kiểm Tra Bluetooth", "Thiết bị đã ghép nối", "Quét Thiết Bị"
    - USBTestView: "Kiểm Tra Cổng USB", "Danh sách cổng USB", "Thống kê", "Quét Cổng USB"
    - BatteryTestView: "Kiểm Tra Pin", "Sức khỏe", "Chu kỳ sạc", "Thông tin chi tiết"
    - DisplayTestView: "Kiểm Tra Màn Hình", "Test Màu Sắc", "Test Điểm Chết", "Hướng dẫn"
    - DashboardView: "Chạy Test Tự Động", "Xem Báo Cáo", "Bài Test Phổ Biến Nhất", "Tất Cả Danh Mục Test"
    - Và tất cả các views khác
  - [x] 20.2 Chuẩn hóa font size theo design.md spec
    - H1 (Page titles): FontSize="24" (không phải 26, 28)
    - H2 (Section headers): FontSize="20"
    - H3 (Card headers): FontSize="16" (không phải 15)
    - Body text: FontSize="14" (không phải 13, 15)
    - Small text: FontSize="12" (không phải 11)
  - [x] 20.3 Build verification - 0 errors

## Notes

- All tasks are required for comprehensive implementation
- Each task references specific requirements for traceability
- Checkpoints ensure incremental validation
- Views are grouped by functionality for efficient batch updates
