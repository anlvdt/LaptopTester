namespace LaptopTesterPro.Core.Services;

public interface IAppDataPathResolver
{
    string GetWritableDataDirectory();
    string GetSettingsFilePath();
    string GetHistoryDirectory();
    string GetLogsDirectory();
    string GetReportsDirectory();
    bool IsReadOnlyMode { get; }
}

public sealed class AppDataPathResolver : IAppDataPathResolver
{
    private const string AppFolderName = "LaptopTesterPro";

    public static IAppDataPathResolver Current { get; internal set; } = new AppDataPathResolver();

    private readonly string _exeDir;
    private readonly string _localAppDataDir;
    private readonly string _tempDir;
    private readonly Func<string, bool> _isWritable;
    private readonly bool _useFilesystemDirs;
    private readonly Lazy<(string DataDir, bool IsPortable, bool IsReadOnly)> _dataResolution;
    private readonly Lazy<string> _logsDir;
    private readonly Lazy<string> _reportsDir;

    public AppDataPathResolver(
        string? exeDirectory = null,
        string? localAppDataDirectory = null,
        string? tempDirectory = null,
        Func<string, bool>? writabilityProbe = null)
    {
        _exeDir = !string.IsNullOrWhiteSpace(exeDirectory)
            ? exeDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            : WindowsWinPeProbe.ResolveExecutableDirectory();

        _localAppDataDir = localAppDataDirectory ?? SafeGetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        _tempDir = tempDirectory ?? SafeGetTempPath();

        _useFilesystemDirs = writabilityProbe == null;
        _isWritable = writabilityProbe ?? ProbeDirectoryWritable;

        _dataResolution = new Lazy<(string, bool, bool)>(ResolveDataDirectory, LazyThreadSafetyMode.ExecutionAndPublication);
        _logsDir = new Lazy<string>(ResolveLogsDirectory, LazyThreadSafetyMode.ExecutionAndPublication);
        _reportsDir = new Lazy<string>(ResolveReportsDirectory, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public bool IsReadOnlyMode => _dataResolution.Value.IsReadOnly;

    public string GetWritableDataDirectory() => _dataResolution.Value.DataDir;

    public string GetSettingsFilePath()
    {
        var dataDir = GetWritableDataDirectory();
        return string.IsNullOrEmpty(dataDir)
            ? string.Empty
            : Path.Combine(dataDir, "settings.json");
    }

    public string GetHistoryDirectory()
    {
        var dataDir = GetWritableDataDirectory();
        if (string.IsNullOrEmpty(dataDir))
            return string.Empty;

        var historyDir = Path.Combine(dataDir, "History");
        if (_useFilesystemDirs)
            TryCreateDirectory(historyDir);
        return historyDir;
    }

    public string GetLogsDirectory() => _logsDir.Value;

    public string GetReportsDirectory() => _reportsDir.Value;

    private (string DataDir, bool IsPortable, bool IsReadOnly) ResolveDataDirectory()
    {
        // 1. Portable USB / WinPE mode: <ExeDir>\Data when writable
        if (!string.IsNullOrWhiteSpace(_exeDir))
        {
            var portableData = Path.Combine(_exeDir, "Data");
            if (SafeProbe(portableData))
                return (portableData, IsPortable: true, IsReadOnly: false);
        }

        // 2. Standard Windows: %LOCALAPPDATA%\LaptopTesterPro
        if (!string.IsNullOrWhiteSpace(_localAppDataDir))
        {
            var localData = Path.Combine(_localAppDataDir, AppFolderName);
            if (SafeProbe(localData))
                return (localData, IsPortable: false, IsReadOnly: false);
        }

        // 3. WinPE RAM-disk temp fallback: %TEMP%\LaptopTesterPro
        if (!string.IsNullOrWhiteSpace(_tempDir))
        {
            var tempData = Path.Combine(_tempDir, AppFolderName);
            if (SafeProbe(tempData))
                return (tempData, IsPortable: false, IsReadOnly: false);
        }

        // 4. Read-only ISO/CD or locked-down media: safe in-memory no-op mode
        return (string.Empty, IsPortable: false, IsReadOnly: true);
    }

    private string ResolveLogsDirectory()
    {
        // Prefer <ExeDir>\logs alongside executable when writable (portable USB + diagnostics)
        if (!string.IsNullOrWhiteSpace(_exeDir))
        {
            var exeLogs = Path.Combine(_exeDir, "logs");
            if (SafeProbe(exeLogs))
                return exeLogs;
        }

        var dataDir = GetWritableDataDirectory();
        if (string.IsNullOrEmpty(dataDir))
            return string.Empty;

        var dataLogs = Path.Combine(dataDir, "logs");
        if (_useFilesystemDirs)
            TryCreateDirectory(dataLogs);
        return dataLogs;
    }

    private string ResolveReportsDirectory()
    {
        var (dataDir, isPortable, isReadOnly) = _dataResolution.Value;

        // In portable mode (or whenever <ExeDir>\Reports is writable), keep Reports alongside the exe
        if (isPortable && !string.IsNullOrWhiteSpace(_exeDir))
        {
            var exeReports = Path.Combine(_exeDir, "Reports");
            if (SafeProbe(exeReports))
                return exeReports;
        }

        if (isReadOnly || string.IsNullOrEmpty(dataDir))
            return string.Empty;

        var fallbackReports = Path.Combine(dataDir, "Reports");
        if (_useFilesystemDirs)
            TryCreateDirectory(fallbackReports);
        return fallbackReports;
    }

    private bool SafeProbe(string dir)
    {
        try
        {
            return _isWritable(dir);
        }
        catch
        {
            return false;
        }
    }

    internal static bool ProbeDirectoryWritable(string dir)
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

    public static bool TryCreateDirectory(string dir)
    {
        if (string.IsNullOrWhiteSpace(dir))
            return false;

        try
        {
            Directory.CreateDirectory(dir);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string SafeGetFolderPath(Environment.SpecialFolder folder)
    {
        try
        {
            return Environment.GetFolderPath(folder);
        }
        catch
        {
            return string.Empty;
        }
    }

    private static string SafeGetTempPath()
    {
        try
        {
            return Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch
        {
            return string.Empty;
        }
    }
}
