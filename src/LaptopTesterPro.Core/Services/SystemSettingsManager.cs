using System.Collections.Concurrent;
using System.Management;
using System.Text.RegularExpressions;
using NAudio.CoreAudioApi;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Manages system settings backup/restore for battery stress tests.
/// Extracted from BatteryTestService to follow Single Responsibility Principle.
/// </summary>
public class SystemSettingsManager : ISystemSettingsManager
{
    // Settings backup state
    private bool _settingsSaved = false;
    private byte _originalBrightness = 100;
    private string _originalPowerPlanGuid = "";
    private int _originalStandbyTimeoutDc = 30;
    private int _originalMonitorTimeoutDc = 15;
    private bool _wasVolumeMuted = false;
    private bool _previousMuteState = false;

    /// <summary>
    /// Messages log for status reporting.
    /// </summary>
    public ConcurrentQueue<string> Messages { get; } = new();

    public bool SettingsSaved => _settingsSaved;

    /// <summary>
    /// Save current system settings before modifying them for battery test.
    /// </summary>
    public void SaveSystemSettings()
    {
        if (_settingsSaved) return;

        try
        {
            // Save original power plan
            try
            {
                var output = RunPowercfgQuery("/getactivescheme");
                var match = Regex.Match(output, @"([0-9a-fA-F\-]{36})");
                if (match.Success) _originalPowerPlanGuid = match.Value;
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[SystemSettingsManager] Save power plan failed: {ex.Message}"); }

            // Save original sleep timeout (DC)
            _originalStandbyTimeoutDc = ParseDcTimeoutMinutes(
                RunPowercfgQuery("/query SCHEME_CURRENT 238c9fa8-0aad-41ed-83f4-97be242c8f20 29f6c1db-86da-48c5-9fdb-f2b67b1f44da"),
                30);

            // Save original display timeout (DC)
            _originalMonitorTimeoutDc = ParseDcTimeoutMinutes(
                RunPowercfgQuery("/query SCHEME_CURRENT 7516b95f-f776-4464-8c53-06167f40cc99 3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e"),
                15);

            // Save original brightness
            try
            {
                using var getBrightness = new ManagementObjectSearcher(@"root\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness");
                using var results = getBrightness.Get();
                foreach (ManagementObject obj in results)
                {
                    using (obj)
                    {
                        _originalBrightness = Convert.ToByte(obj["CurrentBrightness"] ?? 100);
                        break;
                    }
                }
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[SystemSettingsManager] Save brightness failed: {ex.Message}"); }

            _settingsSaved = true;
            Messages.Enqueue($"[Settings] Saved: Plan={_originalPowerPlanGuid}, Sleep={_originalStandbyTimeoutDc}min, Display={_originalMonitorTimeoutDc}min, Bright={_originalBrightness}%");
        }
        catch (Exception ex)
        {
            Messages.Enqueue($"[Settings] Error saving: {ex.Message}");
        }
    }

    /// <summary>
    /// Restore previously saved system settings.
    /// </summary>
    public void RestoreSystemSettings()
    {
        if (!_settingsSaved) return;

        try
        {
            if (!string.IsNullOrEmpty(_originalPowerPlanGuid))
            {
                RunPowercfgQuery($"/setactive {_originalPowerPlanGuid}");
            }

            RunPowercfgQuery($"/change standby-timeout-dc {_originalStandbyTimeoutDc}");
            RunPowercfgQuery($"/change monitor-timeout-dc {_originalMonitorTimeoutDc}");

            try
            {
                using var searcher = new ManagementObjectSearcher("root\\WMI", "SELECT * FROM WmiMonitorBrightnessMethods");
                using var results = searcher.Get();
                foreach (ManagementObject queryObj in results)
                {
                    using (queryObj)
                    {
                        queryObj.InvokeMethod("WmiSetBrightness", new object[] { uint.MaxValue, _originalBrightness });
                        break;
                    }
                }
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[SystemSettingsManager] Restore brightness failed: {ex.Message}"); }

            UnmuteSystemVolume();

            _settingsSaved = false;
            Messages.Enqueue("[Settings] Original system settings restored.");
        }
        catch (Exception ex)
        {
            Messages.Enqueue($"[Settings] Error restoring: {ex.Message}");
        }
    }

    public void MuteSystemVolume()
    {
        if (!OperatingSystem.IsWindows())
            return;

        try
        {
            // Explicit CoreAudio mute (never toggle keystrokes which unmute an already muted system)
            using var enumerator = new MMDeviceEnumerator();
            using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            if (device?.AudioEndpointVolume != null)
            {
                _previousMuteState = device.AudioEndpointVolume.Mute;
                device.AudioEndpointVolume.Mute = true;
                _wasVolumeMuted = true;
                Messages.Enqueue("[Settings] Volume muted for test.");
            }
        }
        catch (Exception ex)
        {
            Messages.Enqueue($"[Settings] Could not mute volume: {ex.Message}");
        }
    }

    public void UnmuteSystemVolume()
    {
        if (!_wasVolumeMuted || !OperatingSystem.IsWindows())
            return;

        try
        {
            using var enumerator = new MMDeviceEnumerator();
            using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            if (device?.AudioEndpointVolume != null)
            {
                device.AudioEndpointVolume.Mute = _previousMuteState;
            }
            _wasVolumeMuted = false;
            Messages.Enqueue("[Settings] Volume restored.");
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[SystemSettingsManager] Unmute volume failed: {ex.Message}"); }
    }

    public string RunPowercfgQuery(string arguments)
    {
        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "powercfg",
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true
            };
            using var proc = System.Diagnostics.Process.Start(psi);
            if (proc != null)
            {
                var output = proc.StandardOutput.ReadToEnd();
                if (!proc.WaitForExit(3000))
                {
                    try { proc.Kill(entireProcessTree: true); } catch { /* ignore */ }
                    return "";
                }
                return output;
            }
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[SystemSettingsManager] powercfg query failed: {ex.Message}"); }
        return "";
    }

    public int ParseDcTimeoutMinutes(string powercfgOutput, int fallback)
    {
        if (string.IsNullOrWhiteSpace(powercfgOutput))
            return fallback;

        try
        {
            // Language-agnostic: powercfg /query outputs AC Power Setting Index then DC Power Setting Index
            // as hex values (e.g. ": 0x00000384") regardless of Windows display language.
            var enMatch = Regex.Match(
                powercfgOutput,
                @"Current DC Power Setting Index:\s*0x([0-9a-fA-F]+)",
                RegexOptions.IgnoreCase);
            if (enMatch.Success)
            {
                var seconds = Convert.ToInt32(enMatch.Groups[1].Value, 16);
                return seconds / 60;
            }

            var hexMatches = Regex.Matches(powercfgOutput, @":\s*0x([0-9a-fA-F]+)");
            if (hexMatches.Count >= 2)
            {
                var seconds = Convert.ToInt32(hexMatches[^1].Groups[1].Value, 16);
                return seconds / 60;
            }
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[SystemSettingsManager] Parse DC timeout failed: {ex.Message}"); }
        return fallback;
    }
}
