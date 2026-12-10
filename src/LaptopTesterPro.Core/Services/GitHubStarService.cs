using System.Diagnostics;

namespace LaptopTesterPro.Core.Services;

public sealed record GitHubStarResult(
    bool Success,
    bool StarredDirectly,
    bool OpenedBrowser,
    string MessageKey);

/// <summary>
/// 1-click GitHub repository star action for anlvdt/LaptopTester.
/// Uses authenticated `gh` CLI when available, falling back cleanly to opening the repo URL.
/// </summary>
public interface IGitHubStarService
{
    Task<GitHubStarResult> StarRepositoryAsync(CancellationToken cancellationToken = default);
}

public sealed class GitHubStarService : IGitHubStarService
{
    private const string StarApiEndpoint = "/user/starred/anlvdt/LaptopTester";
    private readonly ISettingsService? _settingsService;
    private readonly Func<CancellationToken, Task<bool>> _tryGhCliStarAsync;
    private readonly Action<string> _openBrowserUrl;

    public GitHubStarService(ISettingsService? settingsService = null)
        : this(settingsService, DefaultTryGhCliStarAsync, DefaultOpenBrowserUrl)
    {
    }

    internal GitHubStarService(
        ISettingsService? settingsService,
        Func<CancellationToken, Task<bool>> tryGhCliStarAsync,
        Action<string> openBrowserUrl)
    {
        _settingsService = settingsService;
        _tryGhCliStarAsync = tryGhCliStarAsync ?? throw new ArgumentNullException(nameof(tryGhCliStarAsync));
        _openBrowserUrl = openBrowserUrl ?? throw new ArgumentNullException(nameof(openBrowserUrl));
    }

    public async Task<GitHubStarResult> StarRepositoryAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var starredDirect = await _tryGhCliStarAsync(cancellationToken).ConfigureAwait(false);
            if (starredDirect)
            {
                MarkStarred();
                return new GitHubStarResult(true, StarredDirectly: true, OpenedBrowser: false, "star.starredDirectly");
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[GitHubStar] gh CLI check skipped: {ex.Message}");
        }

        try
        {
            _openBrowserUrl(OfficialSources.GitHubUrl);
            MarkStarred();
            return new GitHubStarResult(true, StarredDirectly: false, OpenedBrowser: true, "star.openedGitHub");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[GitHubStar] Browser open failed: {ex.Message}");
            return new GitHubStarResult(false, StarredDirectly: false, OpenedBrowser: false, "star.failed");
        }
    }

    private void MarkStarred()
    {
        try
        {
            if (_settingsService != null && !_settingsService.Settings.HasStarredRepo)
            {
                _settingsService.Settings.HasStarredRepo = true;
                _settingsService.SaveDebounced();
            }
        }
        catch
        {
            // Ignore persistence failure (e.g., read-only WinPE media)
        }
    }

    private static async Task<bool> DefaultTryGhCliStarAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var proc = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "gh",
                    Arguments = $"api -X PUT {StarApiEndpoint}",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                }
            };

            if (!proc.Start())
                return false;

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(5));
            try
            {
                await proc.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                try { proc.Kill(entireProcessTree: true); } catch { }
                if (cancellationToken.IsCancellationRequested) throw;
                return false;
            }

            return proc.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    private static void DefaultOpenBrowserUrl(string url)
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = url,
            UseShellExecute = true
        });
    }
}
