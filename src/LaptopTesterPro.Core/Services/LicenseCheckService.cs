using System.Diagnostics;
using System.Management;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace LaptopTesterPro.Core.Services;

public interface ILicenseCheckService
{
    Task<LicenseInfo> CheckWindowsLicenseAsync();
}

public class LicenseInfo
{
    public string Status { get; set; } = "Không xác định";
    public string LicenseType { get; set; } = "N/A";
    public string ExpirationDate { get; set; } = "N/A";
    public string ProductKey { get; set; } = "N/A";
    public bool IsActivated { get; set; }
    public bool IsPermanent { get; set; }
    public string Edition { get; set; } = "N/A";
    public string DetailedStatus { get; set; } = "";
}

public class LicenseCheckService : ILicenseCheckService
{
    private readonly ILocalizationService _localization;

    public LicenseCheckService(ILocalizationService localization)
    {
        _localization = localization;
    }
    public async Task<LicenseInfo> CheckWindowsLicenseAsync()
    {
        var info = new LicenseInfo();

        try
        {
            // Prefer native WMI SoftwareLicensingProduct (works on Windows 11 24H2+ without VBScript)
            var checkedViaWmi = await Task.Run(() => TryCheckViaWmi(info));
            if (!checkedViaWmi)
            {
                // Fallback: legacy slmgr.vbs when WMI returns no licensing row
                var xprResult = await RunSlmgrCommandAsync("/xpr");
                ParseActivationStatus(xprResult, info);

                var dliResult = await RunSlmgrCommandAsync("/dli");
                ParseDetailedLicenseInfo(dliResult, info);
            }

            // Get Windows edition
            info.Edition = GetWindowsEdition();
        }
        catch (Exception ex)
        {
            info.Status = $"Lỗi kiểm tra: {ex.Message}";
            info.DetailedStatus = ex.ToString();
        }

        return info;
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
            using var searcher = new ManagementObjectSearcher(
                "SELECT Name, Description, LicenseStatus, PartialProductKey, GracePeriodRemaining " +
                "FROM SoftwareLicensingProduct " +
                "WHERE ApplicationID = '55c92734-d682-4d71-983e-d6ec3f16059f' AND PartialProductKey IS NOT NULL");

            var rows = new List<LicensingProductRow>();
            foreach (ManagementObject obj in searcher.Get())
            {
                using (obj)
                {
                    var partialKey = obj["PartialProductKey"]?.ToString()?.Trim();
                    if (string.IsNullOrEmpty(partialKey))
                        continue;

                    rows.Add(new LicensingProductRow(
                        Name: obj["Name"]?.ToString() ?? "",
                        Description: obj["Description"]?.ToString() ?? "",
                        LicenseStatus: Convert.ToInt32(obj["LicenseStatus"] ?? 0),
                        PartialProductKey: partialKey,
                        GracePeriodRemaining: obj["GracePeriodRemaining"] != null
                            ? Convert.ToInt64(obj["GracePeriodRemaining"])
                            : 0L));
                }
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
                    var expiry = DateTime.Now.AddMinutes(graceMinutes).ToString("yyyy-MM-dd");
                    info.ExpirationDate = expiry;
                    info.Status = string.Format(_localization.Get("license.activatedExpires"), expiry);
                }
            }
            else
            {
                info.IsActivated = false;
                info.IsPermanent = false;
                info.LicenseType = isVolume ? "Volume/KMS" : "Retail/OEM";
                info.Status = statusCode is 2 or 3 or 5 or 6
                    ? "Chưa kích hoạt (Grace/Notification)"
                    : "Chưa kích hoạt";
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
            info.Status = "Chưa kích hoạt";
            info.IsActivated = false;
            info.IsPermanent = false;
        }
        else
        {
            info.Status = "Không xác định";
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
            if (status.ToLower().Contains("licensed"))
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
            using var searcher = new ManagementObjectSearcher("SELECT Caption FROM Win32_OperatingSystem");
            foreach (ManagementObject obj in searcher.Get())
            {
                using (obj)
                {
                    var caption = obj["Caption"]?.ToString()?.Trim();
                    if (!string.IsNullOrEmpty(caption))
                        return caption;
                }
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
