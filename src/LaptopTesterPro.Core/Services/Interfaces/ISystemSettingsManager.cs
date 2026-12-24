namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Interface for system settings backup/restore during battery stress tests.
/// </summary>
public interface ISystemSettingsManager
{
    /// <summary>
    /// Thread-safe message queue for settings status logging.
    /// </summary>
    System.Collections.Concurrent.ConcurrentQueue<string> Messages { get; }

    /// <summary>
    /// Whether system settings have been saved.
    /// </summary>
    bool SettingsSaved { get; }

    /// <summary>
    /// Save current system settings before modifying them for battery test.
    /// </summary>
    void SaveSystemSettings();

    /// <summary>
    /// Restore previously saved system settings.
    /// </summary>
    void RestoreSystemSettings();

    /// <summary>
    /// Mute system volume for test.
    /// </summary>
    void MuteSystemVolume();

    /// <summary>
    /// Unmute system volume after test.
    /// </summary>
    void UnmuteSystemVolume();

    /// <summary>
    /// Execute a powercfg query or setting command and return stdout.
    /// </summary>
    string RunPowercfgQuery(string arguments);

    /// <summary>
    /// Attempt to set monitor brightness percentage (0-100).
    /// </summary>
    bool TrySetMonitorBrightness(byte brightness);
}
