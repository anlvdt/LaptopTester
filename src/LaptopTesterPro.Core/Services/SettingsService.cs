using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace LaptopTesterPro.Core.Services;

public interface ISettingsService
{
    AppSettings Settings { get; }
    bool HasUnreadableDpapiTokens => false;
    void Save();
    void SaveDebounced(int delayMs = 400) => Save();
    void Flush() { }
    void Load();
    void RefreshFromEnvironment();
    event EventHandler? SettingsChanged;
}

public class AppSettings
{
    /// <summary>Dark | Light | System</summary>
    public string Theme { get; set; } = "Dark";
    public string Language { get; set; } = "vi"; // vi, en
    public bool ShowOnboarding { get; set; } = true;
    public bool EnableKeyboardShortcuts { get; set; } = true;
    public string LastTestDate { get; set; } = "";
    public int TotalTestsRun { get; set; } = 0;

    /// <summary>Last app version for which the user dismissed What's New.</summary>
    public string LastSeenVersion { get; set; } = "";

    /// <summary>Onboarding persona: shop | buyer | (empty).</summary>
    public string OnboardingPersona { get; set; } = "";

    /// <summary>UI mode: Simple | Pro | (empty = Auto: Simple on Windows, Pro on WinPE).</summary>
    public string UiMode { get; set; } = "";

    /// <summary>Resolve whether Simple Mode is active given explicit setting + WinPE environment.</summary>
    public static bool ResolveIsSimpleMode(string? uiMode, bool isWinPe)
    {
        if (string.Equals(uiMode, "Pro", StringComparison.OrdinalIgnoreCase)) return false;
        if (string.Equals(uiMode, "Simple", StringComparison.OrdinalIgnoreCase)) return true;
        return !isWinPe;
    }

    /// <summary>Recent command-palette destinations (page keys), newest first.</summary>
    public List<string> RecentPages { get; set; } = new();
    
    // AI Settings — user-supplied credentials only (never shipped with the app).
    // API key is encrypted with DPAPI on disk (see SettingsService.Save).
    /// <summary>Provider id: Cloudflare | OpenAI | Grok | NvidiaNim | Custom</summary>
    public string AiProvider { get; set; } = LlmProviderCatalog.Cloudflare;
    /// <summary>Optional model override; empty = provider default.</summary>
    public string AiModel { get; set; } = "";
    /// <summary>Base URL for Custom (or override). Empty = provider default.</summary>
    public string AiBaseUrl { get; set; } = "";
    /// <summary>Cloudflare Account ID (Workers AI only).</summary>
    public string CloudflareAccountId { get; set; } = "";
    /// <summary>
    /// Generic API key / token (Cloudflare, OpenAI, Grok, NIM, Custom).
    /// In-memory plaintext; on disk SettingsService encrypts with DPAPI (CurrentUser).
    /// Property name kept for settings.json migration.
    /// </summary>
    public string CloudflareApiToken { get; set; } = "";
    public bool EnableAiAdvice { get; set; } = false;

    /// <summary>
    /// When true, export paths mask serial numbers (and MAC-like values) for buyer/sharing reports.
    /// Default false so shop/internal reports keep full identifiers.
    /// </summary>
    public bool MaskSensitiveData { get; set; } = false;

    /// <summary>
    /// When true, show the short usage tip banner above page content.
    /// </summary>
    public bool ShowPageUsageHints { get; set; } = true;

    /// <summary>
    /// When true, sends anonymous hashed installation/session counts only (no PII or test contents).
    /// Can be disabled anytime in Settings.
    /// </summary>
    public bool EnableAnonymousUsageMetrics { get; set; } = true;

    /// <summary>
    /// When true, proportionally scales window content so controls fit cleanly across screen/window sizes.
    /// </summary>
    public bool AutoFitWindow { get; set; } = true;

    /// <summary>Records whether the user triggered the 1-click GitHub star action.</summary>
    public bool HasStarredRepo { get; set; } = false;

    /// <summary>Cached aggregate community test counts from Firebase metrics endpoint.</summary>
    public long CachedCommunityUsers { get; set; } = 0;
    public long CachedCommunityMachines { get; set; } = 0;
    public long CachedCommunityTests { get; set; } = 0;
    
