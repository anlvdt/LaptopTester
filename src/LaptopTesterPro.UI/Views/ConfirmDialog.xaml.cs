using LaptopTesterPro.Core.Services;
using Microsoft.Extensions.DependencyInjection;
using System.Windows;

namespace LaptopTesterPro.UI.Views;

public partial class ConfirmDialog : Window
{
    private static ILocalizationService? GetLocalization() =>
        App.Services?.GetService<ILocalizationService>();

    public bool Confirmed { get; private set; }

    public ConfirmDialog()
    {
        InitializeComponent();
    }

    public ConfirmDialog(string title, string message, string? yesText = null, string? noText = null) : this()
    {
        var l = GetLocalization();
        var yesLabel = yesText ?? l?.Get("dialog.yes") ?? "Yes";
        var noLabel = noText ?? l?.Get("dialog.no") ?? "No";
        TitleText.Text = title;
        MessageText.Text = message;
        YesButton.Content = yesLabel;
        NoButton.Content = noLabel;
        System.Windows.Automation.AutomationProperties.SetName(YesButton, yesLabel);
        System.Windows.Automation.AutomationProperties.SetName(NoButton, noLabel);
    }

    private void YesButton_Click(object sender, RoutedEventArgs e)
    {
        Confirmed = true;
        DialogResult = true;
        Close();
    }

    private void NoButton_Click(object sender, RoutedEventArgs e)
    {
        Confirmed = false;
        DialogResult = false;
        Close();
    }

    /// <summary>
    /// Show confirm dialog and return true if user clicked Yes
    /// </summary>
    public static bool ShowConfirm(string title, string message, string? yesText = null, string? noText = null, Window? owner = null)
    {
        var dialog = new ConfirmDialog(title, message, yesText, noText);
        var resolvedOwner = owner ?? Application.Current?.MainWindow;
        if (resolvedOwner is { IsLoaded: true })
            dialog.Owner = resolvedOwner;
        dialog.ShowDialog();
        return dialog.Confirmed;
    }
}
