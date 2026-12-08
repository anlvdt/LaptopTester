using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using System.Threading;
using System.Threading.Tasks;
using System;
using System.Collections.Generic;

namespace LaptopTesterPro.UI.Views;

public partial class QuickTestWizardView : UserControl
{
    private ISpeakerTestService? _speakerService;
    private readonly HashSet<Key> _pressedKeys = new();
    private Window? _activeModal;
    private QuickTestWizardViewModel? _viewModel;
    private readonly ILocalizationService? _localization;
    private enum TestResult { Pending, Pass, Fail, Skip }
    
    private string L(string key) => _localization?.Get(key) ?? key;
    
    public QuickTestWizardView()
    {
        InitializeComponent();
        _speakerService = App.Services?.GetService<ISpeakerTestService>();
        _localization = App.Services?.GetService<ILocalizationService>();
        this.PreviewKeyDown += OnKeyboardTestKeyDown;
        this.PreviewKeyUp += OnKeyboardTestKeyUp;
        
        this.DataContextChanged += OnDataContextChanged;
        this.Loaded += OnViewLoaded;
        this.Unloaded += OnViewUnloaded;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_viewModel != null)
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;

        _viewModel = DataContext as QuickTestWizardViewModel;

        if (_viewModel != null)
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    private void OnViewUnloaded(object sender, RoutedEventArgs e)
    {
        if (_viewModel != null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }
        if (_activeModal != null)
        {
            try { _activeModal.Close(); } catch { /* ignore */ }
            _activeModal = null;
        }
    }

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(QuickTestWizardViewModel.CurrentStep))
        {
            Dispatcher.InvokeAsync(AutoScrollToActiveStep, System.Windows.Threading.DispatcherPriority.Background);
        }
    }

    private void AutoScrollToActiveStep()
    {
        if (_viewModel == null || !IsLoaded) return;
        
        // Find the visible test panel for the current step
        FrameworkElement? target = null;
        switch (_viewModel.CurrentStep)
        {
            case 4: target = FindName("DisplayTestPanel") as FrameworkElement; break;
            case 5: target = FindName("KeyboardTestPanel") as FrameworkElement; break;
            case 6: target = FindName("TouchpadTestPanel") as FrameworkElement; break;
            case 7: target = FindName("SpeakerTestPanel") as FrameworkElement; break;
            case 8: target = FindName("MicrophoneTestPanel") as FrameworkElement; break;
            case 9: target = FindName("CameraTestPanel") as FrameworkElement; break;
            case 10: target = FindName("SummaryPanel") as FrameworkElement; break;
        }

        if (target != null && target.IsVisible)
        {
            var scrollViewer = FindName("WizardScrollViewer") as ScrollViewer;
            if (scrollViewer != null && scrollViewer.IsLoaded && scrollViewer.IsAncestorOf(target))
            {
                var transform = target.TransformToAncestor(scrollViewer);
                var offset = transform.Transform(new Point(0, 0));
                scrollViewer.ScrollToVerticalOffset(scrollViewer.VerticalOffset + offset.Y - 20); // 20px padding
            }
        }
    }

    private void OnTimelineGridSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (sender is System.Windows.Controls.Primitives.UniformGrid grid)
        {
            grid.Columns = e.NewSize.Width < 900 ? 5 : 10;
        }
    }
    
    private async void OnViewLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            // Chỉ auto-start 1 lần
            this.Loaded -= OnViewLoaded;
            
            if (DataContext is QuickTestWizardViewModel vm)
            {
                await vm.AutoStartAsync();
            }
        }
        catch (Exception ex)
        {
            // Prevent crash on auto-start failure
            Serilog.Log.Warning(ex, "[QuickTest] Auto-start failed");
        }
    }

    private void OnKeyboardTestKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is QuickTestWizardViewModel vm && vm.WaitingForKeyboardTest)
        {
            var actualKey = e.Key == Key.System ? e.SystemKey : e.Key;

            // Count unique keys only once
            if (!_pressedKeys.Contains(actualKey))
            {
                _pressedKeys.Add(actualKey);
                vm.KeysTestedCount++;
            }

            // Feed to ViewModel for live N-key/response/FnLock metrics
            int vkCode = KeyInterop.VirtualKeyFromKey(actualKey);
            vm.OnKeyPressedInQuickTest(vkCode);

            e.Handled = true;
        }
    }

    private void OnKeyboardTestKeyUp(object sender, KeyEventArgs e)
    {
        if (DataContext is QuickTestWizardViewModel vm && vm.WaitingForKeyboardTest)
        {
            var actualKey = e.Key == Key.System ? e.SystemKey : e.Key;
            int vkCode = KeyInterop.VirtualKeyFromKey(actualKey);
            vm.OnKeyReleasedInQuickTest(vkCode);
            e.Handled = true;
        }
    }


    private void OnQuickColorTestClick(object sender, RoutedEventArgs e)
    {
        var window = new FullScreenTestWindow(deadPixelMode: false)
        {
            Owner = Window.GetWindow(this)
        };
        _activeModal = window;
        try
        {
            window.ShowDialog();
        }
        finally
        {
            _activeModal = null;
        }

        if (DataContext is QuickTestWizardViewModel vm)
        {
            switch (window.Result)
            {
                case FullScreenTestWindow.DisplayTestResult.Passed:
                    vm.ConfirmDisplayOkCommand.Execute(null);
                    break;
                case FullScreenTestWindow.DisplayTestResult.Failed:
                    vm.ConfirmDisplayBadCommand.Execute(null);
                    break;
                case FullScreenTestWindow.DisplayTestResult.Skipped:
                    vm.SkipDisplayTestCommand.Execute(null);
                    break;
            }
        }
    }

    private void OnQuickDeadPixelTestClick(object sender, RoutedEventArgs e)
    {
        var window = new FullScreenTestWindow(deadPixelMode: true)
        {
            Owner = Window.GetWindow(this)
        };
        _activeModal = window;
        try { window.ShowDialog(); }
        finally { _activeModal = null; }
    }
    
    private void OnQuickGradientTestClick(object sender, RoutedEventArgs e)
    {
        var window = new FullScreenTestWindow(testMode: DisplayTestMode.Gradient)
        {
            Owner = Window.GetWindow(this)
        };
        _activeModal = window;
        try { window.ShowDialog(); }
        finally { _activeModal = null; }
    }
    
    private void OnQuickPatternTestClick(object sender, RoutedEventArgs e)
    {
        var window = new FullScreenTestWindow(testMode: DisplayTestMode.Pattern)
        {
            Owner = Window.GetWindow(this)
        };
        _activeModal = window;
        try { window.ShowDialog(); }
        finally { _activeModal = null; }
    }

    private async void OnPlayLeftSpeaker(object sender, RoutedEventArgs e)
    {
        if (_speakerService == null) return;
        try { await _speakerService.PlayTestToneAsync(AudioChannel.Left, 2000); } 
        catch (Exception ex) { Serilog.Log.Warning(ex, "[QuickTest] Left speaker test error"); }
    }

    private async void OnPlayRightSpeaker(object sender, RoutedEventArgs e)
    {
        if (_speakerService == null) return;
        try { await _speakerService.PlayTestToneAsync(AudioChannel.Right, 2000); } 
        catch (Exception ex) { Serilog.Log.Warning(ex, "[QuickTest] Right speaker test error"); }
    }

    private async void OnPlayBothSpeakers(object sender, RoutedEventArgs e)
    {
        if (_speakerService == null) return;
        try { await _speakerService.PlayTestToneAsync(AudioChannel.Both, 2000); } 
        catch (Exception ex) { Serilog.Log.Warning(ex, "[QuickTest] Both speakers test error"); }
    }
    
    private void OnOpenKeyboardTest(object sender, RoutedEventArgs e)
    {
        if (DataContext is QuickTestWizardViewModel vm)
        {
            var keyboardView = new KeyboardTestView();
            var keyboardViewModel = App.Services?.GetService<KeyboardTestViewModel>();
            if (keyboardViewModel != null)
            {
                keyboardView.DataContext = keyboardViewModel;
            }

            try
            {
                ShowTestModal(L("quickTest.modal.keyboard"), keyboardView, 1200, 700, 
                    vm.ConfirmKeyboardOkCommand, vm.ConfirmKeyboardBadCommand, vm.SkipKeyboardTestCommand);
            }
            finally
            {
                if (keyboardViewModel?.IsTesting == true)
                    keyboardViewModel.StopTestCommand.Execute(null);
            }
        }
    }
    
    private void OnOpenTouchpadTest(object sender, RoutedEventArgs e)
    {
        if (DataContext is QuickTestWizardViewModel vm)
        {
            var touchpadView = new TouchpadTestView();
            var touchpadViewModel = App.Services?.GetService<TouchpadTestViewModel>();
            if (touchpadViewModel != null)
            {
                touchpadView.DataContext = touchpadViewModel;
            }
            
            ShowTestModal(L("quickTest.modal.touchpad"), touchpadView, 1000, 700,
                vm.ConfirmTouchpadOkCommand, vm.ConfirmTouchpadBadCommand, vm.SkipTouchpadTestCommand);
        }
    }
    
    private void OnOpenSpeakerTest(object sender, RoutedEventArgs e)
    {
        if (DataContext is QuickTestWizardViewModel vm)
        {
            var speakerView = new SpeakerTestView();
            var speakerViewModel = App.Services?.GetService<SpeakerTestViewModel>();
            if (speakerViewModel != null)
            {
                speakerView.DataContext = speakerViewModel;
            }

            try
            {
                ShowTestModal(L("quickTest.modal.speaker"), speakerView, 800, 600,
                    vm.ConfirmSpeakerOkCommand, vm.ConfirmSpeakerBadCommand, vm.SkipSpeakerTestCommand);
            }
            finally
            {
                speakerViewModel?.StopCommand.Execute(null);
                _speakerService?.Stop();
            }
        }
    }
    
    private void OnOpenCameraTest(object sender, RoutedEventArgs e)
    {
        if (DataContext is QuickTestWizardViewModel vm)
        {
            // Tạo CameraTestView với ViewModel đã được inject từ DI container
            // để đảm bảo camera service hoạt động đúng
            var cameraView = new CameraTestView();
            var cameraViewModel = App.Services?.GetService<CameraTestViewModel>();
            if (cameraViewModel != null)
            {
                cameraView.DataContext = cameraViewModel;
            }

            try
            {
                ShowTestModal(L("quickTest.modal.camera"), cameraView, 1000, 700,
                    vm.ConfirmCameraOkCommand, vm.ConfirmCameraBadCommand, vm.SkipCameraTestCommand);
            }
            finally
            {
                // Cleanup camera preview without tearing down singleton event subscriptions
                if (cameraViewModel?.StopCameraCommand.CanExecute(null) == true)
                    cameraViewModel.StopCameraCommand.Execute(null);
            }
        }
    }

    private void ShowTestModal(string title, object content, double width, double height, ICommand passCmd, ICommand failCmd, ICommand skipCmd)
    {
        var workArea = SystemParameters.WorkArea;
        var window = new Window
        {
            Title = title,
            Left = workArea.Left,
            Top = workArea.Top,
            Width = workArea.Width,
            Height = workArea.Height,
            MaxWidth = workArea.Width,
            MaxHeight = workArea.Height,
            WindowState = WindowState.Normal,
            WindowStartupLocation = WindowStartupLocation.Manual,
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.CanResize,
            Owner = Window.GetWindow(this)
        };
        window.SetResourceReference(Control.BackgroundProperty, "AppBackground");
        
        // Create main layout using DockPanel for robustness
        var rootDock = new DockPanel { LastChildFill = true };

        // 1. Title Bar
        var titleBar = new Border
        {
            BorderThickness = new Thickness(0, 0, 0, 1)
        };
        titleBar.SetResourceReference(Border.BackgroundProperty, "Surface");
        titleBar.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
        
        var titleGrid = new Grid();
        titleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        titleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Close Button

        // Title Text
        var titleText = new TextBlock
        {
            Text = title,
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI, Arial")
        };
        titleText.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
        Grid.SetColumn(titleText, 0);
        titleGrid.Children.Add(titleText);

        // Close Button (X)
        var closeIcon = new TextBlock
        {
            Text = "\uE8BB", // Segoe MDL2 'ChromeClose'
            FontFamily = new FontFamily("Segoe MDL2 Assets"),
            FontSize = 12,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        var closeLabel = Application.Current?.TryFindResource("Btn.Close") as string ?? "Close";
        var closeBtn = new Button
        {
            Width = 44,
            Height = 44,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Content = closeIcon,
            ToolTip = closeLabel,
            Cursor = Cursors.Hand
        };
        closeBtn.SetResourceReference(Control.ForegroundProperty, "TextMuted");
        System.Windows.Automation.AutomationProperties.SetName(closeBtn, closeLabel);
        System.Windows.Automation.AutomationProperties.SetAutomationId(closeBtn, "QuickTestModalCloseButton");
        closeBtn.Click += (s, e) => window.Close();
        
        // Simple hover for close button
        var closeStyle = new Style(typeof(Button));
        var closeTemplate = new ControlTemplate(typeof(Button));
        var closeBorder = new FrameworkElementFactory(typeof(Border));
        closeBorder.Name = "Border";
        closeBorder.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        var closeContent = new FrameworkElementFactory(typeof(ContentPresenter));
        closeContent.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        closeContent.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
        closeBorder.AppendChild(closeContent);
        closeTemplate.VisualTree = closeBorder;
        
        var closeHoverBrush = Application.Current?.TryFindResource("CloseHover") as Brush ?? new SolidColorBrush(Color.FromRgb(0xE8, 0x11, 0x23));
        var closeHoverFg = Application.Current?.TryFindResource("TextOnAccent") as Brush ?? new SolidColorBrush(Color.FromRgb(255, 255, 255));
        var closeTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        closeTrigger.Setters.Add(new Setter(Border.BackgroundProperty, closeHoverBrush, "Border"));
        closeTrigger.Setters.Add(new Setter(Control.ForegroundProperty, closeHoverFg));
        
        closeTemplate.Triggers.Add(closeTrigger);
        closeStyle.Setters.Add(new Setter(Button.TemplateProperty, closeTemplate));
        closeBtn.Style = closeStyle;

        Grid.SetColumn(closeBtn, 1);
        titleGrid.Children.Add(closeBtn);

        titleBar.Child = titleGrid;
        DockPanel.SetDock(titleBar, Dock.Top);
        rootDock.Children.Add(titleBar);

        // 3. Action Bar
        var actionBar = new Border
        {
            Padding = new Thickness(24, 16, 24, 16),
            BorderThickness = new Thickness(0, 1, 0, 0)
        };
        actionBar.SetResourceReference(Border.BackgroundProperty, "CardBackground");
        actionBar.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
        DockPanel.SetDock(actionBar, Dock.Bottom);

        var actionPanel = new WrapPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };

        var choice = TestResult.Pending;

        var btnPass = CreateModalButton(L("quickTest.modal.passed"), "SuccessButton", "QuickTestModalPassButton");
        btnPass.Click += (s, e) => { 
            choice = TestResult.Pass;
            window.DialogResult = true; 
        };
        btnPass.Margin = new Thickness(10, 6, 10, 6);

        var btnFail = CreateModalButton(L("quickTest.modal.failed"), "DangerButton", "QuickTestModalFailButton");
        btnFail.Click += (s, e) => { 
            choice = TestResult.Fail;
            window.DialogResult = true; 
        };
        btnFail.Margin = new Thickness(10, 6, 10, 6);

        var btnSkip = CreateModalButton(L("quickTest.modal.skip"), "SecondaryButton", "QuickTestModalSkipButton");
        btnSkip.Click += (s, e) => { 
            choice = TestResult.Skip;
            window.DialogResult = true; 
        };
        btnSkip.Margin = new Thickness(10, 6, 10, 6);

        actionPanel.Children.Add(btnPass);
        actionPanel.Children.Add(btnFail);
        actionPanel.Children.Add(btnSkip);
        actionBar.Child = actionPanel;
        
        rootDock.Children.Add(actionBar);

        // 2. Content (Last item fills the space)
        if (content is UIElement element)
        {
            rootDock.Children.Add(element);
        }

        window.Content = rootDock;
        
        _activeModal = window;
        window.Loaded += (s, ev) => { 
            window.Activate(); 
            window.Focus();
            if (content is Control c) c.Focus();
        };
        try
        {
            window.ShowDialog();
        }
        finally
        {
            _activeModal = null;
        }

        // Execute command AFTER window is closed to ensure UI responsiveness
        switch(choice)
        {
            case TestResult.Pass: passCmd?.Execute(null); break;
            case TestResult.Fail: failCmd?.Execute(null); break;
            case TestResult.Skip: skipCmd?.Execute(null); break;
        }
    }

    private Button CreateModalButton(string text, string styleKey, string automationId)
    {
        var btn = new Button
        {
            Content = text,
            Style = TryFindResource(styleKey) as Style ?? Application.Current?.TryFindResource(styleKey) as Style,
            MinWidth = 160,
            MinHeight = 48,
            Padding = new Thickness(36, 16, 36, 16),
            FontSize = 15,
            Cursor = Cursors.Hand
        };
        System.Windows.Automation.AutomationProperties.SetName(btn, text);
        System.Windows.Automation.AutomationProperties.SetAutomationId(btn, automationId);
        return btn;
    }
}
