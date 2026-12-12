using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;

namespace LaptopTesterPro.Core.Services;

/// <summary>Anonymous, aggregate community usage metrics with no PII or test contents.</summary>
public interface IUsageMetricsService
{
    Task<CommunityUsageMetricsResult?> SyncAsync(string? tier, IEnumerable<string> testSessionIds,
        CancellationToken cancellationToken = default);
    void TrackTestSession(string sessionId);
}

public sealed class CommunityUsageMetricsResult
{
    public long TotalUsers { get; init; }
    public long TotalMachinesTested { get; init; }
    public long TotalTests { get; init; }
}

/// <summary>
/// Uses a random local installation ID and a hash of Windows MachineGuid. Only
/// SHA-256 hashes leave the device; no serial number, email, machine name, or
/// test result is collected.
/// </summary>
public sealed class UsageMetricsService : IUsageMetricsService
{
    private const string Endpoint = "https://us-central1-laptoptester.cloudfunctions.net/recordUsage";
    private const int MaxSessionsPerRequest = 100;
    private static readonly TimeSpan WinPeRequestTimeout = TimeSpan.FromSeconds(4);
    private static readonly HttpClient HttpClient = new() { Timeout = TimeSpan.FromSeconds(10) };
    private readonly ISettingsService? _settingsService;
    private readonly IAppDataPathResolver _pathResolver;
    private readonly IWinPeEnvironment _winPe;
    private readonly HttpClient _httpClient;
    private readonly Lazy<string> _installationId;
    private readonly Lazy<string> _machineHash = new(CreateMachineHash);

    public UsageMetricsService(
        ISettingsService? settingsService = null,
        IAppDataPathResolver? pathResolver = null,
        IWinPeEnvironment? winPe = null,
        HttpClient? httpClient = null)
    {
        _settingsService = settingsService;
        _pathResolver = pathResolver ?? AppDataPathResolver.Current;
        _winPe = winPe ?? WinPeEnvironment.Current;
        _httpClient = httpClient ?? HttpClient;
        _installationId = new Lazy<string>(() => LoadOrCreateInstallationId(_pathResolver));
    }

    public async Task<CommunityUsageMetricsResult?> SyncAsync(string? tier, IEnumerable<string> testSessionIds,
        CancellationToken cancellationToken = default)
    {
        if (_settingsService?.Settings.EnableAnonymousUsageMetrics != true)
            return null;
        var sessionHashes = (testSessionIds ?? [])
            .Where(id => !string.IsNullOrWhiteSpace(id)).Select(HashSessionId)
            .Distinct(StringComparer.Ordinal).ToArray();
        CommunityUsageMetricsResult? latest = null;
        var chunks = sessionHashes.Length == 0 ? [Array.Empty<string>()] : sessionHashes.Chunk(MaxSessionsPerRequest);

        foreach (var testIds in chunks)
        {
            CancellationTokenSource? winPeTimeoutCts = null;
            try
            {
                var requestToken = cancellationToken;
                if (_winPe.IsWinPe)
                {
                    winPeTimeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    winPeTimeoutCts.CancelAfter(WinPeRequestTimeout);
                    requestToken = winPeTimeoutCts.Token;
                }

                var payload = new { installationId = Hash(_installationId.Value), machineId = _machineHash.Value,
                    tier = NormalizeTier(tier), testIds };
                using var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
                using var response = await _httpClient.PostAsync(Endpoint, content, requestToken).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode) continue;
                await using var stream = await response.Content.ReadAsStreamAsync(requestToken).ConfigureAwait(false);
                var result = await JsonSerializer.DeserializeAsync<UsageMetricsResponse>(stream, cancellationToken: requestToken)
                    .ConfigureAwait(false);
                if (result?.success == true && result.metrics != null)
                    latest = new CommunityUsageMetricsResult { TotalUsers = result.metrics.totalUsers,
                        TotalMachinesTested = result.metrics.totalMachinesTested, TotalTests = result.metrics.totalTests };
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException or JsonException)
            {
                System.Diagnostics.Debug.WriteLine($"[UsageMetrics] sync skipped: {ex.Message}");
                if (cancellationToken.IsCancellationRequested) break;
            }
            finally
            {
                winPeTimeoutCts?.Dispose();
            }
        }
        return latest;
    }

    public void TrackTestSession(string sessionId)
    {
        if (_settingsService?.Settings.EnableAnonymousUsageMetrics != true)
            return;

        if (!string.IsNullOrWhiteSpace(sessionId))
            _ = SafeTrackSessionAsync(sessionId);
    }

    private async Task SafeTrackSessionAsync(string sessionId)
    {
        try
        {
            await SyncAsync(null, [sessionId]).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[UsageMetrics] background track failed: {ex.Message}");
        }
    }

    private string HashSessionId(string sessionId) => Hash($"{_installationId.Value}|{sessionId.Trim()}");
    private static string NormalizeTier(string? tier) => tier?.ToLowerInvariant() switch
    { "trial" => "trial", "pro" => "pro", "shop" => "shop", _ => "free" };

    private static string LoadOrCreateInstallationId(IAppDataPathResolver pathResolver)
    {
        try
        {
            var folder = pathResolver.GetWritableDataDirectory();
            if (string.IsNullOrEmpty(folder) || pathResolver.IsReadOnlyMode)
                return Guid.NewGuid().ToString("N");

            var path = Path.Combine(folder, "usage-installation-id");
            if (File.Exists(path) && Guid.TryParse(File.ReadAllText(path).Trim(), out var existing))
                return existing.ToString("N");

            if (!AppDataPathResolver.TryCreateDirectory(folder))
                return Guid.NewGuid().ToString("N");

            var created = Guid.NewGuid().ToString("N");
            File.WriteAllText(path, created);
            return created;
        }
        catch
        {
            return Guid.NewGuid().ToString("N");
        }
    }

    private static string CreateMachineHash()
    {
        string machineGuid = "";
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
            machineGuid = key?.GetValue("MachineGuid") as string ?? "";
        }
        catch { }
        var source = string.IsNullOrWhiteSpace(machineGuid) ? $"{Environment.MachineName}|{Environment.UserDomainName}" : machineGuid;
        return Hash($"LaptopTesterPro-usage-machine-v1|{source}");
    }

    private static string Hash(string source) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source))).ToLowerInvariant();
    private sealed class UsageMetricsResponse { public bool success { get; set; } public UsageMetricsDto? metrics { get; set; } }
    private sealed class UsageMetricsDto { public long totalUsers { get; set; } public long totalMachinesTested { get; set; } public long totalTests { get; set; } }
}
