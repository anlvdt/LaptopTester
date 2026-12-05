# Requirements Document

## Introduction

Áp dụng Flat Design System mới cho toàn bộ ứng dụng LaptopTesterPro WPF. Design system này tập trung vào phong cách 2D, minimalist với bold colors, không shadows, và clean lines. Mục tiêu là tạo giao diện chuyên nghiệp, dễ đọc cho ứng dụng kiểm tra laptop.

## Glossary

- **Design_System**: Tập hợp các quy tắc về màu sắc, typography, spacing và components được sử dụng nhất quán trong toàn bộ ứng dụng
- **Flat_Design**: Phong cách thiết kế 2D, minimalist, không sử dụng shadows, gradients hay 3D effects
- **App_Resources**: File App.xaml chứa các resource definitions dùng chung cho toàn app
- **Navigation_Styles**: File NavigationStyles.xaml chứa styles cho sidebar navigation
- **View**: Các màn hình UI trong thư mục Views (DashboardView, HardwareView, etc.)
- **Color_Palette**: Bảng màu được định nghĩa: Primary #3B82F6, Secondary #60A5FA, CTA #F97316, Background #F8FAFC, Text #1E293B
- **Typography**: Font family Fira Code cho code/technical content, Fira Sans cho UI text

## Requirements

### Requirement 1: Cập nhật Color Palette trong App Resources

**User Story:** As a developer, I want to update the global color definitions in App.xaml, so that all views use the new Flat Design color palette consistently.

#### Acceptance Criteria

1. THE App_Resources SHALL define Primary color as #3B82F6 (blue)
2. THE App_Resources SHALL define Secondary color as #60A5FA (light blue)
3. THE App_Resources SHALL define CTA/Accent color as #F97316 (orange)
4. THE App_Resources SHALL define Background color as #F8FAFC (off-white)
5. THE App_Resources SHALL define Text Primary color as #1E293B (dark slate)
6. THE App_Resources SHALL define Text Secondary color as #64748B (slate gray)
7. THE App_Resources SHALL define Success color as #22C55E (green)
8. THE App_Resources SHALL define Warning color as #EAB308 (yellow)
9. THE App_Resources SHALL define Danger color as #EF4444 (red)
10. THE App_Resources SHALL define Border color as #E2E8F0 (light gray)

### Requirement 2: Cập nhật Typography

**User Story:** As a user, I want the application to use technical-focused fonts, so that the interface feels professional and dashboard-like.

#### Acceptance Criteria

1. THE App_Resources SHALL define FontFamily "Fira Sans" as the primary UI font
2. THE App_Resources SHALL define FontFamily "Fira Code" for technical/code content
3. THE App_Resources SHALL define base font size as 14px
4. THE App_Resources SHALL define heading sizes: H1=24px, H2=20px, H3=16px
5. WHEN displaying technical data (specs, values) THEN THE View SHALL use Fira Code font

### Requirement 3: Cập nhật Button Styles theo Flat Design

**User Story:** As a user, I want buttons to have a clean flat appearance with clear visual feedback, so that I can easily identify interactive elements.

#### Acceptance Criteria

1. THE Design_System SHALL define PrimaryButton with Background #3B82F6, no shadow, CornerRadius 6px
2. THE Design_System SHALL define SecondaryButton with Background #F1F5F9, Border #E2E8F0, no shadow
3. THE Design_System SHALL define CTAButton with Background #F97316 (orange) for important actions
4. THE Design_System SHALL define DangerButton with Background #EF4444
5. WHEN user hovers over a button THEN THE button SHALL change opacity to 0.9 with transition 150ms
6. THE button styles SHALL NOT use any drop shadows or gradients
7. THE button styles SHALL use cursor pointer for all interactive states

### Requirement 4: Cập nhật Navigation Sidebar

**User Story:** As a user, I want the navigation sidebar to follow the flat design system, so that the interface looks cohesive and modern.

