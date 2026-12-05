using System.Text.RegularExpressions;
using LaptopTesterPro.Core.Models;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Masks sensitive identifiers (serial numbers, MAC addresses) for buyer/sharing exports.
/// Does not mutate inputs — callers should use the returned clones.
/// </summary>
public static class ReportPrivacyHelper
{
    private static readonly Regex MacLikeRegex = new(
        @"^([0-9A-Fa-f]{2}([-:])){5}[0-9A-Fa-f]{2}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex EmbeddedMacRegex = new(
        @"(?<![0-9A-Fa-f])([0-9A-Fa-f]{2}([-:])){5}[0-9A-Fa-f]{2}(?![0-9A-Fa-f])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex EmbeddedSerialRegex = new(
        @"(?i)(\b(?:serial(?:\s*(?:no|num|number))?|s/n|sn)\s*[:=#]\s*)([A-Za-z0-9\-_]{5,})",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>
    /// Mask a serial: first 2 + last 2 characters visible, middle as '*'.
    /// Empty stays empty; short values (length ≤ 4) become "****".
    /// </summary>
    public static string MaskSerial(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return value ?? string.Empty;

        if (value.Length <= 4)
            return "****";

        var middleLen = value.Length - 4;
        return string.Concat(value.AsSpan(0, 2), new string('*', middleLen), value.AsSpan(value.Length - 2));
    }

    /// <summary>
    /// Mask a MAC address as XX:XX:XX:**:**:** when MAC-like; otherwise partial mask like serial.
    /// Empty stays empty.
    /// </summary>
    public static string MaskMac(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return value ?? string.Empty;

        var trimmed = value.Trim();
        if (MacLikeRegex.IsMatch(trimmed))
        {
            var sep = trimmed.Contains('-') ? '-' : ':';
            var parts = trimmed.Split(sep);
            // Keep first 3 octets, mask last 3
            return string.Join(sep.ToString(),
                parts[0], parts[1], parts[2], "**", "**", "**");
        }

        // Non-MAC: partial mask (same rules as serial)
        return MaskSerial(trimmed);
    }

    /// <summary>
    /// Masks embedded MAC addresses, labeled serial numbers, and known sensitive identifiers in free text.
    /// </summary>
    internal static string MaskTextIdentifiers(
        string? text,
        string? knownSerial = null,
        string? knownMachineName = null)
    {
        if (string.IsNullOrEmpty(text))
            return text ?? string.Empty;

        var result = EmbeddedMacRegex.Replace(text, m => MaskMac(m.Value));
        result = EmbeddedSerialRegex.Replace(result, m => m.Groups[1].Value + MaskSerial(m.Groups[2].Value));

        if (!string.IsNullOrWhiteSpace(knownSerial) && knownSerial.Length >= 5 && !knownSerial.Equals("N/A", StringComparison.OrdinalIgnoreCase))
        {
            result = result.Replace(knownSerial, MaskSerial(knownSerial), StringComparison.OrdinalIgnoreCase);
        }

        if (!string.IsNullOrWhiteSpace(knownMachineName) && knownMachineName.Length >= 3)
        {
            result = result.Replace(knownMachineName, MaskSerial(knownMachineName), StringComparison.OrdinalIgnoreCase);
        }

        return result;
    }

    /// <summary>
    /// Returns a copy of the report with System.SerialNumber and sensitive TestResults identifiers masked.
    /// Original is not mutated.
    /// </summary>
    public static FullTestReport ApplyMasking(FullTestReport report)
    {
        ArgumentNullException.ThrowIfNull(report);

        var rawSystemSerial = report.System.SerialNumber;
        var machineName = Environment.MachineName;
        var maskedSystem = MaskSystemInfo(report.System);
        if (!string.IsNullOrWhiteSpace(machineName) &&
            string.Equals(maskedSystem.Manufacturer, machineName, StringComparison.OrdinalIgnoreCase))
        {
            maskedSystem = maskedSystem with { Manufacturer = MaskSerial(maskedSystem.Manufacturer) };
        }

        var maskedResults = (report.TestResults ?? new List<TestResult>())
            .Select(r => MaskTestResult(r, rawSystemSerial, machineName))
            .ToList();

        return report with
        {
            System = maskedSystem,
            TestResults = maskedResults
        };
    }

    private static TestResult MaskTestResult(TestResult result, string? systemSerial, string? machineName)
    {
        var maskedMessage = result.Message != null
            ? MaskTextIdentifiers(result.Message, systemSerial, machineName)
            : null;

        Dictionary<string, object>? maskedDetails = null;
        if (result.Details != null)
        {
            maskedDetails = new Dictionary<string, object>(result.Details.Count, result.Details.Comparer);
            foreach (var (key, val) in result.Details)
            {
                maskedDetails[key] = MaskDetailValue(key, val, systemSerial, machineName);
            }
        }

        return result with
        {
            Message = maskedMessage,
            Details = maskedDetails
        };
    }

    private static object MaskDetailValue(string key, object val, string? systemSerial, string? machineName)
    {
        if (val == null) return "";

        if (val is StorageInfo storage)
        {
            return storage with
            {
                SerialNumber = MaskSerial(storage.SerialNumber),
                PnpDeviceId = MaskTextIdentifiers(storage.PnpDeviceId, systemSerial, machineName)
            };
        }

        if (val is IEnumerable<StorageInfo> storages)
        {
            return storages.Select(s => s with
            {
                SerialNumber = MaskSerial(s.SerialNumber),
                PnpDeviceId = MaskTextIdentifiers(s.PnpDeviceId, systemSerial, machineName)
            }).ToList();
        }

        if (val is string s)
        {
            if (IsMacKey(key))
            {
                return MacLikeRegex.IsMatch(s.Trim())
                    ? MaskMac(s)
                    : EmbeddedMacRegex.IsMatch(s)
                        ? MaskTextIdentifiers(s, systemSerial, machineName)
                        : MaskMac(s);
            }

            if (IsSerialOrMachineKey(key))
            {
                return MaskSerial(s);
            }

            return MaskTextIdentifiers(s, systemSerial, machineName);
        }

        if (val is IEnumerable<string> strings)
        {
            return strings.Select(item =>
                IsMacKey(key) ? MaskMac(item)
                : IsSerialOrMachineKey(key) ? MaskSerial(item)
                : MaskTextIdentifiers(item, systemSerial, machineName)).ToList();
        }

        return val;
    }

    private static bool IsMacKey(string key) =>
        key.Contains("mac", StringComparison.OrdinalIgnoreCase) ||
        key.Contains("bssid", StringComparison.OrdinalIgnoreCase) ||
        key.Contains("physicaladdress", StringComparison.OrdinalIgnoreCase);

    private static bool IsSerialOrMachineKey(string key) =>
        key.Contains("serial", StringComparison.OrdinalIgnoreCase) ||
        key.Equals("sn", StringComparison.OrdinalIgnoreCase) ||
        key.Contains("s/n", StringComparison.OrdinalIgnoreCase) ||
        key.Contains("machinename", StringComparison.OrdinalIgnoreCase) ||
        key.Contains("hostname", StringComparison.OrdinalIgnoreCase) ||
        key.Contains("uuid", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Returns a SystemInfo with SerialNumber masked.
    /// </summary>
    public static SystemInfo MaskSystemInfo(SystemInfo system)
    {
        ArgumentNullException.ThrowIfNull(system);
        return system with { SerialNumber = MaskSerial(system.SerialNumber) };
    }

    /// <summary>
    /// Returns a shallow-cloned QuickTestSession with Hardware.SerialNumber, MachineName, and Details masked.
    /// Does not mutate the original session or its Hardware object.
    /// </summary>
    public static QuickTestSession ApplyMasking(QuickTestSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        var hw = session.Hardware ?? new HardwareSummary();
        var rawSerial = hw.SerialNumber;
        var rawMachine = session.MachineName;

        return new QuickTestSession
        {
            Date = session.Date,
            MachineName = MaskSerial(session.MachineName),
            MachineModel = session.MachineModel,
            Hardware = new HardwareSummary
            {
                Manufacturer = hw.Manufacturer,
                Model = hw.Model,
                SerialNumber = MaskSerial(hw.SerialNumber),
                CPU = hw.CPU,
                GPU = hw.GPU,
                RAM = hw.RAM,
                Storage = MaskTextIdentifiers(hw.Storage, rawSerial, rawMachine),
                StorageType = hw.StorageType,
                Display = hw.Display,
                Battery = hw.Battery,
                OS = hw.OS
            },
            Results = (session.Results ?? new List<QuickTestResultItem>())
                .Select(r => new QuickTestResultItem
                {
                    TestName = r.TestName,
                    Status = r.Status,
                    Details = MaskTextIdentifiers(r.Details, rawSerial, rawMachine),
                    MaxPoints = r.MaxPoints,
                    EarnedPoints = r.EarnedPoints
                })
                .ToList(),
            Score = session.Score,
            Verdict = session.Verdict,
            Deductions = session.Deductions
        };
    }

    /// <summary>
    /// If <paramref name="mask"/> is true, return a masked clone; otherwise return the original.
    /// </summary>
    public static FullTestReport MaybeMask(FullTestReport report, bool mask) =>
        mask ? ApplyMasking(report) : report;

    /// <summary>
    /// If <paramref name="mask"/> is true, return a masked clone; otherwise return the original.
    /// </summary>
    public static QuickTestSession MaybeMask(QuickTestSession session, bool mask) =>
        mask ? ApplyMasking(session) : session;

    /// <summary>
    /// If <paramref name="mask"/> is true, return a masked SystemInfo; otherwise return the original.
    /// </summary>
    public static SystemInfo MaybeMask(SystemInfo system, bool mask) =>
        mask ? MaskSystemInfo(system) : system;
}