    public AppSettings CreateDiskCopy(string protectedToken)
    {
        var copy = (AppSettings)MemberwiseClone();
        copy.RecentPages = new List<string>(RecentPages ?? new List<string>());
        copy.CloudflareApiToken = protectedToken;
        return copy;
    }

    // Computed properties - prioritize environment variables over saved settings
    [System.Text.Json.Serialization.JsonIgnore]
    public string EffectiveAiProvider =>
        Environment.GetEnvironmentVariable("AI_PROVIDER")
        ?? Environment.GetEnvironmentVariable("LTP_AI_PROVIDER")
        ?? AiProvider;

    [System.Text.Json.Serialization.JsonIgnore]
    public string EffectiveAiModel =>
        Environment.GetEnvironmentVariable("AI_MODEL")
        ?? Environment.GetEnvironmentVariable("LTP_AI_MODEL")
        ?? AiModel;

    [System.Text.Json.Serialization.JsonIgnore]
    public string EffectiveAiBaseUrl =>
        Environment.GetEnvironmentVariable("AI_BASE_URL")
        ?? Environment.GetEnvironmentVariable("LTP_AI_BASE_URL")
        ?? AiBaseUrl;

    [System.Text.Json.Serialization.JsonIgnore]
    public string EffectiveCloudflareAccountId => 
        Environment.GetEnvironmentVariable("CF_ACCOUNT_ID") ?? CloudflareAccountId;
    
    [System.Text.Json.Serialization.JsonIgnore]
    public string EffectiveCloudflareApiToken => 
        Environment.GetEnvironmentVariable("AI_API_KEY")
        ?? Environment.GetEnvironmentVariable("LTP_AI_API_KEY")
        ?? Environment.GetEnvironmentVariable("CF_API_TOKEN")
        ?? CloudflareApiToken;
}

public class SettingsService : ISettingsService, IDisposable
{
    /// <summary>Prefix marking DPAPI-protected token values on disk.</summary>
    internal const string DpapiPrefix = "dpapi:";

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly IAppDataPathResolver _pathResolver;
    private readonly string _settingsPath;
    private readonly object _saveLock = new();
    private readonly object _timerLock = new();
    private string? _preservedDpapiToken;
    private Timer? _debounceTimer;
    private bool _hasPendingSave;
    private bool _disposed;

    public AppSettings Settings { get; private set; } = new();
    public bool HasUnreadableDpapiTokens { get; private set; }
    public event EventHandler? SettingsChanged;

    public SettingsService(IAppDataPathResolver? pathResolver = null)
    {
        _pathResolver = pathResolver ?? AppDataPathResolver.Current;
        _settingsPath = _pathResolver.GetSettingsFilePath();
        if (!string.IsNullOrEmpty(_settingsPath) && !_pathResolver.IsReadOnlyMode)
        {
            var dir = Path.GetDirectoryName(_settingsPath);
            if (!string.IsNullOrEmpty(dir))
                AppDataPathResolver.TryCreateDirectory(dir);
        }
        Load();
        
        // Auto-populate from environment if settings are empty
        RefreshFromEnvironment();
    }

    public void Save()
    {
        var saved = false;
        lock (_saveLock)
        {
            lock (_timerLock)
            {
                _hasPendingSave = false;
                try { _debounceTimer?.Change(Timeout.Infinite, Timeout.Infinite); } catch { /* ignore */ }
            }

            saved = SaveLocked();
        }

        if (saved)
            SettingsChanged?.Invoke(this, EventArgs.Empty);
    }

    private bool SaveLocked()
    {
        if (string.IsNullOrEmpty(_settingsPath))
            return false;

        try
        {
            string protectedToken;
            if (!string.IsNullOrEmpty(Settings.CloudflareApiToken))
            {
                _preservedDpapiToken = null;
                HasUnreadableDpapiTokens = false;
                protectedToken = ProtectToken(Settings.CloudflareApiToken);
                if (!protectedToken.StartsWith(DpapiPrefix, StringComparison.Ordinal))
                {
                    System.Diagnostics.Debug.WriteLine("[SettingsService] DPAPI unavailable; refusing to write plaintext API key to disk.");
                    protectedToken = string.Empty;
                }
            }
            else if (!string.IsNullOrEmpty(_preservedDpapiToken))
            {
                // Preserve DPAPI-protected token from another PC/OS untouched instead of wiping it.
                protectedToken = _preservedDpapiToken;
            }
            else
            {
                protectedToken = string.Empty;
            }

            var dir = Path.GetDirectoryName(_settingsPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            var diskSnapshot = Settings.CreateDiskCopy(protectedToken);
            var json = JsonSerializer.Serialize(diskSnapshot, JsonOptions);
            var tempPath = _settingsPath + ".tmp";
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, _settingsPath, overwrite: true);
            return true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[SettingsService] Save failed: {ex.Message}");
            return false;
        }
    }