#### Acceptance Criteria

1. THE Navigation_Styles SHALL use Background #FFFFFF for sidebar
2. THE Navigation_Styles SHALL use Border color #E2E8F0 for separator
3. WHEN navigation item is selected THEN THE item SHALL have Background #EFF6FF and left border #3B82F6
4. WHEN navigation item is hovered THEN THE item SHALL have Background #F8FAFC
5. THE navigation items SHALL use Text color #374151 for normal state
6. THE navigation items SHALL use Text color #3B82F6 for selected state
7. THE navigation group headers SHALL use color #3B82F6 with font-weight SemiBold

### Requirement 5: Cập nhật Card Styles

**User Story:** As a user, I want content cards to have a clean flat appearance, so that information is easy to read and scan.

#### Acceptance Criteria

1. THE Design_System SHALL define CardStyle with Background #FFFFFF, no shadow
2. THE CardStyle SHALL have Border 1px solid #E2E8F0
3. THE CardStyle SHALL have CornerRadius 8px
4. THE CardStyle SHALL have Padding 20px
5. THE Design_System SHALL NOT use any box-shadow or drop-shadow effects on cards

### Requirement 6: Cập nhật Status Badge Styles

**User Story:** As a user, I want status indicators to be clearly visible with flat colors, so that I can quickly understand test results.

#### Acceptance Criteria

1. THE Design_System SHALL define SuccessBadge with Background #DCFCE7, Text #166534
2. THE Design_System SHALL define WarningBadge with Background #FEF9C3, Text #854D0E
3. THE Design_System SHALL define DangerBadge with Background #FEE2E2, Text #991B1B
4. THE Design_System SHALL define InfoBadge with Background #DBEAFE, Text #1E40AF
5. THE badge styles SHALL have CornerRadius 12px and Padding 8,4

### Requirement 7: Cập nhật MainWindow Layout

**User Story:** As a user, I want the main window to use the new color scheme, so that the overall application feels cohesive.

#### Acceptance Criteria

1. THE MainWindow SHALL use Background #F8FAFC
2. THE MainWindow sidebar SHALL use Background #FFFFFF
3. THE MainWindow content area SHALL use Background #F8FAFC
4. THE MainWindow header logo area SHALL use Primary color #3B82F6

### Requirement 8: Cập nhật tất cả Views với Design System mới

**User Story:** As a user, I want all test views to follow the same design system, so that the experience is consistent across the application.

#### Acceptance Criteria

1. WHEN a View is displayed THEN THE View SHALL use colors from the defined Color_Palette
2. WHEN a View contains buttons THEN THE buttons SHALL use the defined button styles
3. WHEN a View contains cards THEN THE cards SHALL use the defined CardStyle
4. WHEN a View contains status indicators THEN THE indicators SHALL use the defined badge styles
5. THE Views SHALL NOT use inline color definitions that conflict with the Design_System

### Requirement 9: Hover và Transition Effects

**User Story:** As a user, I want smooth but subtle hover effects, so that the interface feels responsive without being distracting.

#### Acceptance Criteria

1. WHEN user hovers over interactive elements THEN THE element SHALL transition with duration 150-200ms
2. THE hover effects SHALL only change color/opacity, NOT scale or position
3. THE Design_System SHALL NOT use any animation effects that cause layout shift
4. WHEN user hovers over cards THEN THE card border SHALL change to #CBD5E1

### Requirement 10: Icon Styling

**User Story:** As a user, I want icons to match the flat design aesthetic, so that visual elements are consistent.

#### Acceptance Criteria

1. THE icons SHALL use Stroke color #6B7280 for normal state
2. WHEN icon is in selected/active state THEN THE icon SHALL use Stroke color #3B82F6
3. THE icons SHALL have consistent StrokeThickness of 1.5px
4. THE icons SHALL NOT use fill colors (outline style only)
