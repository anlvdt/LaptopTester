using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using LaptopTesterPro.Core.Services;
using Serilog;

namespace LaptopTesterPro.UI.Services;

public class VersionInfo
{
    [System.Text.Json.Serialization.JsonPropertyName("version")]
    public string Version { get; set; } = "";

    [System.Text.Json.Serialization.JsonPropertyName("version_code")]
    public int VersionCode { get; set; }

    [System.Text.Json.Serialization.JsonPropertyName("download_url")]
    public string DownloadUrl { get; set; } = "";

    [System.Text.Json.Serialization.JsonPropertyName("sha256_url")]
    public string Sha256Url { get; set; } = "";

    [System.Text.Json.Serialization.JsonPropertyName("release_date")]
    public string ReleaseDate { get; set; } = "";

    [System.Text.Json.Serialization.JsonPropertyName("changelog")]
    public string[] Changelog { get; set; } = Array.Empty<string>();

    [System.Text.Json.Serialization.JsonPropertyName("min_version")]
    public string MinVersion { get; set; } = "";

    [System.Text.Json.Serialization.JsonPropertyName("force_update")]
    public bool ForceUpdate { get; set; }
}

public class UpdateCheckResult
{
    public bool HasUpdate { get; set; }
    public bool ForceUpdate { get; set; }
    public VersionInfo? LatestVersion { get; set; }
    public string? ErrorMessage { get; set; }
}

public class AutoUpdateResult
{
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
    /// <summary>True when an external updater script was launched; caller should shut down the app.</summary>
    public bool RestartScheduled { get; set; }
}

public class UpdateService
{
    private static readonly string LatestReleaseApiUrl = OfficialSources.LatestReleaseApiUrl;

    // Current app version MUST be initialized before CreateHttpClient() uses it.
    public static readonly string CurrentVersion = "3.8.21";
    public static readonly int CurrentVersionCode = 3008021;

    /// <summary>Hosts allowed for auto-update package downloads.</summary>
    private static readonly HashSet<string> AllowedDownloadHosts =
        new(OfficialSources.AllowedDownloadHosts, StringComparer.OrdinalIgnoreCase);

