using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace LaptopTesterPro.Core.Services;

public interface ILicenseCheckService
{
    Task<LicenseInfo> CheckWindowsLicenseAsync();
}

public interface IFirmwareTableReader
{
    byte[]? ReadAcpiTable(string tableSignature);
}

internal sealed class WindowsFirmwareTableReader : IFirmwareTableReader
{
    private const uint AcpiProviderSignature = 0x41435049; // 'ACPI'

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint EnumSystemFirmwareTables(
        uint firmwareTableProviderSignature,
        IntPtr pFirmwareTableEnumBuffer,
        uint bufferSize);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint GetSystemFirmwareTable(
        uint firmwareTableProviderSignature,
        uint firmwareTableID,
        IntPtr firmwareTableBuffer,
        uint bufferSize);

    public byte[]? ReadAcpiTable(string tableSignature)
    {
        if (!OperatingSystem.IsWindows() || string.IsNullOrWhiteSpace(tableSignature) || tableSignature.Length != 4)
            return null;

        try
        {
            Span<byte> sigBytes = stackalloc byte[4];
            Encoding.ASCII.GetBytes(tableSignature.AsSpan(), sigBytes);
            uint targetId = BinaryPrimitives.ReadUInt32LittleEndian(sigBytes);

            uint enumBytes = EnumSystemFirmwareTables(AcpiProviderSignature, IntPtr.Zero, 0);
            if (enumBytes == 0 || enumBytes > 65536)
                return null;

            IntPtr enumBuf = Marshal.AllocHGlobal((int)enumBytes);
            bool found = false;
            try
            {
                uint written = EnumSystemFirmwareTables(AcpiProviderSignature, enumBuf, enumBytes);
                int count = (int)(Math.Min(written, enumBytes) / 4);
                for (int i = 0; i < count; i++)
                {
                    uint id = unchecked((uint)Marshal.ReadInt32(enumBuf, i * 4));
                    if (id == targetId)
                    {
                        found = true;
                        break;
                    }
                }
            }
            finally
            {
                Marshal.FreeHGlobal(enumBuf);
            }

            if (!found)
                return null;

            uint size = GetSystemFirmwareTable(AcpiProviderSignature, targetId, IntPtr.Zero, 0);
            if (size == 0 || size > 65536)
                return null;

            IntPtr buf = Marshal.AllocHGlobal((int)size);
            try
            {
                uint read = GetSystemFirmwareTable(AcpiProviderSignature, targetId, buf, size);
                if (read == 0 || read > size)
                    return null;

                var result = new byte[read];
                Marshal.Copy(buf, result, 0, (int)read);
                return result;
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }
        }
        catch
        {
            return null;
        }
    }
}

public class LicenseInfo
{
    public string Status { get; set; } = "Unknown";
    public string LicenseType { get; set; } = "N/A";
    public string ExpirationDate { get; set; } = "N/A";
    public string ProductKey { get; set; } = "N/A";
    public bool IsActivated { get; set; }
    public bool IsPermanent { get; set; }
    public string Edition { get; set; } = "N/A";
    public string DetailedStatus { get; set; } = "";
    public bool HasFirmwareOemKey { get; set; }
}

public class LicenseCheckService : ILicenseCheckService
{
    private readonly ILocalizationService _localization;
    private readonly IFirmwareTableReader _firmwareReader;

    public LicenseCheckService(ILocalizationService localization, IFirmwareTableReader? firmwareReader = null)
    {
        _localization = localization;
        _firmwareReader = firmwareReader ?? new WindowsFirmwareTableReader();
    }
    private string LOr(string key, string enFallback, string viFallback)
    {
        var value = _localization?.Get(key);
        if (!string.IsNullOrEmpty(value) && !string.Equals(value, key, StringComparison.Ordinal))
            return value;

        return string.Equals(_localization?.CurrentLanguage, "en", StringComparison.OrdinalIgnoreCase)
            ? enFallback
            : viFallback;
    }

