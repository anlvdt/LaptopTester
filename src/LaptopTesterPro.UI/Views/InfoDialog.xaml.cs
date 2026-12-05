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

    private void SetIcon(MessageBoxImage icon)
    {
        switch (icon)
        {
            case MessageBoxImage.Error: // Also Hand, Stop
                IconText.Text = "\uE783"; // ErrorBadge
                IconText.Foreground = (Brush)FindResource("Error");
                break;
            case MessageBoxImage.Question:
                IconText.Text = "\uE9CE"; // Unknown
                IconText.Foreground = (Brush)FindResource("Accent");
                break;
            case MessageBoxImage.Warning: // Also Exclamation
                IconText.Text = "\uE7BA"; // Warning
                IconText.Foreground = (Brush)FindResource("Warning");
                break;
            case MessageBoxImage.Information: // Also Asterisk
            default:
                IconText.Text = "\uE946"; // Info
                IconText.Foreground = (Brush)FindResource("Info");
                break;
        }
    }

    private void SetButtons(MessageBoxButton buttons)
    {
        switch (buttons)
        {
            case MessageBoxButton.OK:
                CancelButton.Visibility = Visibility.Collapsed;
                OkButton.Content = "OK";
                break;
            case MessageBoxButton.OKCancel:
                CancelButton.Visibility = Visibility.Visible;
                CancelButton.Content = "Cancel";
                OkButton.Content = "OK";
                break;
            case MessageBoxButton.YesNo:
                CancelButton.Visibility = Visibility.Visible;
                CancelButton.Content = "No";
                OkButton.Content = "Yes";
                break;
            case MessageBoxButton.YesNoCancel:
                CancelButton.Visibility = Visibility.Visible;
                CancelButton.Content = "No";
                OkButton.Content = "Yes";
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
        if (owner != null) dialog.Owner = owner;
        return dialog.ShowDialog();
    }
}
