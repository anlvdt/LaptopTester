using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace LaptopTesterPro.UI.Controls;

public partial class DarkDatePicker : UserControl
{
    public static readonly DependencyProperty SelectedDateProperty =
        DependencyProperty.Register(nameof(SelectedDate), typeof(DateTime?), typeof(DarkDatePicker),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSelectedDateChanged));

    public DateTime? SelectedDate
    {
        get => (DateTime?)GetValue(SelectedDateProperty);
        set => SetValue(SelectedDateProperty, value);
    }

    private DateTime _displayMonth;

    private static CultureInfo ActiveCulture => CultureInfo.CurrentUICulture;

    public DarkDatePicker()
    {
        InitializeComponent();
        _displayMonth = DateTime.Today;
        UpdateDateText();
    }

    private static void OnSelectedDateChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is DarkDatePicker picker)
        {
            picker.UpdateDateText();
            if (e.NewValue is DateTime date)
                picker._displayMonth = date;
            picker.BuildCalendar();
        }
    }

    private void UpdateDateText()
    {
        if (SelectedDate.HasValue)
        {
            DateText.Text = SelectedDate.Value.ToString("d", ActiveCulture);
            DateText.Foreground = FindBrush("TextPrimary", Brushes.Black);
        }
        else
        {
            DateText.SetResourceReference(TextBlock.TextProperty, "DatePicker.SelectDate");
            DateText.Foreground = FindBrush("TextSecondary", Brushes.Gray);
        }
    }

    private void MainBorder_Click(object sender, MouseButtonEventArgs e)
    {
        if (!CalendarPopup.IsOpen)
        {
            BuildCalendar();
            CalendarPopup.IsOpen = true;
        }
        else
        {
            CalendarPopup.IsOpen = false;
        }
    }

    private void CalendarButton_Click(object sender, RoutedEventArgs e)
    {
        BuildCalendar();
        CalendarPopup.IsOpen = !CalendarPopup.IsOpen;
    }

    private void PrevMonth_Click(object sender, RoutedEventArgs e)
    {
        _displayMonth = _displayMonth.AddMonths(-1);
        BuildCalendar();
    }

    private void NextMonth_Click(object sender, RoutedEventArgs e)
    {
        _displayMonth = _displayMonth.AddMonths(1);
        BuildCalendar();
    }

    private void BuildCalendar()
    {
        MonthYearText.Text = _displayMonth.ToString("MMMM yyyy", ActiveCulture);
        DaysGrid.Children.Clear();
        var dayStyle = CreateFlatDayButtonStyle();

        var firstDay = new DateTime(_displayMonth.Year, _displayMonth.Month, 1);
        var daysInMonth = DateTime.DaysInMonth(_displayMonth.Year, _displayMonth.Month);
        var startDayOfWeek = (int)firstDay.DayOfWeek;

        // Previous month days
        var prevMonth = _displayMonth.AddMonths(-1);
        var daysInPrevMonth = DateTime.DaysInMonth(prevMonth.Year, prevMonth.Month);
        for (int i = startDayOfWeek - 1; i >= 0; i--)
        {
            var day = daysInPrevMonth - i;
            var date = new DateTime(prevMonth.Year, prevMonth.Month, day);
            DaysGrid.Children.Add(CreateDayButton(day, date, isCurrentMonth: false, dayStyle));
        }

        // Current month days
        for (int day = 1; day <= daysInMonth; day++)
        {
            var date = new DateTime(_displayMonth.Year, _displayMonth.Month, day);
            DaysGrid.Children.Add(CreateDayButton(day, date, isCurrentMonth: true, dayStyle));
        }

        // Next month days
        var nextMonth = _displayMonth.AddMonths(1);
        var remaining = 42 - DaysGrid.Children.Count;
        for (int day = 1; day <= remaining; day++)
        {
            var date = new DateTime(nextMonth.Year, nextMonth.Month, day);
            DaysGrid.Children.Add(CreateDayButton(day, date, isCurrentMonth: false, dayStyle));
        }
    }

    private static Style CreateFlatDayButtonStyle()
    {
        var style = new Style(typeof(Button));
        var template = new ControlTemplate(typeof(Button));
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(BackgroundProperty));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        presenter.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        border.AppendChild(presenter);
        template.VisualTree = border;
        style.Setters.Add(new Setter(TemplateProperty, template));
        return style;
    }

    private Button CreateDayButton(int day, DateTime date, bool isCurrentMonth, Style dayStyle)
    {
        var isToday = date.Date == DateTime.Today;
        var isSelected = SelectedDate.HasValue && date.Date == SelectedDate.Value.Date;

        var btn = new Button
        {
            Content = day.ToString(),
            Width = 44,
            Height = 44,
            FontSize = 14,
            Cursor = Cursors.Hand,
            BorderThickness = new Thickness(0),
            Style = dayStyle,
            Tag = date
        };
        System.Windows.Automation.AutomationProperties.SetName(
            btn,
            date.ToString("D", ActiveCulture));

        if (isSelected)
        {
            btn.Background = FindBrush("AccentSubtle", Brushes.Transparent);
            btn.Foreground = FindBrush("AccentLight", Brushes.Green);
            btn.FontWeight = FontWeights.SemiBold;
        }
        else if (isToday)
        {
            btn.Background = FindBrush("Accent", Brushes.Green);
            btn.Foreground = FindBrush("TextOnAccent", Brushes.White);
            btn.FontWeight = FontWeights.Bold;
        }
        else if (isCurrentMonth)
        {
            btn.Background = Brushes.Transparent;
            btn.Foreground = FindBrush("TextPrimary", Brushes.Black);
        }
        else
        {
            btn.Background = Brushes.Transparent;
            btn.Foreground = FindBrush("TextMuted", Brushes.Gray);
        }

        btn.MouseEnter += (_, _) =>
        {
            if (!isSelected && !isToday)
                btn.Background = FindBrush("SurfaceHover", Brushes.LightGray);
        };
        btn.MouseLeave += (_, _) =>
        {
            if (!isSelected && !isToday)
                btn.Background = Brushes.Transparent;
        };

        btn.Click += DayButton_Click;
        return btn;
    }

    private Brush FindBrush(string key, Brush fallback) =>
        TryFindResource(key) as Brush ?? fallback;

    private void DayButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is DateTime date)
        {
            SelectedDate = date;
            CalendarPopup.IsOpen = false;
        }
    }
}
