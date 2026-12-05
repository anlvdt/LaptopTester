# Design Document: WPF Accessibility Improvements

## Overview

Thiết kế cải thiện accessibility cho WPF UI/UX Pro skill bằng cách bổ sung FocusVisualStyle, IsFocused triggers, và AutomationProperties cho tất cả interactive controls. Mục tiêu là đảm bảo WCAG 2.1 Level AA compliance cho keyboard navigation và screen reader support.

## Architecture

### Focus System Architecture

```
┌─────────────────────────────────────────────────────────────┐
│                    Focus Visual System                       │
├─────────────────────────────────────────────────────────────┤
│  design-tokens.md                                            │
│  ├── FocusVisual (base style)                               │
│  ├── FocusVisualRounded (for rounded controls)              │
│  └── Focus color tokens                                      │
├─────────────────────────────────────────────────────────────┤
│  control-templates.md                                        │
│  ├── Button styles (with FocusVisualStyle + IsFocused)      │
│  ├── TabNavItem (with focus indicators)                     │
│  ├── ToggleSwitch (with focus state)                        │
│  └── DarkIconButton (with focus state)                      │
├─────────────────────────────────────────────────────────────┤
│  SKILL.md                                                    │
│  ├── Updated examples with AutomationProperties             │
│  └── Focus best practices documentation                     │
└─────────────────────────────────────────────────────────────┘
```

### Focus Indicator Strategy

Sử dụng dual-layer approach:
1. **FocusVisualStyle**: Outer border indicator (keyboard focus only)
2. **IsFocused Trigger**: Inner border/background change (all focus)

## Components and Interfaces

### 1. Standard FocusVisual Styles (design-tokens.md)

```xml
<!-- Base Focus Visual Style -->
<Style x:Key="FocusVisual">
    <Setter Property="Control.Template">
        <Setter.Value>
            <ControlTemplate>
                <Border BorderBrush="{DynamicResource Accent}" 
                        BorderThickness="2" 
                        CornerRadius="4"
                        Margin="-3"/>
            </ControlTemplate>
        </Setter.Value>
    </Setter>
</Style>

<!-- Rounded Focus Visual (for buttons with larger radius) -->
<Style x:Key="FocusVisualRounded">
    <Setter Property="Control.Template">
        <Setter.Value>
            <ControlTemplate>
                <Border BorderBrush="{DynamicResource Accent}" 
                        BorderThickness="2" 
                        CornerRadius="8"
                        Margin="-3"/>
            </ControlTemplate>
        </Setter.Value>
    </Setter>
</Style>

<!-- Pill Focus Visual (for pill-shaped controls) -->
<Style x:Key="FocusVisualPill">
    <Setter Property="Control.Template">
        <Setter.Value>
            <ControlTemplate>
                <Border BorderBrush="{DynamicResource Accent}" 
                        BorderThickness="2" 
                        CornerRadius="9999"
                        Margin="-3"/>
            </ControlTemplate>
        </Setter.Value>
    </Setter>
</Style>
```

### 2. Updated Button Styles (control-templates.md)

#### PrimaryButton với Focus Support

```xml
<Style x:Key="PrimaryButton" TargetType="Button">
    <Setter Property="Background" Value="{DynamicResource Accent}"/>
    <Setter Property="Foreground" Value="White"/>
    <Setter Property="FontFamily" Value="{DynamicResource BodyFont}"/>
    <Setter Property="FontWeight" Value="SemiBold"/>
    <Setter Property="FontSize" Value="14"/>
    <Setter Property="Padding" Value="20,10"/>
    <Setter Property="Cursor" Value="Hand"/>
    <Setter Property="BorderThickness" Value="0"/>
    <Setter Property="FocusVisualStyle" Value="{StaticResource FocusVisualRounded}"/>
    <Setter Property="Template">
        <Setter.Value>
            <ControlTemplate TargetType="Button">
                <Border x:Name="border" 
                        Background="{TemplateBinding Background}" 
                        CornerRadius="6" 
                        Padding="{TemplateBinding Padding}"
                        BorderThickness="2"
                        BorderBrush="Transparent">
                    <ContentPresenter HorizontalAlignment="Center" 
                                      VerticalAlignment="Center"/>
                </Border>
                <ControlTemplate.Triggers>
                    <Trigger Property="IsMouseOver" Value="True">
                        <Setter TargetName="border" Property="Background" 
                                Value="{DynamicResource AccentHover}"/>
                    </Trigger>
                    <Trigger Property="IsPressed" Value="True">
                        <Setter TargetName="border" Property="Background" 
                                Value="{DynamicResource AccentDark}"/>
                    </Trigger>
                    <Trigger Property="IsEnabled" Value="False">
                        <Setter TargetName="border" Property="Opacity" Value="0.4"/>
                    </Trigger>
                    <Trigger Property="IsFocused" Value="True">
                        <Setter TargetName="border" Property="BorderBrush" 
                                Value="{DynamicResource AccentDark}"/>
                    </Trigger>
                </ControlTemplate.Triggers>
            </ControlTemplate>
        </Setter.Value>
    </Setter>
</Style>
```

