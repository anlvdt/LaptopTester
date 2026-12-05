# Implementation Plan: WPF Accessibility Improvements

## Overview

Cập nhật WPF UI/UX Pro skill files để bổ sung FocusVisualStyle, IsFocused triggers, và AutomationProperties cho tất cả interactive controls. Implementation sẽ cập nhật 3 files: design-tokens.md, control-templates.md, và SKILL.md.

## Tasks

- [x] 1. Add FocusVisual styles to design-tokens.md
  - Add FocusVisual base style with 2px accent border
  - Add FocusVisualRounded style with CornerRadius="8"
  - Add FocusVisualPill style with CornerRadius="9999"
  - Ensure all styles use DynamicResource for Accent color
  - _Requirements: 7.1, 7.2, 7.3, 7.4_

- [x] 2. Update Button styles in control-templates.md
  - [x] 2.1 Update PrimaryButton with FocusVisualStyle and IsFocused trigger
    - Add FocusVisualStyle setter referencing FocusVisualRounded
    - Add IsFocused trigger to change BorderBrush to AccentDark
    - _Requirements: 1.1, 2.1_
  - [x] 2.2 Update SecondaryButton with FocusVisualStyle and IsFocused trigger
    - Add FocusVisualStyle setter referencing FocusVisualRounded
    - Add IsFocused trigger to change BorderBrush to Accent
    - _Requirements: 1.2, 2.2_
  - [x] 2.3 Update DangerButton with FocusVisualStyle and IsFocused trigger
    - Add FocusVisualStyle setter referencing FocusVisualRounded
    - Add IsFocused trigger to change BorderBrush to darker red
    - _Requirements: 1.3, 2.3_
  - [x] 2.4 Update IconButton with FocusVisualStyle and IsFocused trigger
    - Add FocusVisualStyle setter referencing FocusVisualRounded
    - Add IsFocused trigger to change BorderBrush and Foreground
    - _Requirements: 1.4, 2.4_

- [x] 3. Add new control templates to control-templates.md
  - [x] 3.1 Add QuickActionButton style with AutomationProperties support
    - Create style with FocusVisualStyle
    - Add IsFocused trigger
    - Include label TextBlock bound to AutomationProperties.Name
    - Add usage example comment
    - _Requirements: 3.1, 3.2, 3.3_
  - [x] 3.2 Add ToggleSwitch style with focus state
    - Create ToggleButton style with animated thumb
    - Add FocusVisualStyle (FocusVisualPill)
    - Add IsFocused trigger for track border
    - _Requirements: 5.1, 5.2, 5.4_
  - [x] 3.3 Add DarkIconButton style with focus state
    - Create style optimized for dark backgrounds
    - Add FocusVisualStyle
    - Add IsFocused trigger with visible accent border
    - _Requirements: 6.1, 6.2, 6.3, 6.4_

- [x] 4. Update TabNavItem in control-templates.md
  - Add FocusVisualStyle setter
  - Add IsFocused trigger for border
  - Add MultiTrigger for IsFocused + IsChecked combined state
  - _Requirements: 4.1, 4.2, 4.4_

- [x] 5. Update SKILL.md documentation
  - [x] 5.1 Update Accessibility section with focus best practices
    - Add FocusVisualStyle guidance
    - Add IsFocused trigger examples
    - _Requirements: 1.5, 1.6_
  - [x] 5.2 Add QuickActionButton usage example with AutomationProperties
    - Show proper usage with icon and AutomationProperties.Name
    - Include AutomationProperties.HelpText example
    - _Requirements: 3.4_
  - [x] 5.3 Add ToggleSwitch documentation
    - Include template reference
    - Show usage example
    - _Requirements: 5.5_
  - [x] 5.4 Add DarkIconButton documentation
    - Include template reference
    - Show usage example with AutomationProperties
    - _Requirements: 6.5_

- [x] 6. Checkpoint - Review all changes
  - Verify all button styles have FocusVisualStyle
  - Verify all templates have IsFocused triggers
  - Verify documentation is complete
  - Ensure all tests pass, ask the user if questions arise.

## Notes

- All FocusVisualStyle references should use StaticResource (not DynamicResource) for performance
- IsFocused triggers should change BorderBrush, not Background, to avoid conflict with hover states
- AutomationProperties.Name should describe the action, not the visual appearance
- Focus indicators must have minimum 3:1 contrast ratio per WCAG 2.1
