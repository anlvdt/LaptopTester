using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using Serilog;

namespace LaptopTesterPro.UI.Views;

/// <summary>
/// Shows changelog and applies an update only after explicit user confirmation.
/// </summary>
public partial class UpdateDialog : Window
{
    private readonly VersionInfo _versionInfo;
    private readonly UpdateService _updateService;
    private readonly bool _forceUpdate;
    private CancellationTokenSource? _cts;
    private bool _updateInProgress;

    public UpdateDialog(VersionInfo versionInfo, bool forceUpdate = false)
    {
        InitializeComponent();
        _versionInfo = versionInfo;
        _forceUpdate = forceUpdate;
        _updateService = new UpdateService();

        // Always show current → new so users on an older build understand why the dialog appears
        var current = UpdateService.CurrentVersion;
        var target = versionInfo.Version;
        var datePart = string.IsNullOrWhiteSpace(versionInfo.ReleaseDate)
            ? ""
            : $" · {versionInfo.ReleaseDate}";
        VersionText.Text = string.Equals(current, target, StringComparison.OrdinalIgnoreCase)
            ? $"v{target}{datePart}"
            : $"v{current} → v{target}{datePart}";

        ChangelogList.ItemsSource = versionInfo.Changelog ?? Array.Empty<string>();

        MouseLeftButtonDown += (_, e) =>
        {
            if (e.ButtonState == System.Windows.Input.MouseButtonState.Pressed)
            {
                try { DragMove(); } catch { /* ignore */ }
            }
        };

        StatusText.Text = TryFindResource("Update.Recommend") as string
            ?? "Save your work before updating.";
        DownloadProgress.IsIndeterminate = false;
        DownloadProgress.Visibility = Visibility.Collapsed;
        UpdateBtn.Visibility = Visibility.Visible;
        LaterBtn.Visibility = _forceUpdate ? Visibility.Collapsed : Visibility.Visible;
        Closing += OnClosing;
    }

    /// <summary>
    /// WPF CornerRadius does not clip children — without Clip, header/footer solid fills
    /// paint square pixels over the four rounded corners.
    /// </summary>
    private void RootChrome_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (sender is not Border border) return;
        const double radius = 16;
        border.Clip = new RectangleGeometry(
            new Rect(0, 0, border.ActualWidth, border.ActualHeight),
            radius, radius);
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        // Block close while download/apply is running (especially force update)
        if (_updateInProgress)
        {
            e.Cancel = true;
            return;
        }

        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
    }

    private async Task StartAutoUpdateAsync()
    {
        _updateInProgress = true;
        UpdateBtn.Visibility = Visibility.Collapsed;
        LaterBtn.Visibility = Visibility.Collapsed;
        DownloadProgress.Visibility = Visibility.Visible;
        RetryBtn.Visibility = Visibility.Collapsed;
        ManualBtn.Visibility = Visibility.Collapsed;
        DownloadProgress.IsIndeterminate = true;
        DownloadProgress.Value = 0;
        ProgressPercentText.Text = "";
        StatusText.Text = TryFindResource("Update.Downloading") as string ?? "Downloading update…";

        _cts?.Cancel();
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        var progress = new Progress<double>(p =>
        {
            if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;
            _ = Dispatcher.BeginInvoke(() =>
            {
                if (p < 0)
                {
                    DownloadProgress.IsIndeterminate = true;
                    ProgressPercentText.Text = "";
                }
                else
                {
                    DownloadProgress.IsIndeterminate = false;
                    DownloadProgress.Value = p;
                    ProgressPercentText.Text = $"{p:0}%";
                }
            });
        });

        try
        {
            var result = await _updateService.DownloadAndScheduleRestartAsync(
                _versionInfo.DownloadUrl,
                progress,
                _cts.Token,
                _versionInfo.Sha256Url);

            if (result.Success && result.RestartScheduled)
            {
                StatusText.Text = TryFindResource("Update.Restarting") as string
                    ?? "Installing and restarting…";
                DownloadProgress.IsIndeterminate = true;
                ProgressPercentText.Text = "";
                Log.Information("[Update] Apply script launched — shutting down for restart");

                // Free single-instance mutex BEFORE exit so the new exe is not blocked
                // (versioned process names + race on restart previously caused silent exit).
                App.ReleaseSingleInstanceMutex();

                // Allow detached apply host to spawn, then hard-exit so the exe file unlocks
                // (Shutdown alone can leave handles open for several seconds on single-file apps).
                _updateInProgress = false;
                await Task.Delay(1000);
                try
                {
                    Application.Current?.Shutdown(0);
                }
                catch { /* ignore */ }
                // Ensure process really dies so apply script can replace the running file
                Environment.Exit(0);
                return;
            }

            ShowFailure(result.ErrorMessage
                ?? (TryFindResource("Update.Failed") as string ?? "Update failed."));
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[Update] Auto-update failed");
            ShowFailure(ex.Message);
        }
    }

    private async void UpdateBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await StartAutoUpdateAsync();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[Update] Update button handler failed");
            ShowFailure(ex.Message);
        }
    }

    private void LaterBtn_Click(object sender, RoutedEventArgs e)
    {
        try { DialogResult = false; } catch (InvalidOperationException) { }
        Close();
    }

    private void ShowFailure(string message)
    {
        _updateInProgress = false;
        StatusText.Text = message;
        DownloadProgress.IsIndeterminate = false;
        DownloadProgress.Value = 0;
        RetryBtn.Visibility = Visibility.Visible;
        ManualBtn.Visibility = Visibility.Visible;
    }

    private async void RetryBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await StartAutoUpdateAsync();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[Update] Retry button handler failed");
            ShowFailure(ex.Message);
        }
    }

    private void ManualBtn_Click(object sender, RoutedEventArgs e)
    {
        if (!_updateService.OpenDownloadPage(_versionInfo.DownloadUrl))
        {
            InfoDialog.ShowDialog(
                TryFindResource("Update.Title") as string ?? "Update",
                TryFindResource("Update.Blocked") as string
                    ?? "Download link is not trusted. Please update from GitHub Releases.",
                MessageBoxImage.Warning,
                this,
                MessageBoxButton.OK);
            return;
        }

        // User opened browser — allow closing
        _updateInProgress = false;
        try { DialogResult = false; } catch (InvalidOperationException) { }
        Close();
    }

    private void OpenReleases_Click(object sender, RoutedEventArgs e)
        => UrlHelper.OpenUrl(OfficialSources.ReleasesUrl);

    private void OpenFacebook_Click(object sender, RoutedEventArgs e)
        => UrlHelper.OpenUrl(OfficialSources.FacebookUrl);
}
