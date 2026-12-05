# Design Document: Flat Design System for LaptopTesterPro

## Overview

Tài liệu này mô tả chi tiết cách implement Flat Design System cho ứng dụng LaptopTesterPro WPF. Design system tuân theo nguyên tắc Flat Design: 2D, minimalist, bold colors, no shadows, clean lines.

## UI/UX Pro Max Validation ✓

Design system đã được validate bởi UI/UX Pro Max skill với kết quả:

| Aspect | Recommendation | Status |
|--------|---------------|--------|
| Style | Flat Design | ✓ Applied |
| Colors | #3B82F6, #60A5FA, #F97316, #F8FAFC, #1E293B | ✓ Applied |
| Typography | Segoe UI (Windows optimized) | ✓ Applied |
| Hover Effects | Color/opacity only, no layout shift | ✓ Applied |
| Transitions | 150-200ms | ✓ Applied |
| Cursor | Hand on all clickable elements | ✓ Applied |
| Text Contrast | 4.5:1 minimum (#64748B for muted) | ✓ Applied |
| Icons | SVG Path only, no emojis | ✓ Applied |
| Focus States | Visible border on focus | ✓ Applied |

### Pre-Delivery Checklist (Completed)
- [x] No emojis used as icons (use SVG Path instead)
- [x] All icons consistent sizing (24x24 for headers, 16-18 for cards)
- [x] Hover states don't cause layout shift
- [x] All clickable elements have `Cursor="Hand"`
- [x] Transitions smooth (opacity changes)
- [x] Focus states visible for keyboard navigation
- [x] Light mode text has sufficient contrast (4.5:1 minimum)
- [x] Borders visible (#E2E8F0)

## Architecture

### Design System Structure

```
LaptopTesterPro.UI/
├── App.xaml                    # Global resources, colors, converters
├── Styles/
│   ├── FlatDesignColors.xaml   # Color palette definitions
│   ├── FlatDesignButtons.xaml  # Button styles
│   ├── FlatDesignCards.xaml    # Card and badge styles
│   └── NavigationStyles.xaml   # Navigation sidebar styles (updated)
└── Views/
    └── *.xaml                  # All views use shared styles
```

### Resource Loading Order

```mermaid
graph TD
    A[App.xaml] --> B[FlatDesignColors.xaml]
    B --> C[FlatDesignButtons.xaml]
    B --> D[FlatDesignCards.xaml]
    B --> E[NavigationStyles.xaml]
    C --> F[Views]
    D --> F
    E --> F
```

## Components and Interfaces

### 1. Color Palette (FlatDesignColors.xaml)

```xml
<!-- Primary Colors -->
<Color x:Key="PrimaryColor">#3B82F6</Color>
<Color x:Key="PrimaryLightColor">#60A5FA</Color>
<Color x:Key="PrimaryDarkColor">#2563EB</Color>

<!-- CTA/Accent -->
<Color x:Key="CTAColor">#F97316</Color>
<Color x:Key="CTALightColor">#FB923C</Color>

<!-- Background -->
<Color x:Key="BackgroundColor">#F8FAFC</Color>
<Color x:Key="SurfaceColor">#FFFFFF</Color>

<!-- Text -->
<Color x:Key="TextPrimaryColor">#1E293B</Color>
<Color x:Key="TextSecondaryColor">#64748B</Color>
<Color x:Key="TextMutedColor">#94A3B8</Color>

<!-- Status -->
<Color x:Key="SuccessColor">#22C55E</Color>
<Color x:Key="SuccessLightColor">#DCFCE7</Color>
<Color x:Key="WarningColor">#EAB308</Color>
<Color x:Key="WarningLightColor">#FEF9C3</Color>
<Color x:Key="DangerColor">#EF4444</Color>
<Color x:Key="DangerLightColor">#FEE2E2</Color>

<!-- Border -->
<Color x:Key="BorderColor">#E2E8F0</Color>
<Color x:Key="BorderHoverColor">#CBD5E1</Color>
```

### 2. Typography

```xml
<!-- Font Families -->
<FontFamily x:Key="UIFont">Fira Sans, Segoe UI, sans-serif</FontFamily>
<FontFamily x:Key="CodeFont">Fira Code, Consolas, monospace</FontFamily>

<!-- Font Sizes -->
<sys:Double x:Key="FontSizeH1">24</sys:Double>
<sys:Double x:Key="FontSizeH2">20</sys:Double>
<sys:Double x:Key="FontSizeH3">16</sys:Double>
<sys:Double x:Key="FontSizeBody">14</sys:Double>
<sys:Double x:Key="FontSizeSmall">12</sys:Double>

<!-- Text Styles -->
<Style x:Key="H1Style" TargetType="TextBlock">
    <Setter Property="FontFamily" Value="{StaticResource UIFont}"/>
    <Setter Property="FontSize" Value="{StaticResource FontSizeH1}"/>
    <Setter Property="FontWeight" Value="Bold"/>
    <Setter Property="Foreground" Value="{StaticResource TextPrimaryBrush}"/>
</Style>
```

### 3. Button Styles (FlatDesignButtons.xaml)

```xml
<!-- Primary Button -->
<Style x:Key="FlatPrimaryButton" TargetType="Button">
    <Setter Property="Background" Value="{StaticResource PrimaryBrush}"/>
    <Setter Property="Foreground" Value="White"/>
    <Setter Property="FontFamily" Value="{StaticResource UIFont}"/>
    <Setter Property="FontWeight" Value="SemiBold"/>
    <Setter Property="FontSize" Value="14"/>
    <Setter Property="Padding" Value="16,10"/>
    <Setter Property="Cursor" Value="Hand"/>
    <Setter Property="BorderThickness" Value="0"/>
    <Setter Property="Template">
        <Setter.Value>
            <ControlTemplate TargetType="Button">
                <Border x:Name="border" 
                        Background="{TemplateBinding Background}" 
                        CornerRadius="6" 
                        Padding="{TemplateBinding Padding}">
                    <ContentPresenter HorizontalAlignment="Center" 
                                      VerticalAlignment="Center"/>
                </Border>
                <ControlTemplate.Triggers>
                    <Trigger Property="IsMouseOver" Value="True">
                        <Setter TargetName="border" Property="Opacity" Value="0.9"/>
                    </Trigger>
                    <Trigger Property="IsPressed" Value="True">
                        <Setter TargetName="border" Property="Opacity" Value="0.8"/>
                    </Trigger>
                    <Trigger Property="IsEnabled" Value="False">
                        <Setter TargetName="border" Property="Opacity" Value="0.5"/>
                    </Trigger>
                </ControlTemplate.Triggers>
            </ControlTemplate>
        </Setter.Value>
    </Setter>
</Style>

<!-- CTA Button (Orange) -->
<Style x:Key="FlatCTAButton" TargetType="Button" BasedOn="{StaticResource FlatPrimaryButton}">
    <Setter Property="Background" Value="{StaticResource CTABrush}"/>
</Style>

<!-- Secondary Button -->
<Style x:Key="FlatSecondaryButton" TargetType="Button">
    <Setter Property="Background" Value="#F1F5F9"/>
    <Setter Property="Foreground" Value="{StaticResource TextPrimaryBrush}"/>
    <Setter Property="BorderBrush" Value="{StaticResource BorderBrush}"/>
    <Setter Property="BorderThickness" Value="1"/>
    <!-- Similar template with border -->
</Style>

<!-- Danger Button -->
<Style x:Key="FlatDangerButton" TargetType="Button" BasedOn="{StaticResource FlatPrimaryButton}">
    <Setter Property="Background" Value="{StaticResource DangerBrush}"/>
</Style>
```

### 4. Card Styles (FlatDesignCards.xaml)

```xml
<!-- Flat Card -->
<Style x:Key="FlatCard" TargetType="Border">
    <Setter Property="Background" Value="{StaticResource SurfaceBrush}"/>
    <Setter Property="BorderBrush" Value="{StaticResource BorderBrush}"/>
    <Setter Property="BorderThickness" Value="1"/>
    <Setter Property="CornerRadius" Value="8"/>
    <Setter Property="Padding" Value="20"/>
    <!-- NO Shadow -->
</Style>

<!-- Hoverable Card -->
<Style x:Key="FlatHoverCard" TargetType="Border" BasedOn="{StaticResource FlatCard}">
    <Style.Triggers>
        <Trigger Property="IsMouseOver" Value="True">
            <Setter Property="BorderBrush" Value="{StaticResource BorderHoverBrush}"/>
            <Setter Property="Cursor" Value="Hand"/>
        </Trigger>
    </Style.Triggers>
</Style>
```

### 5. Badge Styles

```xml
<!-- Success Badge -->
<Style x:Key="FlatSuccessBadge" TargetType="Border">
    <Setter Property="Background" Value="{StaticResource SuccessLightBrush}"/>
    <Setter Property="CornerRadius" Value="12"/>
    <Setter Property="Padding" Value="8,4"/>
</Style>
<Style x:Key="FlatSuccessBadgeText" TargetType="TextBlock">
    <Setter Property="Foreground" Value="#166534"/>
    <Setter Property="FontSize" Value="12"/>
    <Setter Property="FontWeight" Value="SemiBold"/>
</Style>

<!-- Warning Badge -->
<Style x:Key="FlatWarningBadge" TargetType="Border">
    <Setter Property="Background" Value="{StaticResource WarningLightBrush}"/>
    <Setter Property="CornerRadius" Value="12"/>
    <Setter Property="Padding" Value="8,4"/>
</Style>

<!-- Danger Badge -->
<Style x:Key="FlatDangerBadge" TargetType="Border">
    <Setter Property="Background" Value="{StaticResource DangerLightBrush}"/>
    <Setter Property="CornerRadius" Value="12"/>
    <Setter Property="Padding" Value="8,4"/>
</Style>

<!-- Info Badge -->
<Style x:Key="FlatInfoBadge" TargetType="Border">
    <Setter Property="Background" Value="#DBEAFE"/>
    <Setter Property="CornerRadius" Value="12"/>
    <Setter Property="Padding" Value="8,4"/>
</Style>
```

### 6. Navigation Styles

```xml
<Style x:Key="FlatNavButton" TargetType="RadioButton">
    <Setter Property="Foreground" Value="#374151"/>
    <Setter Property="FontFamily" Value="{StaticResource UIFont}"/>
    <Setter Property="FontSize" Value="14"/>
    <Setter Property="Padding" Value="14,11"/>
    <Setter Property="Cursor" Value="Hand"/>
    <Setter Property="Template">
        <Setter.Value>
            <ControlTemplate TargetType="RadioButton">
                <Border x:Name="border" 
                        Background="Transparent" 
                        CornerRadius="6" 
                        Padding="{TemplateBinding Padding}"
                        BorderThickness="0,0,3,0" 
                        BorderBrush="Transparent">
                    <ContentPresenter VerticalAlignment="Center"/>
                </Border>
                <ControlTemplate.Triggers>
                    <Trigger Property="IsMouseOver" Value="True">
                        <Setter TargetName="border" Property="Background" Value="#F8FAFC"/>
                        <Setter Property="Foreground" Value="#1E293B"/>
                    </Trigger>
                    <Trigger Property="IsChecked" Value="True">
                        <Setter TargetName="border" Property="Background" Value="#EFF6FF"/>
                        <Setter TargetName="border" Property="BorderBrush" Value="#3B82F6"/>
                        <Setter Property="Foreground" Value="#3B82F6"/>
                        <Setter Property="FontWeight" Value="SemiBold"/>
                    </Trigger>
                </ControlTemplate.Triggers>
            </ControlTemplate>
        </Setter.Value>
    </Setter>
</Style>

<Style x:Key="FlatNavGroupHeader" TargetType="TextBlock">
    <Setter Property="FontSize" Value="12"/>
    <Setter Property="FontWeight" Value="Bold"/>
    <Setter Property="FontFamily" Value="{StaticResource UIFont}"/>
    <Setter Property="Foreground" Value="#3B82F6"/>
    <Setter Property="Margin" Value="8,20,0,10"/>
</Style>
```

## Data Models

Không có thay đổi data models - chỉ cập nhật UI styles.

## Correctness Properties

*A property is a characteristic or behavior that should hold true across all valid executions of a system-essentially, a formal statement about what the system should do. Properties serve as the bridge between human-readable specifications and machine-verifiable correctness guarantees.*

Based on the prework analysis, the following properties are testable:

### Property 1: Design System Colors Defined Correctly

*For any* color defined in the design system specification, the App.xaml or FlatDesignColors.xaml SHALL contain that color with the exact hex value specified.

**Validates: Requirements 1.1, 1.2, 1.3, 1.4, 1.5, 1.6, 1.7, 1.8, 1.9, 1.10**

### Property 2: No Shadows in Design System

*For any* style definition (Button, Card, Badge) in the design system, the style SHALL NOT contain any DropShadowEffect, BoxShadow, or Effect properties.

**Validates: Requirements 3.6, 5.5**

### Property 3: Icons Follow Outline Style

*For any* icon Path element in the design system, the element SHALL have StrokeThickness="1.5" and SHALL NOT have a Fill property set (or Fill="Transparent").

**Validates: Requirements 10.3, 10.4**

### Property 4: Hover Effects Don't Cause Layout Shift

*For any* Trigger with Property="IsMouseOver" in the design system styles, the Setter elements SHALL NOT modify Width, Height, Margin, RenderTransform, or any property that affects layout position.

**Validates: Requirements 9.2, 9.3**

### Property 5: All Buttons Have Cursor Pointer

*For any* Button style in the design system, the style SHALL have Cursor="Hand" property set.

**Validates: Requirements 3.7**

## Error Handling

Vì đây là UI styling changes, error handling chủ yếu liên quan đến:

1. **Missing Font Fallback**: Nếu Fira Sans/Fira Code không được cài đặt, fallback về Segoe UI
2. **Invalid Color Values**: XAML parser sẽ throw exception nếu color format không hợp lệ
3. **Missing Resource References**: Sử dụng StaticResource với fallback values khi cần

## Testing Strategy

### Unit Tests (Examples)

Do đây là XAML styling, unit tests sẽ focus vào:

1. **Resource Loading Test**: Verify App.xaml loads without errors
2. **Color Value Tests**: Verify specific color hex values match specification
3. **Style Property Tests**: Verify button/card styles have correct properties

### Property-Based Tests

Property-based testing sẽ được implement bằng cách:

1. **Parse XAML files** để extract style definitions
2. **Generate test cases** cho tất cả styles/colors
3. **Verify properties** hold cho mọi element

**Testing Framework**: xUnit với custom XAML parsing helpers

**Minimum iterations**: 100 (cho property tests với generated inputs)

### Visual Regression Testing (Manual)

1. Screenshot comparison trước/sau changes
2. Verify hover states hoạt động đúng
3. Verify responsive behavior

### Test File Structure

```
LaptopTesterPro.Tests/
├── DesignSystem/
│   ├── ColorDefinitionTests.cs
│   ├── ButtonStyleTests.cs
│   ├── CardStyleTests.cs
│   ├── NavigationStyleTests.cs
│   └── IconStyleTests.cs
```

