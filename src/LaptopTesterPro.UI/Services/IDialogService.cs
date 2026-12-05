using System.Windows;

namespace LaptopTesterPro.UI.Services;

/// <summary>
/// Abstraction for showing dialogs from ViewModels without coupling to View layer.
/// </summary>
public interface IDialogService
{
    /// <summary>
    /// Show info dialog for standard messages.
    /// </summary>
    void ShowInfoDialog(string title, string message, MessageBoxImage icon = MessageBoxImage.Information);

    /// <summary>
    /// Show a save file dialog. Returns the selected path, or null if cancelled.
    /// </summary>
    string? ShowSaveFileDialog(string title, string defaultFileName, string filter, string defaultExt);

    /// <summary>
    /// Open a URL in the default browser.
    /// </summary>
    void OpenUrl(string url);

    /// <summary>
    /// Show a Yes/No confirmation dialog. Returns true if user clicked Yes.
    /// </summary>
    bool ShowConfirmDialog(string title, string message);
}
