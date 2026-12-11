using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace LaptopTesterPro.Core.Services;

public sealed record WinPeCapabilities(
    bool HasWmi,
    bool HasAudio,
    bool HasShell,
    bool HasDwm,
    bool HasNetwork);

public interface IWinPeProbe
{
    bool HasMiniNtRegistryKey();
    string GetSystemRoot();
    bool IsReadOnlyMedia();
    bool IsDirectoryWritable(string dir);
    bool IsIconFontInstalled();
    bool IsSymbolFontInstalled() => HasFont("Segoe UI Symbol");
    bool IsEmojiFontInstalled() => HasFont("Segoe UI Emoji");
    bool HasFont(string familyName);
    WinPeCapabilities ProbeCapabilities();
}

public interface IWinPeEnvironment
{
    bool IsWinPe { get; }
    string SystemDrive { get; }
    bool IsReadOnlyMedia { get; }
    bool IsIconFontInstalled { get; }
    bool IsSymbolFontInstalled => true;
    bool IsEmojiFontInstalled => true;
    WinPeCapabilities Capabilities { get; }
}

public sealed class WindowsWinPeProbe : IWinPeProbe
{
    private readonly string _mediaDirectory;

    public WindowsWinPeProbe(string? mediaDirectory = null)
    {
        _mediaDirectory = !string.IsNullOrWhiteSpace(mediaDirectory)
            ? mediaDirectory
            : ResolveExecutableDirectory();
    }

