using System.Windows;
using System.Windows.Media;

namespace LaptopTesterPro.UI.Views;

public enum DialogType { Info, Success, Warning, Error, Confirm }

public partial class CustomDialog : Window
{
    public bool Result { get; private set; }

    public CustomDialog()
    {
        InitializeComponent();
    }

    public static bool Show(string title, string message, DialogType type = DialogType.Info, Window? owner = null)
    {
        var dialog = new CustomDialog { Owner = owner ?? Application.Current.MainWindow };
        dialog.SetupDialog(title, message, type);
        dialog.ShowDialog();
        return dialog.Result;
    }

    public static bool Confirm(string title, string message, Window? owner = null)
    {
        return Show(title, message, DialogType.Confirm, owner);
    }

    private void SetupDialog(string title, string message, DialogType type)
    {
        TitleText.Text = title;
        MessageText.Text = message;

        var onAccent = ThemeBrush("TextOnAccent", Brushes.White);
        switch (type)
        {
            case DialogType.Success:
                IconBorder.Background = ThemeBrush("Success", Brushes.LimeGreen);
                IconText.Text = "\uE73E";
                IconText.Foreground = onAccent;
                break;
            case DialogType.Warning:
                IconBorder.Background = ThemeBrush("Warning", Brushes.Orange);
                IconText.Text = "\uE7BA";
                IconText.Foreground = onAccent;
                break;
            case DialogType.Error:
                IconBorder.Background = ThemeBrush("Error", Brushes.IndianRed);
                IconText.Text = "\uE711";
                IconText.Foreground = onAccent;
                PrimaryButton.Background = ThemeBrush("Error", Brushes.IndianRed);
                break;
            case DialogType.Confirm:
                IconBorder.Background = ThemeBrush("Accent", Brushes.LimeGreen);
                IconText.Text = "\uE897";
                IconText.Foreground = onAccent;
                SecondaryButton.Visibility = Visibility.Visible;
                break;
            default: // Info
                IconBorder.Background = ThemeBrush("Info", Brushes.DodgerBlue);
                IconText.Text = "\uE946";
                IconText.Foreground = onAccent;
                break;
        }
    }

    private static Brush ThemeBrush(string key, Brush fallback)
    {
        return Application.Current?.TryFindResource(key) as Brush ?? fallback;
    }

    private void PrimaryButton_Click(object sender, RoutedEventArgs e)
    {
        Result = true;
        Close();
    }

    private void SecondaryButton_Click(object sender, RoutedEventArgs e)
    {
        Result = false;
        Close();
    }
}