#### IconButton với Focus Support

```xml
<Style x:Key="IconButton" TargetType="Button">
    <Setter Property="Background" Value="Transparent"/>
    <Setter Property="Foreground" Value="{DynamicResource TextMuted}"/>
    <Setter Property="Width" Value="40"/>
    <Setter Property="Height" Value="40"/>
    <Setter Property="Cursor" Value="Hand"/>
    <Setter Property="BorderThickness" Value="0"/>
    <Setter Property="FocusVisualStyle" Value="{StaticResource FocusVisualRounded}"/>
    <Setter Property="Template">
        <Setter.Value>
            <ControlTemplate TargetType="Button">
                <Border x:Name="border" 
                        Background="{TemplateBinding Background}" 
                        CornerRadius="6"
                        Width="{TemplateBinding Width}"
                        Height="{TemplateBinding Height}"
                        BorderThickness="2"
                        BorderBrush="Transparent">
                    <ContentPresenter HorizontalAlignment="Center" 
                                      VerticalAlignment="Center"/>
                </Border>
                <ControlTemplate.Triggers>
                    <Trigger Property="IsMouseOver" Value="True">
                        <Setter TargetName="border" Property="Background" 
                                Value="{DynamicResource Surface}"/>
                        <Setter Property="Foreground" 
                                Value="{DynamicResource TextPrimary}"/>
                    </Trigger>
                    <Trigger Property="IsPressed" Value="True">
                        <Setter TargetName="border" Property="Background" 
                                Value="{DynamicResource SurfaceHover}"/>
                    </Trigger>
                    <Trigger Property="IsFocused" Value="True">
                        <Setter TargetName="border" Property="BorderBrush" 
                                Value="{DynamicResource Accent}"/>
                        <Setter Property="Foreground" 
                                Value="{DynamicResource TextPrimary}"/>
                    </Trigger>
                </ControlTemplate.Triggers>
            </ControlTemplate>
        </Setter.Value>
    </Setter>
</Style>
```

### 3. QuickActionButton với AutomationProperties

```xml
<Style x:Key="QuickActionButton" TargetType="Button">
    <Setter Property="Background" Value="{DynamicResource CardBackground}"/>
    <Setter Property="Foreground" Value="{DynamicResource TextPrimary}"/>
    <Setter Property="Width" Value="80"/>
    <Setter Property="Height" Value="80"/>
    <Setter Property="Cursor" Value="Hand"/>
    <Setter Property="FocusVisualStyle" Value="{StaticResource FocusVisualRounded}"/>
    <Setter Property="Template">
        <Setter.Value>
            <ControlTemplate TargetType="Button">
                <Border x:Name="border" 
                        Background="{TemplateBinding Background}" 
                        CornerRadius="8"
                        BorderThickness="2"
                        BorderBrush="Transparent"
                        Padding="8">
                    <StackPanel VerticalAlignment="Center" 
                                HorizontalAlignment="Center">
                        <ContentPresenter HorizontalAlignment="Center"/>
                        <TextBlock x:Name="label"
                                   Text="{TemplateBinding AutomationProperties.Name}"
                                   FontSize="11"
                                   Foreground="{DynamicResource TextSecondary}"
                                   HorizontalAlignment="Center"
                                   Margin="0,4,0,0"
                                   TextTrimming="CharacterEllipsis"/>
                    </StackPanel>
                </Border>
                <ControlTemplate.Triggers>
                    <Trigger Property="IsMouseOver" Value="True">
                        <Setter TargetName="border" Property="Background" 
                                Value="{DynamicResource CardHover}"/>
                    </Trigger>
                    <Trigger Property="IsPressed" Value="True">
                        <Setter TargetName="border" Property="Background" 
                                Value="{DynamicResource Surface}"/>
                    </Trigger>
                    <Trigger Property="IsFocused" Value="True">
                        <Setter TargetName="border" Property="BorderBrush" 
                                Value="{DynamicResource Accent}"/>
                    </Trigger>
                </ControlTemplate.Triggers>
            </ControlTemplate>
        </Setter.Value>
    </Setter>
</Style>

<!-- Usage Example -->
<!--
<Button Style="{StaticResource QuickActionButton}"
        AutomationProperties.Name="Run Tests"
        AutomationProperties.HelpText="Execute all hardware tests">
    <TextBlock Text="&#xE768;" FontFamily="Segoe MDL2 Assets" FontSize="24"/>
</Button>
-->
```

