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
        var dialog = new CustomDialog();
        var resolvedOwner = owner ?? Application.Current?.MainWindow;
        if (resolvedOwner is { IsLoaded: true })
            dialog.Owner = resolvedOwner;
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

        switch (type)
        {
            case DialogType.Success:
                IconBorder.Background = ThemeBrush("SuccessSubtle", Brushes.DarkGreen);
                IconText.Text = "\uE73E";
                IconText.Foreground = ThemeBrush("Success", Brushes.LimeGreen);
                break;
            case DialogType.Warning:
                IconBorder.Background = ThemeBrush("WarningSubtle", Brushes.SaddleBrown);
                IconText.Text = "\uE7BA";
                IconText.Foreground = ThemeBrush("Warning", Brushes.Orange);
                break;
            case DialogType.Error:
                IconBorder.Background = ThemeBrush("ErrorSubtle", Brushes.DarkRed);
                IconText.Text = "\uE711";
                IconText.Foreground = ThemeBrush("ErrorOnSubtle", Brushes.LightCoral);
                PrimaryButton.Background = ThemeBrush("ErrorAction", Brushes.Firebrick);
                PrimaryButton.Foreground = ThemeBrush("TextOnAccent", Brushes.White);
                break;
            case DialogType.Confirm:
                IconBorder.Background = ThemeBrush("AccentSubtle", Brushes.DarkGreen);
                IconText.Text = "\uE897";
                IconText.Foreground = ThemeBrush("AccentLight", Brushes.LimeGreen);
                SecondaryButton.Visibility = Visibility.Visible;
                break;
            default: // Info
                IconBorder.Background = ThemeBrush("InfoSubtle", Brushes.MidnightBlue);
                IconText.Text = "\uE946";
                IconText.Foreground = ThemeBrush("InfoLight", Brushes.LightSkyBlue);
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