    internal static string ResolveExecutableDirectory()
    {
        try
        {
            var exePath = Environment.ProcessPath;
            var dir = Path.GetDirectoryName(exePath);
            if (!string.IsNullOrWhiteSpace(dir))
                return dir;
        }
        catch
        {
            // Ignore process path resolution failure
        }

        return AppContext.BaseDirectory.TrimEnd(
            Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    public bool HasMiniNtRegistryKey()
    {
        if (!OperatingSystem.IsWindows())
            return false;

        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\MiniNT");
            return key != null;
        }
        catch
        {
            return false;
        }
    }

    public string GetSystemRoot()
    {
        try
        {
            var sysRoot = Environment.GetEnvironmentVariable("SystemRoot");
            if (!string.IsNullOrWhiteSpace(sysRoot))
                return sysRoot;

            var winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            if (!string.IsNullOrWhiteSpace(winDir))
                return winDir;
        }
        catch
        {
            // Ignore environment query failures
        }

        return @"C:\Windows";
    }

    public bool IsReadOnlyMedia()
    {
        try
        {
            var root = Path.GetPathRoot(_mediaDirectory);
            if (!string.IsNullOrWhiteSpace(root))
            {
                var drive = new DriveInfo(root);
                if (drive.DriveType == DriveType.CDRom)
                    return true;
            }
        }
        catch
        {
            // Fall through to write probe
        }

        return !IsDirectoryWritable(_mediaDirectory);
    }

    public bool IsDirectoryWritable(string dir)
    {
        if (string.IsNullOrWhiteSpace(dir))
            return false;

        try
        {
            Directory.CreateDirectory(dir);
            var probePath = Path.Combine(dir, $".write_probe_{Environment.ProcessId}_{Guid.NewGuid():N}");
            File.WriteAllText(probePath, "1");
            File.Delete(probePath);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public bool IsIconFontInstalled() => HasFont("Segoe MDL2 Assets");

    public bool IsSymbolFontInstalled() => HasFont("Segoe UI Symbol");

    public bool IsEmojiFontInstalled() => HasFont("Segoe UI Emoji");

    public bool HasFont(string familyName)
    {
        if (string.IsNullOrWhiteSpace(familyName))
            return false;

        if (!OperatingSystem.IsWindows())
            return false;

        try
        {
            var sysRoot = GetSystemRoot();
            var fontsDir = Path.Combine(sysRoot, "Fonts");

            string? knownFontFile = null;
            if (familyName.Contains("Segoe MDL2 Assets", StringComparison.OrdinalIgnoreCase))
                knownFontFile = "segmdl2.ttf";
            else if (familyName.Contains("Segoe UI Symbol", StringComparison.OrdinalIgnoreCase))
                knownFontFile = "seguisym.ttf";
            else if (familyName.Contains("Segoe UI Emoji", StringComparison.OrdinalIgnoreCase))
                knownFontFile = "seguiemj.ttf";

            if (knownFontFile != null)
            {
                if (File.Exists(Path.Combine(fontsDir, knownFontFile)))
                    return true;
            }

            using var key = Registry.LocalMachine.OpenSubKey(
                @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Fonts");
            if (key != null)
            {
                foreach (var valueName in key.GetValueNames())
                {
                    if (!valueName.Contains(familyName, StringComparison.OrdinalIgnoreCase))
                        continue;

                    var val = key.GetValue(valueName) as string;
                    if (string.IsNullOrWhiteSpace(val))
                        continue;

                    var fontPath = Path.IsPathRooted(val) ? val : Path.Combine(fontsDir, val);
                    if (File.Exists(fontPath))
                        return true;
                }
            }
        }
        catch
        {
            // Registry / filesystem access failed
        }

        return false;
    }

    public WinPeCapabilities ProbeCapabilities()
    {
        return new WinPeCapabilities(
            HasWmi: ProbeWmi(),
            HasAudio: ProbeAudio(),
            HasShell: ProbeShell(),
            HasDwm: ProbeDwm(),
            HasNetwork: ProbeNetwork());
    }

    private static bool ProbeWmi()
    {
        return NativeWmiClient.CanConnect(@"root\CIMV2");
    }

    [DllImport("winmm.dll")]
    private static extern int waveOutGetNumDevs();

    private static bool ProbeAudio()
    {
        if (!OperatingSystem.IsWindows())
            return false;

        try
        {
            return waveOutGetNumDevs() > 0;
        }
        catch
        {
            return false;
        }
    }

    private bool ProbeShell()
    {
        try
        {
            var explorerPath = Path.Combine(GetSystemRoot(), "explorer.exe");
            return File.Exists(explorerPath);
        }
        catch
        {
            return false;
        }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmIsCompositionEnabled([MarshalAs(UnmanagedType.Bool)] out bool enabled);

    private static bool ProbeDwm()
    {
        if (!OperatingSystem.IsWindows())
            return false;

        try
        {
            return DwmIsCompositionEnabled(out var enabled) == 0 && enabled;
        }
        catch
        {
            return false;
        }
    }

    private static bool ProbeNetwork()
    {
        try
        {
            return NetworkInterface.GetIsNetworkAvailable();
        }
        catch
        {
            return false;
        }
    }
}

public sealed class WinPeEnvironment : IWinPeEnvironment
{
    public static IWinPeEnvironment Current { get; internal set; } = new WinPeEnvironment();

    private readonly Lazy<WinPeCapabilities> _capabilities;

    public bool IsWinPe { get; }
    public string SystemDrive { get; }
    public bool IsReadOnlyMedia { get; }
    public bool IsIconFontInstalled { get; }
    public bool IsSymbolFontInstalled { get; }
    public bool IsEmojiFontInstalled { get; }
    public WinPeCapabilities Capabilities => _capabilities.Value;

    public WinPeEnvironment(IWinPeProbe? probe = null)
    {
        var activeProbe = probe ?? new WindowsWinPeProbe();

        var systemRoot = SafeCall(() => activeProbe.GetSystemRoot(), @"C:\Windows") ?? @"C:\Windows";
        var hasMiniNt = SafeCall(() => activeProbe.HasMiniNtRegistryKey(), false);

        IsWinPe = hasMiniNt
                  || systemRoot.StartsWith(@"X:\Windows", StringComparison.OrdinalIgnoreCase)
                  || systemRoot.StartsWith("X:/Windows", StringComparison.OrdinalIgnoreCase);

        SystemDrive = ExtractSystemDrive(systemRoot);
        IsReadOnlyMedia = SafeCall(() => activeProbe.IsReadOnlyMedia(), false);
        IsIconFontInstalled = SafeCall(() => activeProbe.IsIconFontInstalled(), !IsWinPe);
        IsSymbolFontInstalled = SafeCall(() => activeProbe.IsSymbolFontInstalled(), !IsWinPe);
        IsEmojiFontInstalled = SafeCall(() => activeProbe.IsEmojiFontInstalled(), !IsWinPe);
        _capabilities = new Lazy<WinPeCapabilities>(
            () => SafeCall(() => activeProbe.ProbeCapabilities(), new WinPeCapabilities(false, false, false, false, false))
                  ?? new WinPeCapabilities(false, false, false, false, false),
            LazyThreadSafetyMode.ExecutionAndPublication);
    }

    internal static string ExtractSystemDrive(string? systemRoot)
    {
        if (string.IsNullOrWhiteSpace(systemRoot))
            return "C:";

        var trimmed = systemRoot.Trim();
        if (trimmed.Length >= 2 && trimmed[1] == ':')
            return char.ToUpperInvariant(trimmed[0]) + ":";

        return "C:";
    }

    private static T SafeCall<T>(Func<T> fn, T fallback)
    {
        try
        {
            return fn();
        }
        catch
        {
            return fallback;
        }
    }
}