    private static readonly HttpClient SharedHttpClient = CreateHttpClient();

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient
        {
            Timeout = TimeSpan.FromMinutes(10)
        };
        // GitHub release API and assets require a User-Agent
        client.DefaultRequestHeaders.UserAgent.Add(
            new System.Net.Http.Headers.ProductInfoHeaderValue("LaptopTester", CurrentVersion));
        client.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/vnd.github+json");
        return client;
    }

    public async Task<UpdateCheckResult> CheckForUpdateAsync()
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var response = await SharedHttpClient.GetStringAsync(LatestReleaseApiUrl, cts.Token);
            var isArm64 = RuntimeInformation.ProcessArchitecture == Architecture.Arm64;
            var latestVersion = ParseGitHubReleaseJson(response, isArm64);

            if (latestVersion == null)
            {
                return new UpdateCheckResult
                {
                    HasUpdate = false,
                    ErrorMessage = "Invalid release info"
                };
            }

            var hasUpdate = IsNewerVersion(latestVersion.Version, latestVersion.VersionCode);

            return new UpdateCheckResult
            {
                HasUpdate = hasUpdate,
                ForceUpdate = hasUpdate && latestVersion.ForceUpdate,
                LatestVersion = latestVersion
            };
        }
        catch (HttpRequestException ex)
        {
            return new UpdateCheckResult
            {
                HasUpdate = false,
                ErrorMessage = $"Network error: {ex.Message}"
            };
        }
        catch (TaskCanceledException)
        {
            return new UpdateCheckResult
            {
                HasUpdate = false,
                ErrorMessage = "Request timeout"
            };
        }
        catch (Exception ex)
        {
            return new UpdateCheckResult
            {
                HasUpdate = false,
                ErrorMessage = ex.Message
            };
        }
    }

    /// <summary>
    /// Opens the download page only when the URL is https and on an allowlisted host.
    /// </summary>
    public bool OpenDownloadPage(string url)
    {
        if (!IsAllowedDownloadUrl(url, out var uri) || uri == null)
        {
            Log.Warning("[Update] Blocked download URL (not on allowlist): {Url}", url);
            return false;
        }

        try
        {
            UrlHelper.OpenUrl(uri.AbsoluteUri);
            return true;
        }
        catch (Exception ex)
        {
            Log.Debug(ex, "[Update] Failed to open download page");
            return false;
        }
    }

    /// <summary>
    /// Download the update package, stage files, launch an external apply script,
    /// and signal the host app to exit so files can be replaced, then restart.
    /// </summary>
    public async Task<AutoUpdateResult> DownloadAndScheduleRestartAsync(
        string downloadUrl,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default,
        string? checksumsUrl = null)
    {
        if (!IsAllowedDownloadUrl(downloadUrl, out var uri) || uri == null)
        {
            return new AutoUpdateResult
            {
                Success = false,
                ErrorMessage = "Download link is not trusted."
            };
        }

        if (!IsSupportedPackagePath(uri.AbsolutePath))
        {
            return new AutoUpdateResult
            {
                Success = false,
                ErrorMessage = "Download link must point to a .zip or .exe release asset."
            };
        }

        if (string.IsNullOrWhiteSpace(checksumsUrl) ||
            !IsAllowedDownloadUrl(checksumsUrl, out var sumsUri) ||
            sumsUri == null)
        {
            return new AutoUpdateResult
            {
                Success = false,
                ErrorMessage = "SHA-256 checksums URL is required and must be trusted."
            };
        }

        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var stagingBase = string.IsNullOrWhiteSpace(localAppData)
            ? Path.Combine(Path.GetTempPath(), "LaptopTesterUpdate")
            : Path.Combine(localAppData, "LaptopTesterPro", "UpdateStaging");
        var stagingRoot = Path.Combine(stagingBase, Guid.NewGuid().ToString("N"));
        var packagePath = Path.Combine(stagingRoot, "package.bin");
        var extractDir = Path.Combine(stagingRoot, "extract");
        var restartScheduled = false;

        try
        {
            Directory.CreateDirectory(stagingRoot);
            Directory.CreateDirectory(extractDir);

            Log.Information("[Update] Downloading {Url} → {Path}", uri.AbsoluteUri, packagePath);
            await DownloadFileAsync(uri.AbsoluteUri, packagePath, progress, cancellationToken).ConfigureAwait(false);

            var assetName = Path.GetFileName(uri.AbsolutePath);
            var checksumsText = await SharedHttpClient.GetStringAsync(sumsUri, cancellationToken).ConfigureAwait(false);
            var expectedSha256 = ParseExpectedSha256(checksumsText, assetName);
            if (string.IsNullOrEmpty(expectedSha256))
            {
                throw new InvalidOperationException($"SHA-256 entry missing for '{assetName}'.");
            }

            string actualSha256;
            await using (var pkgStream = File.OpenRead(packagePath))
            {
                var hashBytes = await SHA256.HashDataAsync(pkgStream, cancellationToken).ConfigureAwait(false);
                actualSha256 = Convert.ToHexString(hashBytes).ToLowerInvariant();
            }

            if (!CryptographicOperations.FixedTimeEquals(
                    Encoding.ASCII.GetBytes(actualSha256),
                    Encoding.ASCII.GetBytes(expectedSha256)))
            {
                throw new InvalidOperationException("Update package SHA-256 verification failed.");
            }

            Log.Information("[Update] SHA-256 verified for {Asset}", assetName);

            // Identify package type (fail closed if neither valid ZIP nor .exe asset)
            var isZip = IsZipFile(packagePath) ||
                        uri.AbsolutePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);

            if (isZip)
            {
                if (!IsZipFile(packagePath))
                {
                    return new AutoUpdateResult
                    {
                        Success = false,
                        ErrorMessage = "Downloaded archive is not a valid ZIP package."
                    };
                }
                ZipFile.ExtractToDirectory(packagePath, extractDir, overwriteFiles: true);
            }
            else
            {
                var payloadName = Path.GetFileName(uri.AbsolutePath);
                if (string.IsNullOrWhiteSpace(payloadName) ||
                    !payloadName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    return new AutoUpdateResult
                    {
                        Success = false,
                        ErrorMessage = "Downloaded package must be a .zip archive or .exe binary."
                    };
                }
                var destExe = Path.Combine(extractDir, payloadName);
                File.Copy(packagePath, destExe, overwrite: true);
            }

            // Flatten if zip nested a single folder (before locating exe)
            FlattenIfSingleSubfolder(extractDir);

            // Ensure we have the main executable somewhere under extractDir
            var newExe = FindUpdatedExecutable(extractDir);
            if (newExe == null)
            {
                return new AutoUpdateResult
                {
                    Success = false,
                    ErrorMessage = "Update package does not contain a LaptopTester executable."
                };
            }

            if (!IsValidPeExecutable(newExe))
            {
                return new AutoUpdateResult
                {
                    Success = false,
                    ErrorMessage = "Update executable failed PE header verification."
                };
            }

            var newExeName = Path.GetFileName(newExe);
            var appDir = App.ExeDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var currentProcessName = Process.GetCurrentProcess().ProcessName;

            // Also write a .ps1 on disk for support/debug; primary launch uses -EncodedCommand.
            var ps1Path = Path.Combine(stagingRoot, "apply-update.ps1");
            var applyScript = BuildApplyPowerShell(Environment.ProcessId, currentProcessName, appDir, extractDir, newExeName);
            File.WriteAllText(ps1Path, applyScript, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

            Log.Information("[Update] Launching apply PowerShell; app dir={AppDir}; exe={Exe}; staging={Staging}",
                appDir, newExeName, stagingRoot);

            if (!LaunchDetachedApplyScript(applyScript, ps1Path, stagingRoot))
            {
                return new AutoUpdateResult
                {
                    Success = false,
                    ErrorMessage = "Could not start update installer (PowerShell)."
                };
            }

            restartScheduled = true;

            // Brief pause so the detached host process is fully spawned before we exit
            await Task.Delay(800, cancellationToken).ConfigureAwait(false);

            return new AutoUpdateResult
            {
                Success = true,
                RestartScheduled = true
            };
        }
        catch (OperationCanceledException)
        {
            restartScheduled = false;
            CleanupStaging(stagingRoot);
            return new AutoUpdateResult { Success = false, ErrorMessage = "Update cancelled." };
        }
        catch (Exception ex)
        {
            restartScheduled = false;
            Log.Error(ex, "[Update] Download/apply failed");
            CleanupStaging(stagingRoot);

            return new AutoUpdateResult
            {
                Success = false,
                ErrorMessage = ex.Message
            };
        }
        finally
        {
            if (!restartScheduled)
                CleanupStaging(stagingRoot);
        }
    }

    private async Task DownloadFileAsync(
        string url,
        string destinationPath,
        IProgress<double>? progress,
        CancellationToken cancellationToken)
    {
        using var response = await SharedHttpClient.GetAsync(
            url,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        var total = response.Content.Headers.ContentLength ?? -1L;
        await using var input = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using var output = new FileStream(
            destinationPath,
            FileMode.Create,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 81920,
            useAsync: true);

        var buffer = new byte[81920];
        long readTotal = 0;
        int read;
        while ((read = await input.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false)) > 0)
        {
            await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
            readTotal += read;
            if (total > 0)
                progress?.Report(Math.Min(100.0, readTotal * 100.0 / total));
            else
                progress?.Report(-1); // indeterminate
        }

        progress?.Report(100);
    }

    public static bool IsSupportedPackagePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        return path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) ||
               path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsValidPeExecutable(string path)
    {
        try
        {
            Span<byte> header = stackalloc byte[2];
            using var fs = File.OpenRead(path);
            if (fs.Read(header) < 2) return false;
            return header[0] == 0x4D && header[1] == 0x5A; // "MZ"
        }
        catch
        {
            return false;
        }
    }

    private static void CleanupStaging(string stagingRoot)
    {
        try
        {
            if (Directory.Exists(stagingRoot))
                Directory.Delete(stagingRoot, recursive: true);
        }
        catch { /* ignore cleanup */ }
    }

    private static bool IsZipFile(string path)
    {
        try
        {
            Span<byte> header = stackalloc byte[4];
            using var fs = File.OpenRead(path);
            if (fs.Read(header) < 4) return false;
            // PK\x03\x04 or empty zip PK\x05\x06
            return header[0] == 0x50 && header[1] == 0x4B;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Locates the app exe in an extracted package.
    /// Prefers versioned names (LaptopTester-v3.8.6.exe), then legacy LaptopTesterPro.exe.
    /// </summary>
    private static string? FindUpdatedExecutable(string root)
    {
        // Prefer versioned single-file: LaptopTester-vX.Y.Z.exe
        string? best = null;
        foreach (var file in Directory.EnumerateFiles(root, "LaptopTester-v*.exe", SearchOption.AllDirectories))
        {
            // Pick the deepest or first match; packages usually have one
            best = file;
            break;
        }
        if (best != null) return best;

        var legacy = Path.Combine(root, "LaptopTesterPro.exe");
        if (File.Exists(legacy)) return legacy;

        foreach (var file in Directory.EnumerateFiles(root, "LaptopTesterPro.exe", SearchOption.AllDirectories))
            return file;

        // Any LaptopTester*.exe (covers "LaptopTester v3.8.6.exe" etc.)
        foreach (var file in Directory.EnumerateFiles(root, "LaptopTester*.exe", SearchOption.AllDirectories))
            return file;

        return null;
    }

    private static void FlattenIfSingleSubfolder(string extractDir)
    {
        var entries = Directory.GetFileSystemEntries(extractDir);
        if (entries.Length != 1) return;
        if (!Directory.Exists(entries[0])) return;

        var sub = entries[0];
        foreach (var item in Directory.GetFileSystemEntries(sub))
        {
            var name = Path.GetFileName(item);
            var dest = Path.Combine(extractDir, name);
            if (Directory.Exists(item))
            {
                if (Directory.Exists(dest))
                    Directory.Delete(dest, true);
                Directory.Move(item, dest);
            }
            else
            {
                if (File.Exists(dest)) File.Delete(dest);
                File.Move(item, dest);
            }
        }

        try { Directory.Delete(sub, true); } catch { /* ignore */ }
    }

    private static string PsSingleQuote(string value) =>
        "'" + (value ?? string.Empty).Replace("'", "''") + "'";

    /// <summary>
    /// PowerShell apply script: wait for PID exit → copy directory tree → start new → cleanup.
    /// Logs to %TEMP%\LaptopTester-update-apply.log and {AppDir}\logs\update-apply.log.
    /// </summary>
    public static string BuildApplyPowerShell(
        int pid,
        string expectedProcessName,
        string appDir,
        string sourceDir,
        string newExeName)
    {
        var safeName = Path.GetFileName(newExeName);
        if (string.IsNullOrWhiteSpace(safeName) ||
            safeName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            safeName = $"LaptopTester-v{CurrentVersion}.exe";
        }

        // Bake literals — no untrusted input beyond our own paths
        var qPid = pid.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var qProcName = PsSingleQuote(expectedProcessName ?? string.Empty);
        var qApp = PsSingleQuote(appDir);
        var qSrc = PsSingleQuote(sourceDir);
        var qExe = PsSingleQuote(safeName);

        var sb = new StringBuilder();
        sb.AppendLine("$ErrorActionPreference = 'Continue'");
        sb.AppendLine($"$WaitPid = {qPid}");
        sb.AppendLine($"$WaitProcName = {qProcName}");
        sb.AppendLine($"$AppDir = {qApp}");
        sb.AppendLine($"$SourceDir = {qSrc}");
        sb.AppendLine($"$ExeName = {qExe}");
        sb.AppendLine("$Target = Join-Path $AppDir $ExeName");
        sb.AppendLine("$TempLog = Join-Path $env:TEMP 'LaptopTester-update-apply.log'");
        sb.AppendLine("$AppLog = Join-Path $AppDir 'logs\\update-apply.log'");
        sb.AppendLine("function Log([string]$m) {");
        sb.AppendLine("  $line = '[{0}] {1}' -f (Get-Date -Format 'yyyy-MM-dd HH:mm:ss'), $m");
        sb.AppendLine("  try { Add-Content -LiteralPath $TempLog -Value $line -Encoding UTF8 } catch {}");
        sb.AppendLine("  try {");
        sb.AppendLine("    $d = Split-Path -Parent $AppLog");
        sb.AppendLine("    if (-not (Test-Path -LiteralPath $d)) { New-Item -ItemType Directory -Path $d -Force | Out-Null }");
        sb.AppendLine("    Add-Content -LiteralPath $AppLog -Value $line -Encoding UTF8");
        sb.AppendLine("  } catch {}");
        sb.AppendLine("}");
        sb.AppendLine("Log \"apply start pid=$WaitPid proc=$WaitProcName target=$Target\"");
        sb.AppendLine("Log \"source=$SourceDir exe=$ExeName\"");
        // Wait up to 120s for old process to exit
        sb.AppendLine("$exited = $false");
        sb.AppendLine("$deadline = (Get-Date).AddSeconds(120)");
        sb.AppendLine("while ((Get-Date) -lt $deadline) {");
        sb.AppendLine("  $p = Get-Process -Id $WaitPid -ErrorAction SilentlyContinue");
        sb.AppendLine("  if (-not $p -or ($WaitProcName -and ($p.ProcessName -ne $WaitProcName))) { $exited = $true; break }");
        sb.AppendLine("  Start-Sleep -Milliseconds 400");
        sb.AppendLine("}");
        sb.AppendLine("if (-not $exited) {");
        sb.AppendLine("  $p = Get-Process -Id $WaitPid -ErrorAction SilentlyContinue");
        sb.AppendLine("  if ($p -and (-not $WaitProcName -or ($p.ProcessName -eq $WaitProcName))) {");
        sb.AppendLine("    Log \"wait timed out; stopping process pid=$WaitPid name=$($p.ProcessName)\"");
        sb.AppendLine("    try { Stop-Process -Id $WaitPid -Force -ErrorAction SilentlyContinue } catch {}");
        sb.AppendLine("  }");
        sb.AppendLine("}");
        sb.AppendLine("Start-Sleep -Seconds 2");
        sb.AppendLine("Log 'process exited; copying full directory tree'");
        // Copy full directory tree with retries (file lock)
        sb.AppendLine("$copied = $false");
        sb.AppendLine("for ($i = 1; $i -le 20; $i++) {");
        sb.AppendLine("  try {");
        sb.AppendLine("    Get-ChildItem -LiteralPath $SourceDir -Force -ErrorAction Stop | ForEach-Object {");
        sb.AppendLine("      Copy-Item -LiteralPath $_.FullName -Destination $AppDir -Recurse -Force -ErrorAction Stop");
        sb.AppendLine("    }");
        sb.AppendLine("    if (Test-Path -LiteralPath $Target) { $copied = $true; Log \"copy ok try=$i\"; break }");
        sb.AppendLine("  } catch { Log \"copy try=$i fail: $($_.Exception.Message)\" }");
        sb.AppendLine("  Start-Sleep -Seconds 1");
        sb.AppendLine("}");
        sb.AppendLine("if (-not $copied) { Log \"FAILED: target missing after copy: $Target\"; exit 2 }");
        // Remove older versioned exes
        sb.AppendLine("Get-ChildItem -LiteralPath $AppDir -Filter 'LaptopTester*.exe' -File -ErrorAction SilentlyContinue | ForEach-Object {");
        sb.AppendLine("  if ($_.Name -ne $ExeName) {");
        sb.AppendLine("    try { Remove-Item -LiteralPath $_.FullName -Force -ErrorAction Stop; Log \"deleted old $($_.Name)\" }");
        sb.AppendLine("    catch { Log \"delete fail $($_.Name): $($_.Exception.Message)\" }");
        sb.AppendLine("  }");
        sb.AppendLine("}");
        sb.AppendLine("$legacy = Join-Path $AppDir 'LaptopTesterPro.exe'");
        sb.AppendLine("if ((Test-Path -LiteralPath $legacy) -and ($ExeName -ne 'LaptopTesterPro.exe')) {");
        sb.AppendLine("  try { Remove-Item -LiteralPath $legacy -Force; Log 'deleted legacy LaptopTesterPro.exe' } catch {}");
        sb.AppendLine("}");
        sb.AppendLine("Start-Sleep -Milliseconds 500");
        // Start new process — must outlive this script
        sb.AppendLine("try {");
        sb.AppendLine("  $p = Start-Process -FilePath $Target -WorkingDirectory $AppDir -PassThru");
        sb.AppendLine("  Log \"started new process id=$($p.Id) path=$Target\"");
        sb.AppendLine("} catch {");
        sb.AppendLine("  Log \"Start-Process failed: $($_.Exception.Message)\"");
        sb.AppendLine("  try {");
        sb.AppendLine("    $psi = New-Object System.Diagnostics.ProcessStartInfo");
        sb.AppendLine("    $psi.FileName = $Target");
        sb.AppendLine("    $psi.WorkingDirectory = $AppDir");
        sb.AppendLine("    $psi.UseShellExecute = $true");
        sb.AppendLine("    [Diagnostics.Process]::Start($psi) | Out-Null");
        sb.AppendLine("    Log 'started via ProcessStartInfo UseShellExecute'");
        sb.AppendLine("  } catch {");
        sb.AppendLine("    Log \"all start methods failed: $($_.Exception.Message)\"");
        sb.AppendLine("    exit 3");
        sb.AppendLine("  }");
        sb.AppendLine("}");
        // Cleanup staging (parent of SourceDir)
        sb.AppendLine("Start-Sleep -Seconds 2");
        sb.AppendLine("try {");
        sb.AppendLine("  $staging = Split-Path -Parent $SourceDir");
        sb.AppendLine("  if ($staging -and (Test-Path -LiteralPath $staging)) {");
        sb.AppendLine("    Remove-Item -LiteralPath $staging -Recurse -Force -ErrorAction Stop");
        sb.AppendLine("    Log \"cleaned staging $staging\"");
        sb.AppendLine("  }");
        sb.AppendLine("} catch { Log \"cleanup: $($_.Exception.Message)\" }");
        sb.AppendLine("Log 'apply done'");
        return sb.ToString();
    }

    /// <summary>
    /// Launch apply script fully detached from the WPF process tree (survives Application.Shutdown).
    /// Primary: powershell -EncodedCommand. Fallback: -File, then cmd start.
    /// </summary>
    private static bool LaunchDetachedApplyScript(string scriptBody, string ps1Path, string stagingRoot)
    {
        var psExe = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.System),
            @"WindowsPowerShell\v1.0\powershell.exe");
        if (!File.Exists(psExe))
            psExe = "powershell.exe";

        // -EncodedCommand expects UTF-16LE base64
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(scriptBody));

        // 1) EncodedCommand + UseShellExecute (best detachment)
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = psExe,
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -EncodedCommand {encoded}",
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                WorkingDirectory = stagingRoot,
                ErrorDialog = false
            };
            using var p = Process.Start(psi);
            if (p != null)
            {
                Log.Information("[Update] Detached apply via EncodedCommand, launcher pid={Pid}", p.Id);
                return true;
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[Update] EncodedCommand launch failed");
        }

        // 2) -File script
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = psExe,
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{ps1Path}\"",
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                WorkingDirectory = stagingRoot,
                ErrorDialog = false
            };
            using var p = Process.Start(psi);
            if (p != null)
            {
                Log.Information("[Update] Detached apply via -File, launcher pid={Pid}", p.Id);
                return true;
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[Update] -File launch failed");
        }

        // 3) cmd start (last resort)
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.SystemDirectory, "cmd.exe"),
                Arguments = $"/c start \"LaptopTesterUpdate\" /MIN \"{psExe}\" -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{ps1Path}\"",
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                WorkingDirectory = stagingRoot,
                ErrorDialog = false
            };
            using var p = Process.Start(psi);
            if (p != null)
            {
                Log.Information("[Update] Detached apply via cmd start, launcher pid={Pid}", p.Id);
                return true;
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[Update] All apply launch methods failed");
        }

        return false;
    }

    internal static bool IsNewerVersion(string? remoteVersion, int remoteVersionCode)
    {
        if (System.Version.TryParse(remoteVersion?.TrimStart('v', 'V'), out var remote) &&
            System.Version.TryParse(CurrentVersion, out var current))
        {
            return remote > current;
        }
        return remoteVersionCode > CurrentVersionCode;
    }

    public static VersionInfo? ParseGitHubReleaseJson(string json, bool isArm64)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (!root.TryGetProperty("tag_name", out var tagProp))
                return null;

            var rawTag = tagProp.GetString()?.Trim() ?? "";
            var version = rawTag.TrimStart('v', 'V');
            if (string.IsNullOrWhiteSpace(version))
                return null;

            var versionCode = ComputeVersionCode(version);
            var downloadUrl = SelectAssetDownloadUrl(root, isArm64) ?? "";
            var sha256Url = SelectAssetUrlByName(root, "SHA256SUMS.txt") ?? "";

            var releaseDate = "";
            if (root.TryGetProperty("published_at", out var pubProp))
            {
                var published = pubProp.GetString() ?? "";
                releaseDate = published.Length >= 10 ? published[..10] : published;
            }

            var changelog = ExtractChangelogLines(
                root.TryGetProperty("body", out var bodyProp) ? bodyProp.GetString() : null);

            return new VersionInfo
            {
                Version = version,
                VersionCode = versionCode,
                DownloadUrl = downloadUrl,
                Sha256Url = sha256Url,
                ReleaseDate = releaseDate,
                Changelog = changelog,
                ForceUpdate = false,
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static int ComputeVersionCode(string version)
    {
        var parts = version.Split('-', '+')[0].Split('.');
        if (parts.Length >= 3 &&
            int.TryParse(parts[0], out var major) &&
            int.TryParse(parts[1], out var minor) &&
            int.TryParse(parts[2], out var patch))
        {
            return major * 1_000_000 + minor * 1_000 + patch;
        }
        return 0;
    }

    private static string? SelectAssetUrlByName(JsonElement root, string fileName)
    {
        if (!root.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array)
            return null;

        foreach (var asset in assets.EnumerateArray())
        {
            var name = asset.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
            var url = asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() ?? "" : "";
            if (!string.IsNullOrWhiteSpace(url) &&
                name.Equals(fileName, StringComparison.OrdinalIgnoreCase))
            {
                return url;
            }
        }
        return null;
    }

    public static string? ParseExpectedSha256(string? checksumsText, string? assetFileName)
    {
        if (string.IsNullOrWhiteSpace(checksumsText) || string.IsNullOrWhiteSpace(assetFileName))
            return null;

        var target = Path.GetFileName(assetFileName.Trim());
        foreach (var rawLine in checksumsText.Split('\n'))
        {
            var line = rawLine.Trim();
            if (string.IsNullOrEmpty(line) || line.StartsWith('#'))
                continue;

            var parts = line.Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 2)
                continue;

            var hash = parts[0].Trim();
            if (hash.Length != 64 || !IsAsciiHex(hash))
                continue;

            var entryFile = Path.GetFileName(parts[1].Trim().TrimStart('*'));
            if (entryFile.Equals(target, StringComparison.OrdinalIgnoreCase))
                return hash.ToLowerInvariant();
        }

        return null;
    }

    private static bool IsAsciiHex(string value)
    {
        foreach (var ch in value)
        {
            var isHex = (ch >= '0' && ch <= '9') ||
                        (ch >= 'a' && ch <= 'f') ||
                        (ch >= 'A' && ch <= 'F');
            if (!isHex) return false;
        }
        return true;
    }

    private static string? SelectAssetDownloadUrl(JsonElement root, bool isArm64)
    {
        if (!root.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array)
            return null;

        var preferredZipSuffix = isArm64 ? "-win-arm64.zip" : "-win-x64.zip";
        var preferredExeSuffix = isArm64 ? "-win-arm64.exe" : "-win-x64.exe";
        string? firstZip = null;
        string? preferredExe = null;
        string? firstExe = null;
        foreach (var asset in assets.EnumerateArray())
        {
            var name = asset.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
            var url = asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() ?? "" : "";
            if (string.IsNullOrWhiteSpace(url))
                continue;
            if (name.EndsWith(preferredZipSuffix, StringComparison.OrdinalIgnoreCase))
                return url;
            if (firstZip == null && name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                firstZip = url;
            if (preferredExe == null && name.EndsWith(preferredExeSuffix, StringComparison.OrdinalIgnoreCase))
                preferredExe = url;
            if (firstExe == null && name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                firstExe = url;
        }
        return firstZip ?? preferredExe ?? firstExe;
    }

    private static string[] ExtractChangelogLines(string? body)
    {
        if (string.IsNullOrWhiteSpace(body))
            return Array.Empty<string>();

        var lines = new List<string>();
        foreach (var raw in body.Split('\n'))
        {
            var line = raw.Trim();
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                if (lines.Count > 0 || line.Contains("Security", StringComparison.OrdinalIgnoreCase))
                    break;
                continue;
            }
            if (line.StartsWith("#", StringComparison.Ordinal) || string.IsNullOrWhiteSpace(line))
                continue;
            lines.Add(line.TrimStart('-', '*', ' '));
        }
        return lines.ToArray();
    }

    /// <summary>
    /// Validates remote download URLs. HTTPS only; host allowlist;
    /// GitHub paths restricted to anlvdt/LaptopTester* release assets.
    /// </summary>
    public static bool IsAllowedDownloadUrl(string? url, out Uri? uri)
    {
        uri = null;
        if (string.IsNullOrWhiteSpace(url))
            return false;

        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out uri))
            return false;

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            return false;

        if (!AllowedDownloadHosts.Contains(uri.Host))
            return false;

        if (uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase))
        {
            // Only our repo release/download paths — trailing slash blocks /anlvdt/LaptopTesterEvil/...
            var path = uri.AbsolutePath;
            return path.StartsWith("/anlvdt/LaptopTester/", StringComparison.OrdinalIgnoreCase) ||
                   path.StartsWith("/anlvdt/LaptopTesterPro/", StringComparison.OrdinalIgnoreCase);
        }

        return true;
    }
}