### 4. TabNavItem với Focus Indicators

```xml
<Style x:Key="TabNavItem" TargetType="RadioButton">
    <Setter Property="Background" Value="Transparent"/>
    <Setter Property="Foreground" Value="{DynamicResource TextSecondary}"/>
    <Setter Property="FontSize" Value="14"/>
    <Setter Property="FontWeight" Value="Medium"/>
    <Setter Property="Padding" Value="16,10"/>
    <Setter Property="Cursor" Value="Hand"/>
    <Setter Property="FocusVisualStyle" Value="{StaticResource FocusVisualRounded}"/>
    <Setter Property="Template">
        <Setter.Value>
            <ControlTemplate TargetType="RadioButton">
                <Border x:Name="border"
                        Background="{TemplateBinding Background}"
                        CornerRadius="6"
                        Padding="{TemplateBinding Padding}"
                        BorderThickness="2"
                        BorderBrush="Transparent">
                    <ContentPresenter HorizontalAlignment="Center"
                                      VerticalAlignment="Center"/>
                </Border>
                <ControlTemplate.Triggers>
                    <Trigger Property="IsMouseOver" Value="True">
                        <Setter TargetName="border" Property="Background" 
                                Value="{DynamicResource SurfaceHover}"/>
                    </Trigger>
                    <Trigger Property="IsChecked" Value="True">
                        <Setter TargetName="border" Property="Background" 
                                Value="{DynamicResource CardBackground}"/>
                        <Setter Property="Foreground" 
                                Value="{DynamicResource TextPrimary}"/>
                        <Setter Property="FontWeight" Value="SemiBold"/>
                    </Trigger>
                    <Trigger Property="IsFocused" Value="True">
                        <Setter TargetName="border" Property="BorderBrush" 
                                Value="{DynamicResource Accent}"/>
                    </Trigger>
                    <!-- Combined state: Focused + Checked -->
                    <MultiTrigger>
                        <MultiTrigger.Conditions>
                            <Condition Property="IsFocused" Value="True"/>
                            <Condition Property="IsChecked" Value="True"/>
                        </MultiTrigger.Conditions>
                        <Setter TargetName="border" Property="BorderBrush" 
                                Value="{DynamicResource AccentDark}"/>
                    </MultiTrigger>
                </ControlTemplate.Triggers>
            </ControlTemplate>
        </Setter.Value>
    </Setter>
</Style>
```

### 5. ToggleSwitch với Focus State