    public async Task<LicenseInfo> CheckWindowsLicenseAsync()
    {
        var info = new LicenseInfo
        {
            Status = LOr("license.status.unknown", "Unknown", "Không xác định")
        };

        try
        {
            // Prefer native WMI SoftwareLicensingProduct (works on Windows 11 24H2+ without VBScript)
            var checkedViaWmi = await Task.Run(() => TryCheckViaWmi(info));
            string xprResult = "";
            string dliResult = "";
            if (!checkedViaWmi)
            {
                // Fallback: legacy slmgr.vbs when WMI returns no licensing row
                xprResult = await RunSlmgrCommandAsync("/xpr");
                ParseActivationStatus(xprResult, info);

                dliResult = await RunSlmgrCommandAsync("/dli");
                ParseDetailedLicenseInfo(dliResult, info);
            }

            // Probe ACPI MSDM firmware OEM table (works even in WinPE where WMI SoftwareLicensingProduct is absent)
            var oemKey = TryReadFirmwareMsdmKey();
            if (!string.IsNullOrEmpty(oemKey))
            {
                info.HasFirmwareOemKey = true;
                if (string.IsNullOrEmpty(info.ProductKey) || info.ProductKey == "N/A")
                {
                    info.ProductKey = $"*****-*****-*****-*****-{oemKey[^5..]}";
                }
                if (!info.IsActivated)
                {
                    if (!checkedViaWmi && string.IsNullOrWhiteSpace(xprResult) && string.IsNullOrWhiteSpace(dliResult))
                    {
                        // WinPE or environment without WMI/slmgr: firmware MSDM table confirms OEM license
                        info.LicenseType = "OEM (BIOS/UEFI MSDM)";
                        info.IsPermanent = true;
                        info.IsActivated = true;
                        var oemLabel = _localization.Get("license.permanentlyActivated");
                        info.Status = string.IsNullOrEmpty(oemLabel) || oemLabel == "license.permanentlyActivated"
                            ? "OEM Firmware Key (MSDM)"
                            : oemLabel;
                    }
                    else
                    {
                        // Windows licensing responded as unlicensed, but OEM key is embedded in firmware
                        info.Status = LOr(
                            "license.status.oemMsdmAvailable",
                            "Not activated (OEM key found in firmware)",
                            "Chưa kích hoạt (tìm thấy key OEM trong firmware)");
                        if (string.IsNullOrEmpty(info.LicenseType) || info.LicenseType == "N/A")
                            info.LicenseType = "OEM (BIOS/UEFI MSDM)";
                    }
                }
            }

            // Get Windows edition
            info.Edition = GetWindowsEdition();
        }
        catch (Exception ex)
        {
            var errorFormat = LOr(
                "license.status.checkError",
                "License check failed: {0}",
                "Lỗi kiểm tra bản quyền: {0}");
            info.Status = string.Format(errorFormat, ex.Message);
            info.DetailedStatus = ex.ToString();
        }

        return info;
    }

    internal string? TryReadFirmwareMsdmKey()
    {
        var table = _firmwareReader.ReadAcpiTable("MSDM");
        return TryParseMsdmProductKey(table, out var key) ? key : null;
    }

    internal static bool TryParseMsdmProductKey(byte[]? tableBytes, out string? productKey)
    {
        productKey = null;
        if (tableBytes == null || tableBytes.Length < 56 + 29)
            return false;

        // ACPI MSDM header: Signature "MSDM" at 0..3, DataLength at 52..55, UTF-8/ASCII key at 56..
        if (tableBytes[0] != (byte)'M' || tableBytes[1] != (byte)'S' ||
            tableBytes[2] != (byte)'D' || tableBytes[3] != (byte)'M')
            return false;

        uint dataLength = BinaryPrimitives.ReadUInt32LittleEndian(tableBytes.AsSpan(52, 4));
        if (dataLength < 29 || 56 + dataLength > tableBytes.Length)
            return false;

        var rawKey = Encoding.ASCII.GetString(tableBytes, 56, 29).TrimEnd('\0', ' ');
        if (!Regex.IsMatch(rawKey, @"^[A-Z0-9]{5}(?:-[A-Z0-9]{5}){4}$", RegexOptions.IgnoreCase))
            return false;

        productKey = rawKey.ToUpperInvariant();
        return true;
    }

