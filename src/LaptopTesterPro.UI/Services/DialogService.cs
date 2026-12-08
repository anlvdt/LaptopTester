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
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null || dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished)
            return;

        void Show()
        {
            var mainWindow = Application.Current?.MainWindow;
            var owner = mainWindow is { IsLoaded: true } ? mainWindow : null;
            Views.InfoDialog.ShowDialog(title, message, icon, owner);
        }

        if (dispatcher.CheckAccess()) Show();
        else dispatcher.Invoke(Show);
    }

    public string? ShowSaveFileDialog(string title, string defaultFileName, string filter, string defaultExt)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null || dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished)
            return null;

        string? result = null;
        void Show()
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
        }

        if (dispatcher.CheckAccess()) Show();
        else dispatcher.Invoke(Show);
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
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null || dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished)
            return false;

        bool result = false;
        void Show()
        {
            var mainWindow = Application.Current?.MainWindow;
            var owner = mainWindow is { IsLoaded: true } ? mainWindow : null;
            result = Views.ConfirmDialog.ShowConfirm(title, message, owner: owner);
        }

        if (dispatcher.CheckAccess()) Show();
        else dispatcher.Invoke(Show);
        return result;
    }
}
