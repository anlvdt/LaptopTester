using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.Win32;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Read-only audit of Windows autostart entries: HKCU/HKLM Run &amp; RunOnce, Startup folders,
/// third-party logon/boot Scheduled Tasks, and third-party auto-start Services.
/// Risk scoring is heuristic only (temp paths, script extensions, known-safe Microsoft paths).
/// </summary>
public class StartupAuditService : IStartupAuditService
{
    private readonly IWmiService? _wmiService;

    public StartupAuditService(IWmiService? wmiService = null)
    {
        _wmiService = wmiService;
    }

    private static readonly string[] RunKeyPaths =
    [
        @"Software\Microsoft\Windows\CurrentVersion\Run",
        @"Software\Microsoft\Windows\CurrentVersion\RunOnce"
    ];

    private static readonly string[] HklmWowRunPaths =
    [
        @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run",
        @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\RunOnce"
    ];

    public async Task<StartupAuditReport> AnalyzeAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            var localItemsTask = Task.Run(() =>
            {
                var localItems = new List<StartupAuditItem>();
                CollectRegistryHive(Registry.CurrentUser, RunKeyPaths, isHkcu: true, localItems, cancellationToken);
                CollectRegistryHive(Registry.LocalMachine, RunKeyPaths, isHkcu: false, localItems, cancellationToken);
                CollectRegistryHive(Registry.LocalMachine, HklmWowRunPaths, isHkcu: false, localItems, cancellationToken, wow64: true);
                CollectStartupFolder(Environment.SpecialFolder.Startup, StartupLocationKind.UserStartupFolder, localItems, cancellationToken);
                CollectStartupFolder(Environment.SpecialFolder.CommonStartup, StartupLocationKind.CommonStartupFolder, localItems, cancellationToken);
                CollectScheduledTasks(localItems, cancellationToken);
                return localItems;
            }, cancellationToken);

            var serviceItems = new List<StartupAuditItem>();
            var servicesTask = CollectServicesAsync(serviceItems, cancellationToken);

            await Task.WhenAll(localItemsTask, servicesTask).ConfigureAwait(false);
            var items = await localItemsTask.ConfigureAwait(false);
            items.AddRange(serviceItems);

            cancellationToken.ThrowIfCancellationRequested();

            // Stable order: medium risk first, then name
            var ordered = items
                .OrderByDescending(i => i.RiskHint)
                .ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var medium = ordered.Count(i => i.RiskHint == StartupRiskHint.Medium);
            var low = ordered.Count(i => i.RiskHint == StartupRiskHint.Low);
            var unknown = ordered.Count(i => i.RiskHint == StartupRiskHint.Unknown);
            var score = CalculateHealthScore(ordered.Count, medium, unknown);