    internal sealed record LicensingProductRow(
        string Name,
        string Description,
        int LicenseStatus,
        string PartialProductKey,
        long GracePeriodRemaining);

    internal static LicensingProductRow? SelectBestLicensingRow(IEnumerable<LicensingProductRow> rows)
    {
        LicensingProductRow? fallback = null;
        foreach (var row in rows)
        {
            if (string.IsNullOrWhiteSpace(row.PartialProductKey))
                continue;

            // Prefer any row with LicenseStatus == 1 (Licensed) over unlicensed rows
            if (row.LicenseStatus == 1)
                return row;

            fallback ??= row;
        }
        return fallback;
    }

    private bool TryCheckViaWmi(LicenseInfo info)
    {
        try
        {
            var results = NativeWmiClient.Query(
                "SELECT Name, Description, LicenseStatus, PartialProductKey, GracePeriodRemaining " +
                "FROM SoftwareLicensingProduct " +
                "WHERE ApplicationID = '55c92734-d682-4d71-983e-d6ec3f16059f' AND PartialProductKey IS NOT NULL");

            var rows = new List<LicensingProductRow>();
            foreach (var obj in results)
            {
                var partialKey = obj.GetValueOrDefault("PartialProductKey")?.ToString()?.Trim();
                if (string.IsNullOrEmpty(partialKey))
                    continue;

                rows.Add(new LicensingProductRow(
                    Name: obj.GetValueOrDefault("Name")?.ToString() ?? "",
                    Description: obj.GetValueOrDefault("Description")?.ToString() ?? "",
                    LicenseStatus: Convert.ToInt32(obj.GetValueOrDefault("LicenseStatus") ?? 0, CultureInfo.InvariantCulture),
                    PartialProductKey: partialKey,
                    GracePeriodRemaining: obj.GetValueOrDefault("GracePeriodRemaining") is { } gp
                        ? Convert.ToInt64(gp, CultureInfo.InvariantCulture)
                        : 0L));
            }

            var selected = SelectBestLicensingRow(rows);
            if (selected == null)
                return false;

            info.ProductKey = $"*****-*****-*****-*****-{selected.PartialProductKey}";
            var description = selected.Description;
            var statusCode = selected.LicenseStatus;
            var graceMinutes = selected.GracePeriodRemaining;

            var isVolume = description.Contains("VOLUME", StringComparison.OrdinalIgnoreCase) ||
                           description.Contains("KMS", StringComparison.OrdinalIgnoreCase);

            if (statusCode == 1) // Licensed
            {
                info.IsActivated = true;
                info.LicenseType = isVolume ? "Volume/KMS" : "Retail/OEM";
                if (graceMinutes == 0 || !isVolume)
                {
                    info.IsPermanent = true;
                    info.Status = _localization.Get("license.permanentlyActivated");
                }
                else
                {
                    info.IsPermanent = false;
                    var clampedMinutes = Math.Clamp(graceMinutes, 0L, 525_600L * 10L);
                    var expiry = DateTime.Now.AddMinutes(clampedMinutes).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                    info.ExpirationDate = expiry;
                    info.Status = string.Format(_localization.Get("license.activatedExpires"), expiry);
                }
            }
            else
            {
                info.IsActivated = false;
                info.IsPermanent = false;
                info.LicenseType = isVolume ? "Volume/KMS" : "Retail/OEM";
                info.Status = LOr(
                    "license.status.notActivated",
                    "Not activated — Windows needs a valid license key",
                    "Chưa kích hoạt — Windows cần mã bản quyền hợp lệ");
            }

            info.DetailedStatus = description;
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[LicenseCheckService] WMI SoftwareLicensingProduct failed: {ex.Message}");
        }

        return false;
    }

