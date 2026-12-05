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
    /// Returns a copy of the report with System.SerialNumber masked. Original is not mutated.
    /// </summary>
    public static FullTestReport ApplyMasking(FullTestReport report)
    {
        ArgumentNullException.ThrowIfNull(report);

        return report with
        {
            System = report.System with
            {
                SerialNumber = MaskSerial(report.System.SerialNumber)
            }
        };
    }

    /// <summary>
    /// Returns a SystemInfo with SerialNumber masked.
    /// </summary>
    public static SystemInfo MaskSystemInfo(SystemInfo system)
    {
        ArgumentNullException.ThrowIfNull(system);
        return system with { SerialNumber = MaskSerial(system.SerialNumber) };
    }

    /// <summary>
    /// Returns a shallow-cloned QuickTestSession with Hardware.SerialNumber masked.
    /// Does not mutate the original session or its Hardware object.
    /// </summary>
    public static QuickTestSession ApplyMasking(QuickTestSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        var hw = session.Hardware ?? new HardwareSummary();
        return new QuickTestSession
        {
            Date = session.Date,
            MachineName = session.MachineName,
            MachineModel = session.MachineModel,
            Hardware = new HardwareSummary
            {
                Manufacturer = hw.Manufacturer,
                Model = hw.Model,
                SerialNumber = MaskSerial(hw.SerialNumber),
                CPU = hw.CPU,
                GPU = hw.GPU,
                RAM = hw.RAM,
                Storage = hw.Storage,
                StorageType = hw.StorageType,
                Display = hw.Display,
                Battery = hw.Battery,
                OS = hw.OS
            },
            Results = session.Results,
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