            return new StartupAuditReport(
                TotalItems: ordered.Count,
                MediumRiskCount: medium,
                LowRiskCount: low,
                UnknownRiskCount: unknown,
                HealthScore: score,
                Verdict: GetVerdict(score, medium),
                Items: ordered,
                ScannedAt: DateTime.Now,
                Error: null
            );
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[StartupAuditService] Scan failed: {ex.Message}");
            return StartupAuditReport.Empty(error: ex.Message);
        }
    }

    private static void CollectRegistryHive(
        RegistryKey hive,
        string[] subKeyPaths,
        bool isHkcu,
        List<StartupAuditItem> items,
        CancellationToken ct,
        bool wow64 = false)
    {
        foreach (var subPath in subKeyPaths)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                using var key = hive.OpenSubKey(subPath, writable: false);
                if (key is null)
                    continue;

                var location = ResolveRegistryLocation(isHkcu, subPath, wow64);
                var label = FormatLocationLabel(location);

                foreach (var valueName in key.GetValueNames())
                {
                    ct.ThrowIfCancellationRequested();
                    if (string.IsNullOrWhiteSpace(valueName))
                        continue;

                    var raw = key.GetValue(valueName);
                    var command = raw?.ToString() ?? "";
                    if (string.IsNullOrWhiteSpace(command))
                        continue;

                    var (risk, reason) = EvaluateRisk(valueName, command, location);
                    items.Add(new StartupAuditItem(
                        Name: valueName.Trim(),
                        Command: command.Trim(),
                        Location: location,
                        LocationLabel: label,
                        RiskHint: risk,
                        RiskReason: reason
                    ));
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Access denied / missing key — skip silently (read-only audit)
                System.Diagnostics.Debug.WriteLine($"[StartupAuditService] Registry {subPath}: {ex.Message}");
            }
        }
    }

    private static void CollectStartupFolder(
        Environment.SpecialFolder folder,
        StartupLocationKind location,
        List<StartupAuditItem> items,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        string path;
        try
        {
            path = Environment.GetFolderPath(folder);
        }
        catch
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
            return;

        var label = FormatLocationLabel(location);

        try
        {
            foreach (var file in Directory.EnumerateFiles(path))
            {
                ct.ThrowIfCancellationRequested();
                var name = Path.GetFileNameWithoutExtension(file);
                if (string.IsNullOrWhiteSpace(name))
                    name = Path.GetFileName(file);

                // Skip desktop.ini noise
                if (name.Equals("desktop", StringComparison.OrdinalIgnoreCase) ||
                    file.EndsWith("desktop.ini", StringComparison.OrdinalIgnoreCase))
                    continue;

                var (risk, reason) = EvaluateRisk(name, file, location);
                items.Add(new StartupAuditItem(
                    Name: name,
                    Command: file,
                    Location: location,
                    LocationLabel: label,
                    RiskHint: risk,
                    RiskReason: reason
                ));
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            System.Diagnostics.Debug.WriteLine($"[StartupAuditService] Folder {path}: {ex.Message}");
        }
    }

    /// <summary>
    /// Scan third-party logon/boot Scheduled Tasks under %SystemRoot%\System32\Tasks.
    /// Tasks in the Microsoft\ subtree (Windows' own tasks) are skipped to keep the
    /// report focused on what a used-laptop buyer would care about. Read-only.
    /// </summary>
    private static void CollectScheduledTasks(List<StartupAuditItem> items, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        string tasksRoot;
        try
        {
            var sysRoot = Environment.GetFolderPath(Environment.SpecialFolder.System); // ...\System32
            tasksRoot = Path.Combine(sysRoot, "Tasks");
        }
        catch
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(tasksRoot) || !Directory.Exists(tasksRoot))
            return;

        var label = FormatLocationLabel(StartupLocationKind.ScheduledTask);

        IEnumerable<string> files;
        try
        {
            files = Directory.EnumerateFiles(tasksRoot, "*", new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true
            });
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            System.Diagnostics.Debug.WriteLine($"[StartupAuditService] Tasks enumerate: {ex.Message}");
            return;
        }

        foreach (var file in files)
        {
            ct.ThrowIfCancellationRequested();

            // Task folder relative to the Tasks root, e.g. "Microsoft\Windows\...".
            string relativeFolder;
            try
            {
                var rel = Path.GetRelativePath(tasksRoot, file);
                relativeFolder = Path.GetDirectoryName(rel) ?? "";
            }
            catch
            {
                relativeFolder = "";
            }

            if (IsMicrosoftTaskFolder(relativeFolder))
                continue;

            string xml;
            try
            {
                xml = File.ReadAllText(file);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // ACL-restricted task file — skip silently (read-only audit)
                System.Diagnostics.Debug.WriteLine($"[StartupAuditService] Task read {file}: {ex.Message}");
                continue;
            }

            var parsed = ParseScheduledTask(xml);
            if (parsed is not { IsAutoStart: true })
                continue;

            var taskName = Path.GetFileName(file);
            var command = parsed.Command;
            if (string.IsNullOrWhiteSpace(command))
                continue;

            var (risk, reason) = EvaluateRisk(taskName, command, StartupLocationKind.ScheduledTask);
            items.Add(new StartupAuditItem(
                Name: taskName,
                Command: command.Trim(),
                Location: StartupLocationKind.ScheduledTask,
                LocationLabel: label,
                RiskHint: risk,
                RiskReason: reason
            ));
        }
    }

    /// <summary>
    /// Scan auto-start Windows Services that are NOT part of Windows itself
    /// (their image path is outside \Windows\). Requires WMI; no-op when unavailable.
    /// </summary>
    private async Task CollectServicesAsync(List<StartupAuditItem> items, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (_wmiService is null)
            return;

        List<Dictionary<string, object?>> rows;
        try
        {
            rows = await _wmiService.QueryAsync(
                "SELECT Name, DisplayName, PathName, StartMode FROM Win32_Service WHERE StartMode = 'Auto'")
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            System.Diagnostics.Debug.WriteLine($"[StartupAuditService] Services WMI: {ex.Message}");
            return;
        }

        var label = FormatLocationLabel(StartupLocationKind.WindowsService);

        foreach (var row in rows)
        {
            ct.ThrowIfCancellationRequested();

            var pathName = row.TryGetValue("PathName", out var p) ? p?.ToString() ?? "" : "";
            var exe = ExtractServiceExecutable(pathName);
            if (!ShouldIncludeService(exe))
                continue;

            var displayName = row.TryGetValue("DisplayName", out var d) ? d?.ToString() : null;
            var name = row.TryGetValue("Name", out var n) ? n?.ToString() : null;
            var label2 = !string.IsNullOrWhiteSpace(displayName) ? displayName! : (name ?? "Service");

            var (risk, reason) = EvaluateRisk(label2, pathName, StartupLocationKind.WindowsService);
            items.Add(new StartupAuditItem(
                Name: label2,
                Command: pathName.Trim(),
                Location: StartupLocationKind.WindowsService,
                LocationLabel: label,
                RiskHint: risk,
                RiskReason: reason
            ));
        }
    }

    /// <summary>Result of parsing a Task Scheduler XML definition.</summary>
    internal sealed record ScheduledTaskInfo(bool IsAutoStart, string Command);

    /// <summary>
    /// Parse a Task Scheduler XML. Returns whether the task is enabled and has a
    /// Logon or Boot trigger, plus the first Exec action's command. Namespace-agnostic
    /// (matches by local element name) so it works regardless of the XML's namespace.
    /// </summary>
    internal static ScheduledTaskInfo? ParseScheduledTask(string xml)
    {
        if (string.IsNullOrWhiteSpace(xml))
            return null;

        XDocument doc;
        try
        {
            doc = XDocument.Parse(xml);
        }
        catch
        {
            return null;
        }

        bool IsEnabled(XElement el)
        {
            var e = el.Elements().FirstOrDefault(x => x.Name.LocalName == "Enabled");
            return e is null || !string.Equals(e.Value.Trim(), "false", StringComparison.OrdinalIgnoreCase);
        }

        // Task-level Enabled (under Settings) — if explicitly false, treat as inactive.
        var settings = doc.Descendants().FirstOrDefault(x => x.Name.LocalName == "Settings");
        if (settings is not null)
        {
            var taskEnabled = settings.Elements().FirstOrDefault(x => x.Name.LocalName == "Enabled");
            if (taskEnabled is not null && string.Equals(taskEnabled.Value.Trim(), "false", StringComparison.OrdinalIgnoreCase))
                return new ScheduledTaskInfo(false, "");
        }

        var triggers = doc.Descendants().FirstOrDefault(x => x.Name.LocalName == "Triggers");
        var hasAutoStartTrigger = triggers is not null && triggers.Elements().Any(t =>
            (t.Name.LocalName is "LogonTrigger" or "BootTrigger") && IsEnabled(t));

        var command = doc.Descendants()
            .FirstOrDefault(x => x.Name.LocalName == "Exec")
            ?.Elements().FirstOrDefault(x => x.Name.LocalName == "Command")
            ?.Value.Trim() ?? "";

        // Include Arguments so the risk heuristic can see script-host invocations.
        var arguments = doc.Descendants()
            .FirstOrDefault(x => x.Name.LocalName == "Exec")
            ?.Elements().FirstOrDefault(x => x.Name.LocalName == "Arguments")
            ?.Value.Trim() ?? "";

        var full = string.IsNullOrEmpty(arguments) ? command : $"{command} {arguments}";
        return new ScheduledTaskInfo(hasAutoStartTrigger, full);
    }

    /// <summary>Task folders under Microsoft\ are Windows' own tasks — excluded.</summary>
    internal static bool IsMicrosoftTaskFolder(string relativeFolder) =>
        !string.IsNullOrEmpty(relativeFolder) &&
        relativeFolder.TrimStart('\\', '/').StartsWith("Microsoft", StringComparison.OrdinalIgnoreCase);

    /// <summary>Extract the executable path from a service ImagePath / PathName string.</summary>
    internal static string ExtractServiceExecutable(string pathName)
    {
        if (string.IsNullOrWhiteSpace(pathName))
            return "";

        var s = Environment.ExpandEnvironmentVariables(pathName.Trim());
        if (s.StartsWith('"'))
        {
            var end = s.IndexOf('"', 1);
            if (end > 1)
                return s[1..end];
        }

        // svchost-style services have no distinct exe of interest; take up to first space.
        var space = s.IndexOf(' ');
        return space > 0 ? s[..space] : s;
    }

    /// <summary>
    /// Third-party services only: image path outside \Windows\ (and not svchost),
    /// so the report surfaces installed/OEM/bloat services rather than Windows itself.
    /// </summary>
    internal static bool ShouldIncludeService(string exePath)
    {
        if (string.IsNullOrWhiteSpace(exePath))
            return false;

        var lower = exePath.ToLowerInvariant();
        if (lower.Contains(@"\windows\", StringComparison.Ordinal))
            return false;
        if (lower.EndsWith("svchost.exe", StringComparison.Ordinal))
            return false;

        return true;
    }

    internal static StartupLocationKind ResolveRegistryLocation(bool isHkcu, string subPath, bool wow64)
    {
        var isRunOnce = subPath.Contains("RunOnce", StringComparison.OrdinalIgnoreCase);
        if (isHkcu)
            return isRunOnce ? StartupLocationKind.HkcuRunOnce : StartupLocationKind.HkcuRun;
        if (wow64)
            return isRunOnce ? StartupLocationKind.HklmRunOnceWow64 : StartupLocationKind.HklmRunWow64;
        return isRunOnce ? StartupLocationKind.HklmRunOnce : StartupLocationKind.HklmRun;
    }

    internal static string FormatLocationLabel(StartupLocationKind location) => location switch
    {
        StartupLocationKind.HkcuRun => "HKCU\\…\\Run",
        StartupLocationKind.HkcuRunOnce => "HKCU\\…\\RunOnce",
        StartupLocationKind.HklmRun => "HKLM\\…\\Run",
        StartupLocationKind.HklmRunOnce => "HKLM\\…\\RunOnce",
        StartupLocationKind.HklmRunWow64 => "HKLM\\WOW6432Node\\…\\Run",
        StartupLocationKind.HklmRunOnceWow64 => "HKLM\\WOW6432Node\\…\\RunOnce",
        StartupLocationKind.UserStartupFolder => "Startup folder (user)",
        StartupLocationKind.CommonStartupFolder => "Startup folder (common)",
        StartupLocationKind.ScheduledTask => "Scheduled Task (logon/boot)",
        StartupLocationKind.WindowsService => "Auto-start Service",
        _ => "Unknown"
    };

    /// <summary>
    /// Heuristic risk: Low for known-safe Microsoft/Windows paths; Medium for temp/scripty locations;
    /// Unknown otherwise.
    /// </summary>
    internal static (StartupRiskHint Risk, string Reason) EvaluateRisk(
        string name,
        string command,
        StartupLocationKind location)
    {
        var cmd = command ?? "";
        var expandedRaw = Environment.ExpandEnvironmentVariables(cmd).Trim();
        var lower = expandedRaw.ToLowerInvariant();
        var nameLower = (name ?? "").ToLowerInvariant();

        // Medium: temp / download-ish paths
        if (ContainsAny(lower,
                @"\temp\", @"\tmp\", "%temp%", "%tmp%",
                @"\appdata\local\temp", @"\downloads\",
                @"\users\public\"))
        {
            return (StartupRiskHint.Medium, "Runs from a temporary or download-like path");
        }

        var (filePart, argsPart) = SplitCommandAndArgs(expandedRaw);
        var filePartLower = filePart.ToLowerInvariant();
        var exeName = string.IsNullOrEmpty(filePartLower) ? "" : Path.GetFileName(filePartLower);
        var argsLower = argsPart.ToLowerInvariant();

        // Medium: script / dual-extension / LOLBin suspicious launchers
        // Note: check before IsKnownSafePath so System32 LOLBins (cmd.exe /c, powershell -enc,
        // rundll32, regsvr32, mshta, wscript) cannot hide behind \Windows\System32\.
        if (EndsWithAny(filePartLower, ".vbs", ".vbe", ".js", ".jse", ".wsf", ".wsh", ".bat", ".cmd", ".ps1", ".scr", ".hta") ||
            EndsWithAny(lower, ".vbs", ".vbe", ".js", ".jse", ".wsf", ".wsh", ".bat", ".cmd", ".ps1", ".scr", ".hta") ||
            (lower.Contains("powershell", StringComparison.Ordinal) && lower.Contains("-enc", StringComparison.Ordinal)) ||
            lower.Contains("mshta", StringComparison.Ordinal) ||
            lower.Contains("wscript", StringComparison.Ordinal) ||
            lower.Contains("cscript", StringComparison.Ordinal) ||
            IsSuspiciousLolBinInvocation(exeName, argsLower))
        {
            return (StartupRiskHint.Medium, "Script, LOLBin, or script-host launcher");
        }

        // Medium: deceptive double extension (e.g. invoice.pdf.exe, photo.jpg.exe),
        // NOT legitimate versioned/namespaced executables like Microsoft.Edge.WebView2.exe.
        if (!string.IsNullOrEmpty(filePart) && HasDeceptiveDoubleExtension(Path.GetFileName(filePart)))
        {
            return (StartupRiskHint.Medium, "Double-extension executable name");
        }

        // Low: well-known Microsoft / Windows locations
        if (IsKnownSafePath(lower) || IsKnownSafeName(nameLower))
            return (StartupRiskHint.Low, "Known Microsoft / system path or name");

        // Low: Program Files under major vendors often OK for shop scan (still not a guarantee)
        if (lower.Contains(@"\program files", StringComparison.Ordinal) ||
            lower.Contains(@"\program files (x86)", StringComparison.Ordinal))
        {
            return (StartupRiskHint.Low, "Installed under Program Files");
        }

        return (StartupRiskHint.Unknown, "Unrecognized path — review manually");
    }

    private static (string ExePath, string Args) SplitCommandAndArgs(string command)
    {
        if (string.IsNullOrWhiteSpace(command))
            return ("", "");

        var s = command.Trim();
        if (s.StartsWith('"'))
        {
            var end = s.IndexOf('"', 1);
            if (end > 1)
            {
                var exe = s[1..end];
                var args = end + 1 < s.Length ? s[(end + 1)..].Trim() : "";
                return (exe, args);
            }
        }

        // Unquoted paths with spaces (e.g. C:\Program Files\PowerShell\7\pwsh.exe -Command ...)
        var extMatch = Regex.Match(
            s,
            @"^(.+?\.(?:exe|com|bat|cmd|ps1|vbs|vbe|js|jse|wsf|wsh|scr|hta|msi))(?=\s|$)",
            RegexOptions.IgnoreCase);
        if (extMatch.Success)
        {
            var exe = extMatch.Groups[1].Value;
            var args = exe.Length < s.Length ? s[exe.Length..].Trim() : "";
            return (exe, args);
        }

        var space = s.IndexOf(' ');
        return space > 0
            ? (s[..space], s[(space + 1)..].Trim())
            : (s, "");
    }

    private static bool IsSuspiciousLolBinInvocation(string exeName, string argsLower)
    {
        if (string.IsNullOrEmpty(exeName))
            return false;

        bool hasUrlOrUnc = Regex.IsMatch(argsLower, @"\b(?:https?|ftp)://", RegexOptions.IgnoreCase) ||
                           argsLower.Contains(@"\\", StringComparison.Ordinal);
        bool hasUserOrWritablePath = ContainsAny(argsLower,
            @"\appdata\", @"\programdata\", @"\users\",
            "%appdata%", "%localappdata%", "%userprofile%", "%programdata%", "%public%");
        bool hasNonSystemDrivePath = argsLower.Contains(@":\", StringComparison.Ordinal) &&
                                     !argsLower.Contains(@"\windows\", StringComparison.Ordinal) &&
                                     !argsLower.Contains(@"\program files", StringComparison.Ordinal);
        bool hasScriptExt = ContainsAny(argsLower,
            ".vbs", ".vbe", ".js", ".jse", ".wsf", ".wsh", ".bat", ".cmd", ".ps1", ".hta", ".sct");

        if (exeName is "mshta.exe" or "mshta" or "wscript.exe" or "wscript" or "cscript.exe" or "cscript")
            return true;

        if (exeName is "powershell.exe" or "powershell" or "pwsh.exe" or "pwsh")
        {
            // Bare shell in autostart or any flag/cmdlet invocation (including quoted flags like "-Command")
            if (string.IsNullOrWhiteSpace(argsLower))
                return true;

            return Regex.IsMatch(argsLower, @"(?:^|\s|[""'])-(?:e|en|ec|enc|encodedcommand|c|command|f|file|w|windowstyle|nop|noprofile|noni|noninteractive|ep|executionpolicy)\b", RegexOptions.IgnoreCase) ||
                   Regex.IsMatch(argsLower, @"\b(?:iex|irm|iwr|invoke-\w+|start-process|start-bitstransfer|downloadstring|downloadfile|frombase64string)\b", RegexOptions.IgnoreCase) ||
                   argsLower.Contains("net.webclient", StringComparison.Ordinal) ||
                   hasUrlOrUnc || hasUserOrWritablePath || hasNonSystemDrivePath || hasScriptExt;
        }

        if (exeName is "cmd.exe" or "cmd")
        {
            // Bare cmd.exe in autostart, /c /k /r (with or without space, e.g. /cecho), chaining, or LOLBins
            if (string.IsNullOrWhiteSpace(argsLower))
                return true;

            return Regex.IsMatch(argsLower, @"(?:^|\s)/[ckr]", RegexOptions.IgnoreCase) ||
                   ContainsAny(argsLower, "&&", "||", "|", "powershell", "pwsh", "mshta", "rundll32",
                       "regsvr32", "certutil", "bitsadmin", "wscript", "cscript", "curl") ||
                   hasUrlOrUnc || hasUserOrWritablePath || hasNonSystemDrivePath || hasScriptExt;
        }

        if (exeName is "rundll32.exe" or "rundll32")
        {
            if (string.IsNullOrWhiteSpace(argsLower))
                return false;

            return ContainsAny(argsLower, "javascript:", "vbscript:", "script:", "mshtml", "url.dll",
                       "advpack", "ieadvpack", "pcwutl", "zipfldr", "comsvcs") ||
                   hasUrlOrUnc || hasUserOrWritablePath || hasNonSystemDrivePath || hasScriptExt;
        }

        if (exeName is "regsvr32.exe" or "regsvr32")
        {
            if (string.IsNullOrWhiteSpace(argsLower))
                return false;

            return Regex.IsMatch(argsLower, @"(?:^|\s)[/-][sun]\b|[/-]i:", RegexOptions.IgnoreCase) ||
                   ContainsAny(argsLower, "scrobj", "javascript:", "vbscript:", "script:") ||
                   hasUrlOrUnc || hasUserOrWritablePath || hasNonSystemDrivePath || hasScriptExt;
        }

        if (exeName is "certutil.exe" or "certutil" or "bitsadmin.exe" or "bitsadmin" or
            "wmic.exe" or "wmic" or "forfiles.exe" or "forfiles" or
            "pcalua.exe" or "pcalua" or "installutil.exe" or "installutil" or
            "msbuild.exe" or "msbuild" or "cmstp.exe" or "cmstp" or "hh.exe" or "hh")
        {
            return hasUrlOrUnc || hasUserOrWritablePath || hasNonSystemDrivePath || hasScriptExt ||
                   Regex.IsMatch(argsLower, @"(?:^|\s)[/-](?:c|s|q)\b", RegexOptions.IgnoreCase) ||
                   ContainsAny(argsLower, "-urlcache", "-decode", "-encode", "/transfer",
                       "process call create");
        }

        if (exeName is "msiexec.exe" or "msiexec")
        {
            return hasUrlOrUnc || hasUserOrWritablePath || hasNonSystemDrivePath ||
                   Regex.IsMatch(argsLower, @"(?:^|\s)/[iqx]\b", RegexOptions.IgnoreCase);
        }

        return false;
    }

    internal static int CalculateHealthScore(int totalItems, int mediumRiskCount, int unknownRiskCount)
    {
        if (totalItems <= 0)
            return 100; // no startup items is fine

        // Base: 100, medium costs more, unknown a little
        var penalty = 0;
        for (var i = 1; i <= mediumRiskCount; i++)
            penalty += Math.Max(8, 18 - i);
        for (var i = 1; i <= unknownRiskCount; i++)
            penalty += Math.Max(2, 6 - i / 2);

        // Mild penalty for very crowded startup lists
        if (totalItems > 15)
            penalty += Math.Min(15, totalItems - 15);

        return Math.Clamp(100 - penalty, 0, 100);
    }

    internal static string GetVerdict(int score, int mediumRiskCount) =>
        (score, mediumRiskCount) switch
        {
            (>= 90, 0) => "Healthy",
            (>= 75, _) => "Good",
            (>= 55, _) => "Fair",
            (>= 35, _) => "Poor",
            _ => "Critical"
        };

    private static bool IsKnownSafePath(string lower) =>
        ContainsAny(lower,
            @"\windows\system32\",
            @"\windows\syswow64\",
            @"\program files\windows",
            @"\program files\microsoft",
            @"\program files (x86)\microsoft",
            @"\program files\windows defender",
            @"\program files\windowsapps\",
            @"microsoft.windows",
            @"securityhealthsystray",
            @"rtkauduservice64");

    private static bool IsKnownSafeName(string nameLower) =>
        nameLower is "securityhealth" or "windowsdefender" or "onedrive" or "microsoft edge update"
            or "adobe acrobat synchronizer" or "igfxtray" or "igfxem" or "igfxhk"
            or "rthdbal" or "realtek hd audio universal service";

    private static string ExtractExecutablePath(string command) =>
        SplitCommandAndArgs(command).ExePath;

    private static readonly string[] DeceptiveDecoyExtensions =
    [
        ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx",
        ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".svg",
        ".zip", ".rar", ".7z", ".tar", ".gz",
        ".txt", ".rtf", ".csv", ".html", ".htm",
        ".mp3", ".mp4", ".avi", ".mkv", ".mov"
    ];

    internal static bool HasDeceptiveDoubleExtension(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            return false;

        if (!fileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
            !fileName.EndsWith(".scr", StringComparison.OrdinalIgnoreCase) &&
            !fileName.EndsWith(".com", StringComparison.OrdinalIgnoreCase) &&
            !fileName.EndsWith(".pif", StringComparison.OrdinalIgnoreCase))
            return false;

        var withoutExe = Path.GetFileNameWithoutExtension(fileName);
        if (string.IsNullOrEmpty(withoutExe))
            return false;

        foreach (var decoy in DeceptiveDecoyExtensions)
        {
            if (withoutExe.EndsWith(decoy, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static bool ContainsAny(string haystack, params string[] needles)
    {
        foreach (var n in needles)
        {
            if (haystack.Contains(n, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static bool EndsWithAny(string value, params string[] suffixes)
    {
        foreach (var s in suffixes)
        {
            if (value.EndsWith(s, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}