    private async Task<string> RunSlmgrCommandAsync(string argument)
    {
        try
        {
            var systemDir = Environment.SystemDirectory;
            var cscriptPath = Path.Combine(systemDir, "cscript.exe");
            var slmgrPath = Path.Combine(systemDir, "slmgr.vbs");

            var startInfo = new ProcessStartInfo
            {
                FileName = File.Exists(cscriptPath) ? cscriptPath : "cscript",
                Arguments = $"//nologo \"{slmgrPath}\" {argument}",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using var process = Process.Start(startInfo);
            if (process == null) return "";

            using var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try
            {
                var stdoutTask = process.StandardOutput.ReadToEndAsync(timeoutCts.Token);
                var stderrTask = process.StandardError.ReadToEndAsync(timeoutCts.Token);
                await process.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);
                await Task.WhenAll(stdoutTask, stderrTask).ConfigureAwait(false);
                return await stdoutTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                try { process.Kill(entireProcessTree: true); } catch { /* ignore */ }
                return "";
            }
        }
        catch
        {
            return "";
        }
    }

    private void ParseActivationStatus(string output, LicenseInfo info)
    {
        var lowerOutput = output.ToLower();

        if (lowerOutput.Contains("permanently activated") || 
            lowerOutput.Contains("kích hoạt vĩnh viễn") ||
            lowerOutput.Contains("the machine is permanently activated"))
        {
            info.Status = _localization.Get("license.permanentlyActivated");
            info.IsActivated = true;
            info.IsPermanent = true;
            info.LicenseType = "Retail/OEM";
        }
        else if (lowerOutput.Contains("will expire") || lowerOutput.Contains("sẽ hết hạn"))
        {
            info.IsActivated = true;
            info.IsPermanent = false;
            info.LicenseType = "Volume/KMS";

            // Extract expiration date
            var match = Regex.Match(output, @"(\d{1,2}/\d{1,2}/\d{4}|\d{4}-\d{2}-\d{2})");
            if (match.Success)
            {
                info.ExpirationDate = match.Value;
                info.Status = string.Format(_localization.Get("license.activatedExpires"), match.Value);
            }
            else
            {
                info.Status = _localization.Get("license.activatedLimited");
            }
        }
        else if (lowerOutput.Contains("notification") || lowerOutput.Contains("not activated"))
        {
            info.Status = LOr(
                "license.status.notActivated",
                "Not activated — Windows needs a valid license key",
                "Chưa kích hoạt — Windows cần mã bản quyền hợp lệ");
            info.IsActivated = false;
            info.IsPermanent = false;
        }
        else
        {
            info.Status = LOr("license.status.unknown", "Unknown", "Không xác định");
            info.DetailedStatus = output;
        }
    }

    private void ParseDetailedLicenseInfo(string output, LicenseInfo info)
    {
        // Extract license status
        var statusMatch = Regex.Match(output, @"License Status:\s*(.+)", RegexOptions.IgnoreCase);
        if (statusMatch.Success)
        {
            var status = statusMatch.Groups[1].Value.Trim();
            if (Regex.IsMatch(status, @"\bunlicensed\b|\bnot\s+licensed\b", RegexOptions.IgnoreCase))
            {
                info.IsActivated = false;
            }
            else if (Regex.IsMatch(status, @"\blicensed\b", RegexOptions.IgnoreCase))
            {
                info.IsActivated = true;
            }
        }

        // Extract partial product key
        var keyMatch = Regex.Match(output, @"Partial Product Key:\s*(\S+)", RegexOptions.IgnoreCase);
        if (keyMatch.Success)
        {
            info.ProductKey = $"*****-*****-*****-*****-{keyMatch.Groups[1].Value}";
        }
    }

    private string GetWindowsEdition()
    {
        try
        {
            foreach (var obj in NativeWmiClient.Query("SELECT Caption FROM Win32_OperatingSystem"))
            {
                var caption = obj.GetValueOrDefault("Caption")?.ToString()?.Trim();
                if (!string.IsNullOrEmpty(caption))
                    return caption;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[LicenseCheckService] WMI Win32_OperatingSystem failed: {ex.Message}");
        }

        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            var productName = key?.GetValue("ProductName")?.ToString()?.Trim();
            if (!string.IsNullOrEmpty(productName))
                return productName;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[LicenseCheckService] Registry OS lookup failed: {ex.Message}");
        }

        return "N/A";
    }
}