```xml
<Style x:Key="ToggleSwitch" TargetType="ToggleButton">
    <Setter Property="Width" Value="44"/>
    <Setter Property="Height" Value="24"/>
    <Setter Property="Cursor" Value="Hand"/>
    <Setter Property="FocusVisualStyle" Value="{StaticResource FocusVisualPill}"/>
    <Setter Property="Template">
        <Setter.Value>
            <ControlTemplate TargetType="ToggleButton">
                <Grid>
                    <Border x:Name="track"
                            Background="{DynamicResource Surface}"
                            CornerRadius="12"
                            BorderThickness="2"
                            BorderBrush="Transparent"/>
                    <Border x:Name="thumb"
                            Width="18" Height="18"
                            Background="White"
                            CornerRadius="9"
                            HorizontalAlignment="Left"
                            Margin="3,0,0,0">
                        <Border.RenderTransform>
                            <TranslateTransform x:Name="thumbTransform" X="0"/>
                        </Border.RenderTransform>
                    </Border>
                </Grid>
                <ControlTemplate.Triggers>
                    <Trigger Property="IsChecked" Value="True">
                        <Setter TargetName="track" Property="Background" 
                                Value="{DynamicResource Accent}"/>
                        <Trigger.EnterActions>
                            <BeginStoryboard>
                                <Storyboard>
                                    <DoubleAnimation 
                                        Storyboard.TargetName="thumbTransform"
                                        Storyboard.TargetProperty="X"
                                        To="20" Duration="0:0:0.15">
                                        <DoubleAnimation.EasingFunction>
                                            <QuadraticEase EasingMode="EaseOut"/>
                                        </DoubleAnimation.EasingFunction>
                                    </DoubleAnimation>
                                </Storyboard>
                            </BeginStoryboard>
                        </Trigger.EnterActions>
                        <Trigger.ExitActions>
                            <BeginStoryboard>
                                <Storyboard>
                                    <DoubleAnimation 
                                        Storyboard.TargetName="thumbTransform"
                                        Storyboard.TargetProperty="X"
                                        To="0" Duration="0:0:0.15">
                                        <DoubleAnimation.EasingFunction>
                                            <QuadraticEase EasingMode="EaseOut"/>
                                        </DoubleAnimation.EasingFunction>
                                    </DoubleAnimation>
                                </Storyboard>
                            </BeginStoryboard>
                        </Trigger.ExitActions>
                    </Trigger>
                    <Trigger Property="IsMouseOver" Value="True">
                        <Setter TargetName="thumb" Property="Background" 
                                Value="#F0F0F0"/>
                    </Trigger>
                    <Trigger Property="IsFocused" Value="True">
                        <Setter TargetName="track" Property="BorderBrush" 
                                Value="{DynamicResource Accent}"/>
                    </Trigger>
                    <Trigger Property="IsEnabled" Value="False">
                        <Setter Property="Opacity" Value="0.4"/>
                    </Trigger>
                </ControlTemplate.Triggers>
            </ControlTemplate>
        </Setter.Value>
    </Setter>
</Style>
```

### 6. DarkIconButton với Focus State

```xml
<Style x:Key="DarkIconButton" TargetType="Button">
    <Setter Property="Background" Value="Transparent"/>
    <Setter Property="Foreground" Value="{DynamicResource TextMuted}"/>
    <Setter Property="Width" Value="36"/>
    <Setter Property="Height" Value="36"/>
    <Setter Property="Cursor" Value="Hand"/>
    <Setter Property="BorderThickness" Value="0"/>
    <Setter Property="FocusVisualStyle" Value="{StaticResource FocusVisualRounded}"/>
    <Setter Property="Template">
        <Setter.Value>
            <ControlTemplate TargetType="Button">
                <Border x:Name="border" 
                        Background="{TemplateBinding Background}" 
                        CornerRadius="6"
                        Width="{TemplateBinding Width}"
                        Height="{TemplateBinding Height}"
                        BorderThickness="2"
                        BorderBrush="Transparent">
                    <ContentPresenter HorizontalAlignment="Center" 
                                      VerticalAlignment="Center"/>
                </Border>
                <ControlTemplate.Triggers>
                    <Trigger Property="IsMouseOver" Value="True">
                        <Setter TargetName="border" Property="Background" 
                                Value="{DynamicResource Surface}"/>
                        <Setter Property="Foreground" 
                                Value="{DynamicResource TextSecondary}"/>
                    </Trigger>
                    <Trigger Property="IsPressed" Value="True">
                        <Setter TargetName="border" Property="Background" 
                                Value="{DynamicResource SurfaceHover}"/>
                        <Setter Property="Foreground" 
                                Value="{DynamicResource TextPrimary}"/>
                    </Trigger>
                    <Trigger Property="IsFocused" Value="True">
                        <Setter TargetName="border" Property="BorderBrush" 
                                Value="{DynamicResource Accent}"/>
                        <Setter Property="Foreground" 
                                Value="{DynamicResource TextSecondary}"/>
                    </Trigger>
                    <Trigger Property="IsEnabled" Value="False">
                        <Setter Property="Opacity" Value="0.3"/>
                    </Trigger>
                </ControlTemplate.Triggers>
            </ControlTemplate>
        </Setter.Value>
    </Setter>
</Style>
```

