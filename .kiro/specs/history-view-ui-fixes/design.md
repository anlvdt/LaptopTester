# Design Document: History View UI Fixes

## Overview

Tài liệu này mô tả các thay đổi thiết kế để sửa các vấn đề UI/UX trong History View. Các thay đổi tập trung vào cải thiện độ tương phản, khả năng nhìn thấy của các thành phần, và trải nghiệm người dùng trong dark theme.

## Architecture

### Component Structure

```
HistoryView.xaml
├── Filter Section (Card)
│   ├── Quick Filter Buttons (Today, Week, Month)
│   ├── Sort ComboBox (with label)
│   ├── Search TextBox
│   ├── Status Filter ComboBox (with label)
│   ├── Date Range (DatePicker x2 with labels)
│   └── Clear Filters Button
├── Session List (VirtualizingStackPanel)
│   └── Session Card (per item)
│       ├── Date Badge
│       ├── Info Section
│       ├── Status Badges (always at least one)
│       └── Action Buttons (improved visibility)
└── Details Panel

Theme.xaml
├── Calendar Styles (improved contrast)
├── DatePicker Styles (improved placeholder)
├── ComboBox Styles (improved visibility)
└── DarkIconButton Style (improved visibility)
```

### Design Principles

1. **WCAG 2.1 Compliance**: Minimum 4.5:1 contrast ratio for text
2. **Consistency**: All similar elements use the same styling
3. **Feedback**: Clear visual feedback for all interactive states
4. **Accessibility**: Keyboard navigation and screen reader support

## Components and Interfaces

### 1. Calendar Styles (Theme.xaml)

**Current Issues:**
- Calendar popup background too dark, blends with app background
- Today's date (#5 in screenshot) hard to see
- Day numbers have insufficient contrast

**Solution:**
```xml
<!-- Calendar Style for DatePicker - IMPROVED -->
<Style x:Key="DarkCalendar" TargetType="Calendar">
    <Setter Property="Background" Value="{DynamicResource CardBackground}"/>  <!-- #181818 -->
    <Setter Property="Foreground" Value="{DynamicResource TextPrimary}"/>     <!-- #FFFFFF -->
    <Setter Property="BorderBrush" Value="{DynamicResource BorderBrush}"/>    <!-- #282828 -->
    <Setter Property="BorderThickness" Value="1"/>
</Style>

<!-- CalendarDayButton Style - IMPROVED -->
<Style TargetType="CalendarDayButton">
    <Setter Property="Background" Value="Transparent"/>
    <Setter Property="Foreground" Value="{DynamicResource TextPrimary}"/>     <!-- #FFFFFF instead of default -->
    <Setter Property="FontSize" Value="13"/>
    <Setter Property="MinWidth" Value="32"/>
    <Setter Property="MinHeight" Value="32"/>
    <Setter Property="Cursor" Value="Hand"/>
    <Style.Triggers>
        <Trigger Property="IsToday" Value="True">
            <Setter Property="Background" Value="{DynamicResource AccentSubtle}"/>  <!-- #1A3D2A -->
            <Setter Property="Foreground" Value="{DynamicResource Accent}"/>        <!-- #1DB954 -->
            <Setter Property="FontWeight" Value="Bold"/>
        </Trigger>
        <Trigger Property="IsSelected" Value="True">
            <Setter Property="Background" Value="{DynamicResource Accent}"/>
            <Setter Property="Foreground" Value="White"/>
        </Trigger>
        <Trigger Property="IsInactive" Value="True">
            <Setter Property="Foreground" Value="{DynamicResource TextMuted}"/>
        </Trigger>
    </Style.Triggers>
</Style>
```

### 2. DatePicker Placeholder (Theme.xaml)

