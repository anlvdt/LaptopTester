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
            // Check activation status using slmgr.vbs /xpr
            var xprResult = await RunSlmgrCommandAsync("/xpr");
            ParseActivationStatus(xprResult, info);

            // Check detailed license info using slmgr.vbs /dli
            var dliResult = await RunSlmgrCommandAsync("/dli");
            ParseDetailedLicenseInfo(dliResult, info);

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

    private async Task<string> RunSlmgrCommandAsync(string argument)
    {
        return await Task.Run(() =>
        {
            try
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = "cscript",
                    Arguments = $"//nologo C:\\Windows\\System32\\slmgr.vbs {argument}",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };

                using var process = Process.Start(startInfo);
                if (process == null) return "";

                var stderrTask = process.StandardError.ReadToEndAsync();
                var output = process.StandardOutput.ReadToEnd();
                process.WaitForExit(10000);
                try { stderrTask.Wait(1000); } catch { /* ignore */ }
                return output;
            }
            catch
            {
                return "";
            }
        });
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
