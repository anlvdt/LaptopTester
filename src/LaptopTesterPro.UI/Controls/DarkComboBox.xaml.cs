using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace LaptopTesterPro.UI.Controls;

public partial class DarkComboBox : UserControl
{
    public static readonly DependencyProperty SelectedValueProperty =
        DependencyProperty.Register(nameof(SelectedValue), typeof(string), typeof(DarkComboBox),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSelectedValueChanged));

    public static readonly DependencyProperty ItemsProperty =
        DependencyProperty.Register(nameof(Items), typeof(ObservableCollection<string>), typeof(DarkComboBox),
            new PropertyMetadata(null, OnItemsChanged));

    public static readonly DependencyProperty PlaceholderProperty =
        DependencyProperty.Register(nameof(Placeholder), typeof(string), typeof(DarkComboBox),
            new PropertyMetadata(string.Empty, OnPlaceholderChanged));

    private ObservableCollection<string> _items = new();

    public string? SelectedValue
    {
        get => (string?)GetValue(SelectedValueProperty);
        set => SetValue(SelectedValueProperty, value);
    }

    public ObservableCollection<string> Items
    {
        get => (ObservableCollection<string>?)GetValue(ItemsProperty) ?? _items;
        set => SetValue(ItemsProperty, value);
    }

    public string Placeholder
    {
        get => (string)GetValue(PlaceholderProperty);
        set => SetValue(PlaceholderProperty, value);
    }

    public DarkComboBox()
    {
        InitializeComponent();
        Loaded += DarkComboBox_Loaded;
    }

    private void DarkComboBox_Loaded(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(Placeholder))
        {
            Placeholder = TryFindResource("Common.Select") as string ?? "Select...";
        }
        UpdateSelectedText();
        BuildOptions();
    }

    private static void OnSelectedValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is DarkComboBox combo)
        {
            combo.UpdateSelectedText();
            combo.BuildOptions();
        }
    }

    private static void OnItemsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is DarkComboBox combo)
            combo.BuildOptions();
    }

    private static void OnPlaceholderChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is DarkComboBox combo)
            combo.UpdateSelectedText();
    }

    private void UpdateSelectedText()
    {
        if (string.IsNullOrEmpty(SelectedValue))
        {
            SelectedText.Text = Placeholder;
            SelectedText.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
        }
        else
        {
            SelectedText.Text = SelectedValue;
            SelectedText.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
        }
    }

    private void MainBorder_Click(object sender, MouseButtonEventArgs e) => OpenDropdown();

    private void MainBorder_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && OptionsPopup.IsOpen)
        {
            OptionsPopup.IsOpen = false;
            e.Handled = true;
            return;
        }

        if (e.Key is Key.Enter or Key.Space or Key.Down)
        {
            OpenDropdown();
            e.Handled = true;
        }
    }

    private void OpenDropdown()
    {
        BuildOptions();
        OptionsPopup.IsOpen = true;
        Dispatcher.BeginInvoke(() =>
        {
            var selected = OptionsPanel.Children.OfType<Button>()
                .FirstOrDefault(b => Equals(b.Tag, SelectedValue));
            (selected ?? OptionsPanel.Children.OfType<Button>().FirstOrDefault())?.Focus();
        }, System.Windows.Threading.DispatcherPriority.Input);
    }

    private void BuildOptions()
    {
        OptionsPanel.Children.Clear();
        var itemStyle = CreateFlatItemButtonStyle();

        foreach (var item in Items)
        {
            var isSelected = item == SelectedValue;
            var btn = new Button
            {
                Content = item,
                Tag = item,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(12, 10, 12, 10),
                MinHeight = 44,
                FontSize = 14,
                Cursor = Cursors.Hand,
                BorderThickness = new Thickness(0),
                Style = itemStyle
            };
            if (isSelected)
            {
                btn.SetResourceReference(BackgroundProperty, "AccentSubtle");
                btn.SetResourceReference(ForegroundProperty, "AccentLight");
            }
            else
            {
                btn.Background = Brushes.Transparent;
                btn.SetResourceReference(ForegroundProperty, "TextPrimary");
            }
            System.Windows.Automation.AutomationProperties.SetName(btn, item);

            btn.MouseEnter += (_, _) =>
            {
                if (!isSelected)
                    btn.SetResourceReference(BackgroundProperty, "SurfaceHover");
            };
            btn.MouseLeave += (_, _) =>
            {
                if (!isSelected)
                    btn.Background = Brushes.Transparent;
            };

            btn.Click += OptionButton_Click;
            btn.PreviewKeyDown += OptionButton_PreviewKeyDown;
            OptionsPanel.Children.Add(btn);
        }
    }

    private static Style CreateFlatItemButtonStyle()
    {
        var style = new Style(typeof(Button));
        var template = new ControlTemplate(typeof(Button));
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(BackgroundProperty));
        border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(PaddingProperty));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(HorizontalAlignmentProperty, new TemplateBindingExtension(HorizontalContentAlignmentProperty));
        presenter.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        border.AppendChild(presenter);
        template.VisualTree = border;
        style.Setters.Add(new Setter(TemplateProperty, template));
        return style;
    }

    private void OptionButton_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not Button activeButton) return;

        var buttons = OptionsPanel.Children.OfType<Button>().ToList();
        var index = buttons.IndexOf(activeButton);
        if (index < 0) return;

        if (e.Key == Key.Down)
        {
            buttons[(index + 1) % buttons.Count].Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.Up)
        {
            buttons[(index - 1 + buttons.Count) % buttons.Count].Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            OptionsPopup.IsOpen = false;
            MainBorder.Focus();
            e.Handled = true;
        }
    }

    private void OptionButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string value)
        {
            SelectedValue = value;
            OptionsPopup.IsOpen = false;
        }
    }
}