**Current Issues:**
- Placeholder "Chọn ngày" uses TextMuted (#727272) - too dark
- Insufficient contrast ratio (~2.5:1)

**Solution:**
```xml
<!-- DatePickerTextBox Style - IMPROVED CONTRAST -->
<Style TargetType="DatePickerTextBox">
    <Setter Property="Foreground" Value="{DynamicResource TextPrimary}"/>
    <!-- Watermark uses TextSecondary for better contrast -->
    <ContentControl x:Name="PART_Watermark"
                    Content="Chọn ngày"
                    Foreground="{DynamicResource TextSecondary}"  <!-- #B3B3B3 instead of TextMuted -->
                    .../>
</Style>
```

**Contrast Improvement:**
- Before: TextMuted (#727272) on Surface (#212121) = ~2.5:1
- After: TextSecondary (#B3B3B3) on Surface (#212121) = ~5.5:1 ✓

### 3. ComboBox Labels (HistoryView.xaml)

**Current Issues:**
- Sort dropdown has no label, just "Select..."
- Status filter dropdown has no label
- Users don't know what each dropdown is for

**Solution:**
```xml
<!-- Sort ComboBox with Label -->
<StackPanel Orientation="Horizontal" VerticalAlignment="Center">
    <TextBlock Text="Sắp xếp:" 
               Style="{DynamicResource SmallText}" 
               Foreground="{DynamicResource TextSecondary}"
               VerticalAlignment="Center" 
               Margin="0,0,8,0"/>
    <ComboBox SelectedValue="{Binding CurrentSort}" Width="150">
        <!-- Items -->
    </ComboBox>
</StackPanel>

<!-- Status Filter ComboBox with Label -->
<StackPanel Orientation="Horizontal" VerticalAlignment="Center" Margin="0,0,12,0">
    <TextBlock Text="Trạng thái:" 
               Style="{DynamicResource SmallText}" 
               Foreground="{DynamicResource TextSecondary}"
               VerticalAlignment="Center" 
               Margin="0,0,8,0"/>
    <ComboBox SelectedValue="{Binding FilterStatus}" Width="120">
        <!-- Items -->
    </ComboBox>
</StackPanel>
```

### 4. Action Buttons Visibility (Theme.xaml)

**Current Issues:**
- Icon buttons (export, delete) use default color - too faint
- No clear hover feedback
- Icons blend into dark background

**Solution:**
```xml
<!-- DarkIconButton Style - IMPROVED VISIBILITY -->
<Style x:Key="DarkIconButton" TargetType="Button">
    <Setter Property="Background" Value="Transparent"/>
    <Setter Property="Foreground" Value="{DynamicResource TextSecondary}"/>  <!-- #B3B3B3 instead of default -->
    <Setter Property="Width" Value="36"/>
    <Setter Property="Height" Value="36"/>
    <Setter Property="Cursor" Value="Hand"/>
    <Setter Property="BorderThickness" Value="0"/>
    <Setter Property="FocusVisualStyle" Value="{StaticResource FocusVisual}"/>
    <Setter Property="ToolTipService.InitialShowDelay" Value="300"/>
    <Setter Property="Template">
        <Setter.Value>
            <ControlTemplate TargetType="Button">
                <Border x:Name="border" Background="{TemplateBinding Background}" 
                        CornerRadius="4" Width="{TemplateBinding Width}" Height="{TemplateBinding Height}">
                    <ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center"
                                      TextElement.Foreground="{TemplateBinding Foreground}"/>
                </Border>
                <ControlTemplate.Triggers>
                    <Trigger Property="IsMouseOver" Value="True">
                        <Setter TargetName="border" Property="Background" Value="{DynamicResource Surface}"/>
                        <Setter Property="Foreground" Value="{DynamicResource TextPrimary}"/>
                    </Trigger>
                    <Trigger Property="IsFocused" Value="True">
                        <Setter TargetName="border" Property="Background" Value="{DynamicResource Surface}"/>
                        <Setter Property="Foreground" Value="{DynamicResource TextPrimary}"/>
                    </Trigger>
                    <Trigger Property="IsPressed" Value="True">
                        <Setter TargetName="border" Property="Background" Value="{DynamicResource SurfaceHover}"/>
                    </Trigger>
                </ControlTemplate.Triggers>
            </ControlTemplate>
        </Setter.Value>
    </Setter>
</Style>
```

### 5. Empty State Badge (HistoryView.xaml)

**Current Issues:**
- Sessions with no test results show nothing in status area
- Confusing for users

**Solution:**
```xml
<!-- Add empty state badge when all counts are zero -->
<Border Background="{DynamicResource InfoSubtle}" CornerRadius="4" Padding="10,6"
        Visibility="{Binding HasNoTests, Converter={StaticResource BoolToVisibilityConverter}}">
    <StackPanel Orientation="Horizontal">
        <TextBlock Text="—" Foreground="{DynamicResource Info}" FontSize="12" Margin="0,0,4,0"/>
        <TextBlock Text="Không có test" Foreground="{DynamicResource Info}" FontWeight="SemiBold"/>
    </StackPanel>
</Border>
```

**ViewModel Addition:**
```csharp
public bool HasNoTests => PassedTests == 0 && WarningTests == 0 && FailedTests == 0;
```

### 6. Date Range Separator (HistoryView.xaml)

**Current Issue:**
- Separator "-" uses TextSecondary but should be more visible

**Solution:**
```xml
<TextBlock Text="đến" 
           VerticalAlignment="Center" 
           Margin="0,0,8,0" 
           Foreground="{DynamicResource TextSecondary}"
           Style="{DynamicResource SmallText}"/>
```

## Data Models

### Session Model Extension

```csharp
public class TestSession
{
    // Existing properties...
    
    // New computed property for empty state
    public bool HasNoTests => PassedTests == 0 && WarningTests == 0 && FailedTests == 0;
}
```

## Correctness Properties

*A property is a characteristic or behavior that should hold true across all valid executions of a system—essentially, a formal statement about what the system should do. Properties serve as the bridge between human-readable specifications and machine-verifiable correctness guarantees.*

### Property 1: Session Cards Always Display Status

*For any* test session displayed in the History View, the session card SHALL display at least one status indicator (passed badge, warning badge, failed badge, or empty state badge).

**Validates: Requirements 5.1, 5.3, 5.4**

### Property 2: Contrast Ratio Compliance

*For any* text element in the History View, the contrast ratio between text color and background color SHALL meet WCAG 2.1 AA standard (minimum 4.5:1 for normal text).

**Validates: Requirements 1.1, 1.2, 2.1, 4.1, 6.1**

## Error Handling

| Scenario | Handling |
|----------|----------|
| DatePicker invalid date | Show validation error, keep previous value |
| ComboBox no selection | Display placeholder text |
| Session with null data | Show empty state badge |
| Calendar popup overflow | Position popup to stay within screen bounds |

## Testing Strategy

### Unit Tests

1. **Style Property Tests**: Verify color values in styles match design tokens
2. **ViewModel Tests**: Verify HasNoTests computed property logic
3. **Converter Tests**: Verify visibility converters work correctly

### Property-Based Tests

1. **Property 1**: Generate random sessions with various test counts, verify at least one badge is always visible
2. **Property 2**: Verify all text colors meet contrast requirements against their backgrounds

### Visual Regression Tests

1. Calendar popup appearance in dark theme
2. DatePicker placeholder visibility
3. Action button hover states
4. Empty state badge display

### Accessibility Tests

1. Keyboard navigation through all controls
2. Screen reader announces all labels and states
3. Focus indicators visible on all interactive elements

