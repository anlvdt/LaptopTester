using System.Diagnostics;
using System.Windows;

namespace LaptopTesterPro.UI.Services;

/// <summary>
/// UI dialog service implementation using WPF dialogs.
/// </summary>
public class DialogService : IDialogService
{
    public void ShowInfoDialog(string title, string message, MessageBoxImage icon = MessageBoxImage.Information)
    {
        Application.Current?.Dispatcher.Invoke(() =>
        {
            var owner = Application.Current.MainWindow;
            Views.InfoDialog.ShowDialog(title, message, icon, owner);
        });
    }

    public string? ShowSaveFileDialog(string title, string defaultFileName, string filter, string defaultExt)
    {
        string? result = null;
        Application.Current?.Dispatcher.Invoke(() =>
        {
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Title = title,
                FileName = defaultFileName,
                Filter = filter,
                DefaultExt = defaultExt
            };
            if (dlg.ShowDialog() == true)
                result = dlg.FileName;
        });
        return result;
    }

    public void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            });
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[DialogService] OpenUrl failed: {ex.Message}"); }
    }

    public bool ShowConfirmDialog(string title, string message)
    {
        bool result = false;
        Application.Current?.Dispatcher.Invoke(() =>
        {
            var owner = Application.Current.MainWindow;
            result = Views.ConfirmDialog.ShowConfirm(title, message, owner: owner);
        });
        return result;
    }
}