    public void SaveDebounced(int delayMs = 400)
    {
        lock (_timerLock)
        {
            if (_disposed) return;
            _hasPendingSave = true;
            var due = Math.Max(10, delayMs);
            if (_debounceTimer == null)
                _debounceTimer = new Timer(_ => Flush(), null, due, Timeout.Infinite);
            else
                _debounceTimer.Change(due, Timeout.Infinite);
        }
    }

    public void Flush()
    {
        var saved = false;
        lock (_saveLock)
        {
            bool shouldSave;
            lock (_timerLock)
            {
                if (_disposed) return;
                shouldSave = _hasPendingSave;
                _hasPendingSave = false;
                try { _debounceTimer?.Change(Timeout.Infinite, Timeout.Infinite); } catch { /* ignore */ }
            }

            if (shouldSave)
                saved = SaveLocked();
        }

        if (saved)
            SettingsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Load()
    {
        lock (_saveLock)
        {
            try
            {
                if (!string.IsNullOrEmpty(_settingsPath) && File.Exists(_settingsPath))
                {
                    var json = File.ReadAllText(_settingsPath);
                    Settings = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
                    var rawToken = Settings.CloudflareApiToken;
                    if (!TryUnprotectToken(rawToken, out var unprotected))
                    {
                        _preservedDpapiToken = rawToken;
                        HasUnreadableDpapiTokens = true;
                        Settings.CloudflareApiToken = string.Empty;
                    }
                    else
                    {
                        _preservedDpapiToken = null;
                        HasUnreadableDpapiTokens = false;
                        Settings.CloudflareApiToken = unprotected;
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[SettingsService] Load failed: {ex.Message}");
                Settings = new AppSettings();
                _preservedDpapiToken = null;
                HasUnreadableDpapiTokens = false;
            }
        }
    }

    public void Dispose()
    {
        Timer? timerToDispose;
        bool shouldSave;
        lock (_timerLock)
        {
            if (_disposed) return;
            _disposed = true;
            shouldSave = _hasPendingSave;
            _hasPendingSave = false;
            timerToDispose = _debounceTimer;
            _debounceTimer = null;
        }

        // Wait outside _saveLock so any in-flight timer callback inside Flush() finishes cleanly
        // without deadlocking and cannot still be writing after Dispose() returns.
        if (timerToDispose != null)
        {
            using var timerStopped = new ManualResetEvent(false);
            try
            {
                if (timerToDispose.Dispose(timerStopped))
                    timerStopped.WaitOne(TimeSpan.FromSeconds(5));
            }
            catch { /* ignore */ }
        }

        var saved = false;
        lock (_saveLock)
        {
            if (shouldSave)
                saved = SaveLocked();
        }

        if (saved)
            SettingsChanged?.Invoke(this, EventArgs.Empty);

        GC.SuppressFinalize(this);
    }
    
    /// <summary>
    /// Refresh settings from environment variables.
    /// Environment variables take priority over saved settings.
    /// </summary>
    public void RefreshFromEnvironment()
    {
        var changed = false;

        lock (_saveLock)
        {
            void Apply(string? envValue, Action<string> set, Func<string> get)
            {
                if (!string.IsNullOrEmpty(envValue) && get() != envValue)
                {
                    set(envValue);
                    changed = true;
                }
            }

            Apply(Environment.GetEnvironmentVariable("AI_PROVIDER") ?? Environment.GetEnvironmentVariable("LTP_AI_PROVIDER"),
                v => Settings.AiProvider = v, () => Settings.AiProvider);
            Apply(Environment.GetEnvironmentVariable("AI_MODEL") ?? Environment.GetEnvironmentVariable("LTP_AI_MODEL"),
                v => Settings.AiModel = v, () => Settings.AiModel);
            Apply(Environment.GetEnvironmentVariable("AI_BASE_URL") ?? Environment.GetEnvironmentVariable("LTP_AI_BASE_URL"),
                v => Settings.AiBaseUrl = v, () => Settings.AiBaseUrl);
            Apply(Environment.GetEnvironmentVariable("CF_ACCOUNT_ID"),
                v => Settings.CloudflareAccountId = v, () => Settings.CloudflareAccountId);
            Apply(
                Environment.GetEnvironmentVariable("AI_API_KEY")
                ?? Environment.GetEnvironmentVariable("LTP_AI_API_KEY")
                ?? Environment.GetEnvironmentVariable("CF_API_TOKEN"),
                v => Settings.CloudflareApiToken = v, () => Settings.CloudflareApiToken);
        }
        
        if (changed)
        {
            SettingsChanged?.Invoke(this, EventArgs.Empty);
            System.Diagnostics.Debug.WriteLine("[SettingsService] Settings updated in memory from environment variables");
        }
    }

    /// <summary>
    /// Protect a secret for local disk storage using Windows DPAPI (CurrentUser scope).
    /// Legacy plaintext values are returned unchanged so the next Save migrates them.
    ///
    /// PERSONA NOTE (M-5, see docs/DPAPI-PERSONA.md): CurrentUser scope is the
    /// right default for the individual persona (one person, one Windows account)
    /// and keeps secrets invisible to every other account on the machine. For the
    /// shared-bench Shop persona it means each Windows account must activate
    /// separately — an accepted trade-off; the recommended shop workaround is one
    /// shared Windows account per workstation. Switching to LocalMachine is a
    /// one-argument change but weakens confidentiality (any account on the PC
    /// could decrypt).
    /// </summary>
    internal static string ProtectToken(string plain)
    {
        if (string.IsNullOrEmpty(plain))
            return plain;

        // Already in protected form (shouldn't be passed as in-memory value, but be safe)
        if (plain.StartsWith(DpapiPrefix, StringComparison.Ordinal))
            return plain;

        try
        {
            var bytes = Encoding.UTF8.GetBytes(plain);
            var protectedBytes = ProtectedData.Protect(bytes, optionalEntropy: null, DataProtectionScope.CurrentUser);
            return DpapiPrefix + Convert.ToBase64String(protectedBytes);
        }
        catch (Exception ex)
        {
            if (OperatingSystem.IsWindows())
            {
                // Fail closed on Windows — never return plaintext API key when DPAPI fails.
                System.Diagnostics.Debug.WriteLine($"[SettingsService] DPAPI protect failed on Windows: {ex.Message}");
                return string.Empty;
            }
            // Non-Windows build/test hosts don't have DPAPI; Save() still refuses to persist non-dpapi tokens.
            System.Diagnostics.Debug.WriteLine($"[SettingsService] DPAPI protect unavailable on non-Windows host: {ex.Message}");
            return plain;
        }
    }

    /// <summary>
    /// Decrypt a DPAPI-protected token. Plaintext (pre-migration) values pass through unchanged.
    /// If decryption fails (e.g. WinPE or another PC/user account), return the raw dpapi:... value
    /// untouched so callers never silently overwrite or wipe encrypted API keys.
    /// </summary>
    /// <summary>
    /// Decrypt a stored token. Returns false (and an empty <paramref name="plain"/>) when a
    /// <c>dpapi:</c> blob can't be decrypted on this PC/user/WinPE, so ciphertext can never be
    /// mistaken for an API key (P3-19).
    /// </summary>
    internal static bool TryUnprotectToken(string stored, out string plain)
    {
        var result = UnprotectToken(stored);
        var unreadable = !string.IsNullOrEmpty(stored)
                         && stored.StartsWith(DpapiPrefix, StringComparison.Ordinal)
                         && string.Equals(result, stored, StringComparison.Ordinal);
        plain = unreadable ? string.Empty : result;
        return !unreadable;
    }

    internal static string UnprotectToken(string stored)
    {
        if (string.IsNullOrEmpty(stored))
            return stored;

        if (!stored.StartsWith(DpapiPrefix, StringComparison.Ordinal))
            return stored; // legacy plaintext — next Save will encrypt

        try
        {
            var protectedBytes = Convert.FromBase64String(stored[DpapiPrefix.Length..]);
            var bytes = ProtectedData.Unprotect(protectedBytes, optionalEntropy: null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(bytes);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[SettingsService] DPAPI unprotect failed (preserving raw token): {ex.Message}");
            return stored;
        }
    }
}