## Data Models

Không có data models mới - chỉ cập nhật XAML styles và templates.



## Correctness Properties

*A property is a characteristic or behavior that should hold true across all valid executions of a system-essentially, a formal statement about what the system should do. Properties serve as the bridge between human-readable specifications and machine-verifiable correctness guarantees.*

Based on the prework analysis, most acceptance criteria are example-based (checking if specific XAML elements exist) rather than property-based. The testable criteria are primarily structural checks on XAML files.

### Property 1: All Interactive Control Styles Reference FocusVisual

*For any* button or interactive control style defined in control-templates.md, the style SHALL include a FocusVisualStyle setter referencing a standard FocusVisual resource.

**Validates: Requirements 1.1, 1.2, 1.3, 1.4, 4.1, 5.1, 6.1, 7.5**

### Property 2: All Button Templates Include IsFocused Trigger

*For any* button ControlTemplate defined in control-templates.md, the template SHALL include an IsFocused trigger that modifies BorderBrush property.

**Validates: Requirements 2.1, 2.2, 2.3, 2.4, 4.2, 5.2, 6.2**

### Property 3: FocusVisual Style Uses DynamicResource

*For any* FocusVisual style defined in design-tokens.md, the BorderBrush SHALL use DynamicResource for theme-aware color binding.

**Validates: Requirements 7.2**

## Error Handling

### Missing FocusVisualStyle
- If a control style is missing FocusVisualStyle, keyboard users won't see focus indicators
- Solution: Always include `<Setter Property="FocusVisualStyle" Value="{StaticResource FocusVisual}"/>`

### Missing IsFocused Trigger
- If ControlTemplate lacks IsFocused trigger, focus state won't have visual feedback
- Solution: Add trigger in ControlTemplate.Triggers section

### Incorrect Resource Reference
- If FocusVisualStyle references non-existent resource, runtime error occurs
- Solution: Ensure FocusVisual styles are defined in design-tokens.md and merged into App.xaml

## Testing Strategy

### Manual Testing Approach

Do đây là XAML styles/templates, testing chủ yếu là:

1. **Visual Inspection**: Kiểm tra focus indicators hiển thị đúng khi Tab qua controls
2. **Keyboard Navigation**: Test Tab order và focus flow
3. **Screen Reader Testing**: Sử dụng Narrator để verify AutomationProperties
4. **Contrast Checking**: Sử dụng Color Contrast Analyzer để verify 3:1 ratio

### Automated Verification

Có thể tạo unit tests để verify XAML structure:

```csharp
[TestMethod]
public void PrimaryButton_ShouldHaveFocusVisualStyle()
{
    var style = Application.Current.FindResource("PrimaryButton") as Style;
    var focusVisualSetter = style.Setters
        .OfType<Setter>()
        .FirstOrDefault(s => s.Property == FrameworkElement.FocusVisualStyleProperty);
    
    Assert.IsNotNull(focusVisualSetter, "PrimaryButton should have FocusVisualStyle");
}

[TestMethod]
public void PrimaryButton_TemplateShouldHaveIsFocusedTrigger()
{
    var style = Application.Current.FindResource("PrimaryButton") as Style;
    var templateSetter = style.Setters
        .OfType<Setter>()
        .FirstOrDefault(s => s.Property == Control.TemplateProperty);
    
    var template = templateSetter?.Value as ControlTemplate;
    var triggers = template?.Triggers;
    
    var focusTrigger = triggers?
        .OfType<Trigger>()
        .FirstOrDefault(t => t.Property == UIElement.IsFocusedProperty);
    
    Assert.IsNotNull(focusTrigger, "PrimaryButton template should have IsFocused trigger");
}
```

### Accessibility Testing Checklist

- [ ] Tab through all buttons - focus indicator visible
- [ ] Tab through TabNavItem - focus distinct from selected state
- [ ] Tab to ToggleSwitch - focus indicator visible
- [ ] Tab to DarkIconButton - focus visible on dark background
- [ ] Narrator announces QuickActionButton name
- [ ] Focus indicator has 3:1 contrast (use Color Contrast Analyzer)
