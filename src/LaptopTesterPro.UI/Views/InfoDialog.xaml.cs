using System.Windows;
using System.Windows.Media;

namespace LaptopTesterPro.UI.Views;

public partial class InfoDialog : Window
{
    public InfoDialog()
    {
        InitializeComponent();
    }

    public InfoDialog(string title, string message, MessageBoxImage icon = MessageBoxImage.Information, MessageBoxButton buttons = MessageBoxButton.OK) : this()
    {
        TitleText.Text = title;
        MessageText.Text = message;
        SetIcon(icon);
        SetButtons(buttons);
    }

    private Brush ResolveBrush(string key, Brush fallback) =>
        TryFindResource(key) as Brush
        ?? Application.Current?.TryFindResource(key) as Brush
        ?? fallback;

    private string ResolveLabel(string key, string fallback) =>
        TryFindResource(key) as string
        ?? Application.Current?.TryFindResource(key) as string
        ?? fallback;

    private void SetIcon(MessageBoxImage icon)
    {
        switch (icon)
        {
            case MessageBoxImage.Error: // Also Hand, Stop
                IconText.Text = "\uE783"; // ErrorBadge
                IconText.Foreground = ResolveBrush("Error", Brushes.Red);
                break;
            case MessageBoxImage.Question:
                IconText.Text = "\uE9CE"; // Unknown
                IconText.Foreground = ResolveBrush("Accent", Brushes.Green);
                break;
            case MessageBoxImage.Warning: // Also Exclamation
                IconText.Text = "\uE7BA"; // Warning
                IconText.Foreground = ResolveBrush("Warning", Brushes.Orange);
                break;
            case MessageBoxImage.Information: // Also Asterisk
            default:
                IconText.Text = "\uE946"; // Info
                IconText.Foreground = ResolveBrush("Info", Brushes.DodgerBlue);
                break;
        }
    }

    private void SetButtons(MessageBoxButton buttons)
    {
        var okText = ResolveLabel("Common.Ok", "OK");
        var cancelText = ResolveLabel("Export.Cancel", "Cancel");
        var yesText = ResolveLabel("Confirm.Yes", "Yes");
        var noText = ResolveLabel("Confirm.No", "No");

        switch (buttons)
        {
            case MessageBoxButton.OK:
                CancelButton.Visibility = Visibility.Collapsed;
                OkButton.Content = okText;
                System.Windows.Automation.AutomationProperties.SetName(OkButton, okText);
                break;
            case MessageBoxButton.OKCancel:
                CancelButton.Visibility = Visibility.Visible;
                CancelButton.Content = cancelText;
                OkButton.Content = okText;
                System.Windows.Automation.AutomationProperties.SetName(CancelButton, cancelText);
                System.Windows.Automation.AutomationProperties.SetName(OkButton, okText);
                break;
            case MessageBoxButton.YesNo:
            case MessageBoxButton.YesNoCancel:
                CancelButton.Visibility = Visibility.Visible;
                CancelButton.Content = noText;
                OkButton.Content = yesText;
                System.Windows.Automation.AutomationProperties.SetName(CancelButton, noText);
                System.Windows.Automation.AutomationProperties.SetName(OkButton, yesText);
                break;
        }
    }

    private void OkButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        // Treat close button as Cancel/No/None
        DialogResult = false;
        Close();
    }

    public static bool? ShowDialog(string title, string message, MessageBoxImage icon = MessageBoxImage.Information, Window? owner = null, MessageBoxButton buttons = MessageBoxButton.OK)
    {
        var dialog = new InfoDialog(title, message, icon, buttons);
        var resolvedOwner = owner ?? Application.Current?.MainWindow;
        if (resolvedOwner is { IsLoaded: true })
            dialog.Owner = resolvedOwner;
        return dialog.ShowDialog();
    }
}
