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
            // Only opened the page: the user may not star it, so don't record a star (P3-15).
            _openBrowserUrl(OfficialSources.GitHubUrl);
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
            // Resolve gh from absolute PATH entries only: a bare "gh" lets CreateProcess pick up a
            // planted gh.exe from the app or current directory (shared USB media) (P3-15).
            var ghPath = ResolveOnPath(OperatingSystem.IsWindows() ? "gh.exe" : "gh");
            if (ghPath == null)
                return false;

            using var proc = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = ghPath,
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

    /// <summary>
    /// Find <paramref name="fileName"/> in the absolute directories of PATH, skipping relative
    /// entries such as "." so the current or application directory is never searched implicitly.
    /// </summary>
    internal static string? ResolveOnPath(string fileName, string? pathVariable = null)
    {
        var path = pathVariable ?? Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var raw in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var dir = raw.Trim().Trim('"');
            if (dir.Length == 0 || !Path.IsPathFullyQualified(dir))
                continue;
            try
            {
                var candidate = Path.Combine(dir, fileName);
                if (File.Exists(candidate))
                    return candidate;
            }
            catch (ArgumentException)
            {
                // Malformed PATH entry — skip it.
            }
        }
        return null;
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
