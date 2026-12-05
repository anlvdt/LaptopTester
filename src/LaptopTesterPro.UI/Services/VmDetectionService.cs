using System.Management;
using System.Runtime.InteropServices;
using LaptopTesterPro.Core.Services;

namespace LaptopTesterPro.UI.Services;

public readonly record struct DisplaySessionContext(
    bool IsVirtualMachine,
    string VirtualMachineType,
    bool IsRemoteSession);

/// <summary>
/// Service to detect if running in a virtual machine
/// </summary>
public static class VmDetectionService
{
    private const int SmRemoteSession = 0x1000;

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int nIndex);

    private static bool? _isVirtualMachine;
    private static string? _vmType;
    private static ILocalizationService? _localization;

    public static void Initialize(ILocalizationService localization)
    {
        _localization = localization;
    }

    public static bool IsVirtualMachine
    {
        get
        {
            if (_isVirtualMachine == null)
            {
                DetectVirtualMachine();
            }
            return _isVirtualMachine ?? false;
        }
    }

    public static string VmType => _vmType ?? "";

    public static bool IsRemoteSession
    {
        get
        {
            try
            {
                return GetSystemMetrics(SmRemoteSession) != 0;
            }
            catch
            {
                return false;
            }
        }
    }

    public static DisplaySessionContext CurrentDisplaySession =>
        new(IsVirtualMachine, VmType, IsRemoteSession);

    public static string WarningMessage
    {
        get
        {
            if (!IsVirtualMachine) return "";
            // Prefer live localization; fall back to VI then EN so shop floor never sees bare English by accident
            var fmt = _localization?.Get("vm.warning");
            if (string.IsNullOrWhiteSpace(fmt) || fmt == "vm.warning")
                fmt = "Đang chạy trên máy ảo ({0}) — kết quả kiểm tra có thể không chính xác";
            return string.Format(fmt, string.IsNullOrEmpty(VmType) ? "?" : VmType);
        }
    }

    private static void DetectVirtualMachine()
    {
        try
        {
            var manufacturer = "";
            var model = "";

            using (var searcher = new ManagementObjectSearcher("SELECT Manufacturer, Model FROM Win32_ComputerSystem"))
            {
                foreach (var obj in searcher.Get())
                {
                    manufacturer = obj["Manufacturer"]?.ToString() ?? "";
                    model = obj["Model"]?.ToString() ?? "";
                    break;
                }
            }

            var vmIndicators = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "VMware", "VMware" },
                { "VirtualBox", "VirtualBox" },
                { "Virtual Machine", "Hyper-V" },
                { "Hyper-V", "Hyper-V" },
                { "QEMU", "QEMU/KVM" },
                { "Xen", "Xen" },
                { "Parallels", "Parallels" },
                { "KVM", "KVM" },
                { "Microsoft Corporation", "Hyper-V" }
            };

            foreach (var indicator in vmIndicators)
            {
                if (manufacturer.Contains(indicator.Key, StringComparison.OrdinalIgnoreCase) ||
                    model.Contains(indicator.Key, StringComparison.OrdinalIgnoreCase))
                {
                    _isVirtualMachine = true;
                    _vmType = indicator.Value;
                    return;
                }
            }

            // Additional check for Hyper-V
            if (model.Contains("Virtual", StringComparison.OrdinalIgnoreCase))
            {
                _isVirtualMachine = true;
                _vmType = "Virtual Machine";
                return;
            }

            _isVirtualMachine = false;
            _vmType = "";
        }
        catch
        {
            _isVirtualMachine = false;
            _vmType = "";
        }
    }
}
