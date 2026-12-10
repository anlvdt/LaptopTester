using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using LaptopTesterPro.Core.Models;
using Microsoft.Win32;

namespace LaptopTesterPro.Core.Services;

public class HardwareService : IHardwareService
{
    private readonly IWmiService _wmiService;
    
    // Detect if running in VM
    private volatile bool _isVirtualMachine;
    private volatile bool _vmDetectionCompleted;
    private string _vmType = "";

    // Full-report TTL so Dashboard → ShopCheckout → AntiFake don't re-scan within seconds
    private static readonly TimeSpan FullReportTtl = TimeSpan.FromSeconds(12);
    private static readonly object FullReportLock = new();
    private static HardwareReport? _fullReportCache;
    private static DateTime _fullReportExpiresUtc;

    // Regex to detect OEM-style internal codes (e.g., HP "103C_5335FK", "83B3", etc.)
    // Matches strings like: "103C_5335FK", "83B3", "20Y1S02400" — no spaces, alphanumeric + underscores
    private static readonly Regex OemCodePattern = new(
        @"^[A-Z0-9]{2,6}[_][A-Z0-9]+$|^[A-Z0-9]{4,12}$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public HardwareService(IWmiService wmiService)
    {
        _wmiService = wmiService;
    }
    
    // For backwards compatibility if DI container isn't updated yet or for tests
    public HardwareService() : this(new WindowsWmiService()) { }

    /// <summary>Force next <see cref="GetFullReportAsync"/> to re-query (after hardware change).</summary>
    public static void InvalidateFullReportCache()
    {
        lock (FullReportLock)
        {
            _fullReportCache = null;
            _fullReportExpiresUtc = DateTime.MinValue;
        }
        WindowsWmiService.InvalidateCache();
    }

    [DllImport("kernel32.dll")]
    private static extern void GetSystemInfo(out SYSTEM_INFO lpSystemInfo);

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_INFO
    {
        public ushort wProcessorArchitecture;
        public ushort wReserved;
        public uint dwPageSize;
        public IntPtr lpMinimumApplicationAddress;
        public IntPtr lpMaximumApplicationAddress;
        public IntPtr dwActiveProcessorMask;
        public uint dwNumberOfProcessors;
        public uint dwProcessorType;
        public uint dwAllocationGranularity;
        public ushort wProcessorLevel;
        public ushort wProcessorRevision;
    }

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetPhysicallyInstalledSystemMemory(out long TotalMemoryInKilobytes);

    public async Task<SystemInfo> GetSystemInfoAsync()
    {
        // Parallel + projected columns — less COM payload than SELECT *
        var systemTask = _wmiService.QueryAsync(
            "SELECT Manufacturer, Model, SystemFamily FROM Win32_ComputerSystem");
        var biosTask = _wmiService.QueryAsync(
            "SELECT SerialNumber, SMBIOSBIOSVersion FROM Win32_BIOS");
        var productTask = _wmiService.QueryAsync(
            "SELECT Vendor, Version, Name FROM Win32_ComputerSystemProduct");
        var baseboardTask = _wmiService.QueryAsync(
            "SELECT Product FROM Win32_BaseBoard");
        await Task.WhenAll(systemTask, biosTask, productTask, baseboardTask);

        var system = (await systemTask)?.FirstOrDefault();
        var bios = (await biosTask)?.FirstOrDefault();
        // Get commercial name from Win32_ComputerSystemProduct (e.g., "ThinkPad T14 Gen 6")
        var product = (await productTask)?.FirstOrDefault();
        // Get baseboard product name (HP often stores readable name here, e.g., "ProBook 4540s")
        var baseboard = (await baseboardTask)?.FirstOrDefault();

        var manufacturer = GetValue(system, "Manufacturer") ?? "Unknown";
        var model = GetValue(system, "Model") ?? "Unknown";
        var systemFamily = GetValue(system, "SystemFamily") ?? "";

        // Try to get commercial name from Win32_ComputerSystemProduct
        var vendor = GetValue(product, "Vendor") ?? "";
        var version = GetValue(product, "Version") ?? "";
        var productName = GetValue(product, "Name") ?? "";
        var baseboardProduct = GetValue(baseboard, "Product") ?? "";
        var biosVersion = GetValue(bios, "SMBIOSBIOSVersion");

        // Defense-in-depth Registry fallback when WMI/Winmgmt returns empty (e.g., stripped WinPE)
        if (system == null && product == null && baseboard == null)
        {
            var reg = ReadBiosRegistryFallback();
            if (!string.IsNullOrWhiteSpace(reg.Manufacturer)) manufacturer = reg.Manufacturer;
            if (!string.IsNullOrWhiteSpace(reg.Model)) model = reg.Model;
            if (!string.IsNullOrWhiteSpace(reg.SystemFamily)) systemFamily = reg.SystemFamily;
            if (!string.IsNullOrWhiteSpace(reg.Version)) version = reg.Version;
            if (!string.IsNullOrWhiteSpace(reg.BaseBoardProduct)) baseboardProduct = reg.BaseBoardProduct;
            if (string.IsNullOrWhiteSpace(biosVersion) && !string.IsNullOrWhiteSpace(reg.BiosVersion))
                biosVersion = reg.BiosVersion;
        }
        
        // Generic placeholder values used by various OEMs
        var genericValues = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "System Version", "None", "Not Specified", "Default string",
            "To Be Filled By O.E.M.", "System Product Name", "Type1ProductConfigId",
            "Base Board Product"
        };
        
        // Detect generic/useless values including OEM internal codes
        bool IsGeneric(string val) => string.IsNullOrWhiteSpace(val) 
            || genericValues.Contains(val) 
            || val.StartsWith("System ", StringComparison.OrdinalIgnoreCase)
            || (!val.Contains(' ') && OemCodePattern.IsMatch(val)); // e.g., "103C_5335FK", "83B3"
        
        // Version usually contains commercial name like "ThinkPad T14 Gen 6"
        string commercialModel;
        if (!IsGeneric(version))
        {
            commercialModel = version;
        }
        else if (!IsGeneric(productName))
        {
            commercialModel = productName;
        }
        else if (!IsGeneric(systemFamily))
        {
            // Dell uses SystemFamily for product line (e.g., "Latitude", "Inspiron")
            commercialModel = systemFamily;
        }
        else if (!IsGeneric(baseboardProduct))
        {
            // HP often stores readable product name in BaseBoard (e.g., "ProBook 4540s")
            commercialModel = baseboardProduct;
        }
        else
        {
            commercialModel = model;
        }
        
        // Use vendor from product if manufacturer is generic
        if (!string.IsNullOrWhiteSpace(vendor) && 
            (manufacturer == "Unknown" || manufacturer.Contains("To Be Filled")))
        {
            manufacturer = vendor;
        }
        
        // Detect VM
        DetectVirtualMachine(manufacturer, model);

        // Clean up trailing generic "Notebook PC"/"Notebook" suffix without mangling
        // product names such as "Surface Laptop 5", and collapse extra spaces.
        commercialModel = Regex.Replace(
            commercialModel,
            @"\s*\bNotebook(\s+PC)?\b",
            "",
            RegexOptions.IgnoreCase);
        commercialModel = Regex.Replace(commercialModel, @"\s+", " ").Trim();

        return new SystemInfo(
            Manufacturer: manufacturer,
            Model: commercialModel,
            SerialNumber: GetValue(bios, "SerialNumber") ?? "Unknown",
            BiosVersion: biosVersion ?? "Unknown",
            OsVersion: GetFriendlyOsName()
        );
    }

    internal static (string? Manufacturer, string? Model, string? SystemFamily, string? Version, string? BiosVersion, string? BaseBoardProduct) ReadBiosRegistryFallback()
    {
        try
        {
            if (!OperatingSystem.IsWindows())
                return default;
            using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS");
            if (key == null)
                return default;
            return (
                key.GetValue("SystemManufacturer")?.ToString()?.Trim(),
                key.GetValue("SystemProductName")?.ToString()?.Trim(),
                key.GetValue("SystemFamily")?.ToString()?.Trim(),
                key.GetValue("SystemVersion")?.ToString()?.Trim(),
                key.GetValue("BIOSVersion")?.ToString()?.Trim(),
                key.GetValue("BaseBoardProduct")?.ToString()?.Trim()
            );
        }
        catch
        {
            return default;
        }
    }

    /// <summary>
    /// Reads a human-friendly Windows product name (for example "Windows 11 Pro") from the registry
    /// without extra WMI queries, falling back safely to <see cref="Environment.OSVersion"/>.
    /// </summary>
    public static string GetFriendlyOsName()
    {
        string? productName = null;
        string? currentBuild = null;
        try
        {
            if (OperatingSystem.IsWindows())
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
                productName = key?.GetValue("ProductName")?.ToString();
                currentBuild = key?.GetValue("CurrentBuildNumber")?.ToString()
                               ?? key?.GetValue("CurrentBuild")?.ToString();
            }
        }
        catch
        {
            // Non-Windows or restricted registry access falls back below.
        }

        return FormatFriendlyOsName(productName, currentBuild, Environment.OSVersion.ToString());
    }

    public static string FormatFriendlyOsName(string? productName, string? currentBuild, string fallback)
    {
        if (string.IsNullOrWhiteSpace(productName))
            return fallback;

        var clean = productName.Replace("Microsoft ", "", StringComparison.OrdinalIgnoreCase).Trim();
        if (int.TryParse(currentBuild?.Trim(), out var build) && build >= 22000 &&
            clean.Contains("Windows 10", StringComparison.OrdinalIgnoreCase))
        {
            clean = Regex.Replace(clean, @"Windows\s+10", "Windows 11", RegexOptions.IgnoreCase);
        }

        return string.IsNullOrWhiteSpace(clean) ? fallback : clean;
    }

    private void DetectVirtualMachine(string manufacturer, string model)
    {
        _vmDetectionCompleted = true;
        var mfgLower = manufacturer.ToLower();
        var modelLower = model.ToLower();
        
        if (mfgLower.Contains("parallels") || modelLower.Contains("parallels"))
        {
            _isVirtualMachine = true;
            _vmType = "Parallels";
        }
        else if (mfgLower.Contains("vmware") || modelLower.Contains("vmware"))
        {
            _isVirtualMachine = true;
            _vmType = "VMware";
        }
        else if (mfgLower.Contains("virtualbox") || modelLower.Contains("virtualbox"))
        {
            _isVirtualMachine = true;
            _vmType = "VirtualBox";
        }
        else if (mfgLower.Contains("microsoft") && modelLower.Contains("virtual"))
        {
            _isVirtualMachine = true;
            _vmType = "Hyper-V";
        }
        else if (mfgLower.Contains("qemu") || modelLower.Contains("qemu"))
        {
            _isVirtualMachine = true;
            _vmType = "QEMU";
        }
        else if (mfgLower.Contains("kvm") || modelLower.Contains("kvm") || modelLower.Contains("rhev"))
        {
            _isVirtualMachine = true;
            _vmType = "KVM";
        }
        else if (mfgLower.Contains("xen") || modelLower.Contains("xen") || modelLower.Contains("hvm"))
        {
            _isVirtualMachine = true;
            _vmType = "Xen";
        }
        else if (modelLower.Contains("wsl") || modelLower.Contains("windows subsystem"))
        {
            _isVirtualMachine = true;
            _vmType = "WSL2";
        }
        else if (mfgLower.Contains("citrix") || modelLower.Contains("citrix") || modelLower.Contains("xenserver"))
        {
            _isVirtualMachine = true;
            _vmType = "Citrix";
        }
    }

    public async Task<CpuInfo> GetCpuInfoAsync()
    {
        var cpuItems = await _wmiService.QueryAsync(
            "SELECT Name, Manufacturer, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed, Architecture, ProcessorId, Description FROM Win32_Processor");
        var cpu = cpuItems?.FirstOrDefault();

        var rawName = GetValue(cpu, "Name")?.Trim() ?? "Unknown";
        var processorId = GetValue(cpu, "ProcessorId");
        var description = GetValue(cpu, "Description");
        var manufacturer = GetValue(cpu, "Manufacturer") ?? "Unknown";
        var cores = Convert.ToInt32(cpu?.GetValueOrDefault("NumberOfCores") ?? 0);
        var threads = Convert.ToInt32(cpu?.GetValueOrDefault("NumberOfLogicalProcessors") ?? 0);
        var maxClock = Convert.ToDouble(cpu?.GetValueOrDefault("MaxClockSpeed") ?? 0);
        var architecture = GetArchitecture(Convert.ToInt32(cpu?.GetValueOrDefault("Architecture") ?? 0));

        // Defense-in-depth Registry fallback when WMI Win32_Processor is unavailable (e.g., minimal WinPE)
        if (cpu == null)
        {
            var regCpu = ReadCpuRegistryFallback();
            if (!string.IsNullOrWhiteSpace(regCpu.Name)) rawName = regCpu.Name;
            if (!string.IsNullOrWhiteSpace(regCpu.Manufacturer)) manufacturer = regCpu.Manufacturer;
            if (regCpu.MaxClockMHz > 0) maxClock = regCpu.MaxClockMHz;
            if (threads == 0) threads = Environment.ProcessorCount;
            if (cores == 0) cores = Math.Max(1, threads / 2);
            architecture = RuntimeInformation.OSArchitecture.ToString();
        }

        // Try to get better CPU name detection for Intel Core Ultra series
        // WMI sometimes returns generic names like "Core i5" for newer CPUs
        var betterName = GetImprovedCpuName(rawName, processorId, description);

        return new CpuInfo(
            Name: betterName,
            Manufacturer: manufacturer,
            Cores: cores,
            Threads: threads,
            MaxClockSpeed: maxClock,
            Architecture: architecture
        );
    }

    internal static (string? Name, string? Manufacturer, int MaxClockMHz) ReadCpuRegistryFallback()
    {
        try
        {
            if (!OperatingSystem.IsWindows())
                return default;
            using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            if (key == null)
                return default;
            var name = key.GetValue("ProcessorNameString")?.ToString()?.Trim();
            var vendor = key.GetValue("VendorIdentifier")?.ToString()?.Trim();
            var mhzObj = key.GetValue("~MHz");
            var mhz = mhzObj != null ? Convert.ToInt32(mhzObj) : 0;
            return (name, vendor, mhz);
        }
        catch
        {
            return default;
        }
    }

    private string GetImprovedCpuName(string rawName, string? processorId, string? description)
    {
        // Clean up the raw name - remove (R), (TM), Unicode ®/™, extra spaces
        var cleanedName = rawName
            .Replace("(R)", "")
            .Replace("(TM)", "")
            .Replace("(r)", "")
            .Replace("(tm)", "")
            .Replace("\u00AE", "")   // ® Unicode
            .Replace("\u2122", "")   // ™ Unicode
            .Replace("  ", " ")
            .Trim();
        
        // If it already contains "Ultra", it's properly detected - just clean it up
        if (cleanedName.ToLower().Contains("ultra"))
        {
            return cleanedName;
        }
        
        var nameLower = cleanedName.ToLower();
        
        // Check if it's a generic Intel name that needs improvement
        if (nameLower.Contains("intel") && (nameLower.Contains("core i") || nameLower.Contains("core")))
        {
            // For Intel Core Ultra, WMI might return generic name
            // Try to detect from description or other sources
            if (!string.IsNullOrEmpty(description))
            {
                var descLower = description.ToLower();
                if (descLower.Contains("ultra"))
                {
                    // This might be a Core Ultra processor
                    // Return the description which usually has more details
                    return description.Trim();
                }
            }
            
            return cleanedName;
        }
        
        return cleanedName;
    }

    public async Task<RamInfo> GetRamInfoAsync()
    {
        long totalCapacity = 0;
        int speed = 0;
        string manufacturer = "Unknown";
        int slotsUsed = 0;
        int slotsTotal = 0;
        long maxCapacity = 0;
        string memoryType = "Unknown";
        var modules = new List<RamModuleInfo>();

        if (!_vmDetectionCompleted)
        {
            try
            {
                var csInfo = (await _wmiService.QueryAsync("SELECT Manufacturer, Model FROM Win32_ComputerSystem"))?.FirstOrDefault();
                if (csInfo != null)
                {
                    DetectVirtualMachine(GetValue(csInfo, "Manufacturer") ?? "Unknown", GetValue(csInfo, "Model") ?? "Unknown");
                }
            }
            catch { /* Ignore VM pre-check failure */ }
        }

        // Parallel: modules + slot array
        try
        {
            var ramsTask = _wmiService.QueryAsync(
                "SELECT Capacity, Speed, ConfiguredClockSpeed, Manufacturer, PartNumber, DeviceLocator, BankLabel, SMBIOSMemoryType FROM Win32_PhysicalMemory");
            var arraysTask = _wmiService.QueryAsync(
                "SELECT MemoryDevices, MaxCapacity, MaxCapacityEx FROM Win32_PhysicalMemoryArray");
            await Task.WhenAll(ramsTask, arraysTask);

            var rams = await ramsTask;
            totalCapacity = rams?.Sum(r => Convert.ToInt64(r.GetValueOrDefault("Capacity") ?? 0)) ?? 0;
            foreach (var ram in rams ?? [])
            {
                var capacity = GetLongValue(ram, "Capacity");
                var ratedSpeed = GetIntValue(ram, "Speed");
                var configuredSpeed = GetIntValue(ram, "ConfiguredClockSpeed");
                var moduleType = MapSmbiosMemoryType(GetIntValue(ram, "SMBIOSMemoryType"));
                modules.Add(new RamModuleInfo(
                    PartNumber: (GetValue(ram, "PartNumber") ?? "Unknown").Trim(),
                    Manufacturer: (GetValue(ram, "Manufacturer") ?? "Unknown").Trim(),
                    Capacity: capacity,
                    Speed: ratedSpeed,
                    ConfiguredSpeed: configuredSpeed,
                    DeviceLocator: (GetValue(ram, "DeviceLocator") ?? "Unknown").Trim(),
                    BankLabel: (GetValue(ram, "BankLabel") ?? "Unknown").Trim(),
                    MemoryType: moduleType));
            }

            slotsUsed = modules.Count(module => module.Capacity > 0);
            var firstRam = modules.FirstOrDefault(module => module.Capacity > 0) ?? modules.FirstOrDefault();
            if (firstRam != null)
            {
                speed = firstRam.ConfiguredSpeed > 0 ? firstRam.ConfiguredSpeed : firstRam.Speed;
                memoryType = firstRam.MemoryType;
                var makers = modules.Select(module => module.Manufacturer)
                    .Where(value => !string.IsNullOrWhiteSpace(value) && value != "Unknown")
                    .Distinct(StringComparer.OrdinalIgnoreCase);
                manufacturer = string.Join(" / ", makers);
                if (string.IsNullOrWhiteSpace(manufacturer)) manufacturer = "Unknown";
            }

            var memArrays = await arraysTask;
            slotsTotal = memArrays?.Sum(arr => Convert.ToInt32(arr.GetValueOrDefault("MemoryDevices") ?? 0)) ?? 0;
            maxCapacity = memArrays?.Sum(array =>
            {
                var maxKb = GetLongValue(array, "MaxCapacityEx");
                if (maxKb <= 0) maxKb = GetLongValue(array, "MaxCapacity");
                return maxKb > 0 && maxKb <= long.MaxValue / 1024 ? maxKb * 1024 : 0;
            }) ?? 0;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[HardwareService] RAM WMI: {ex.Message}");
        }

        // If WMI failed or returned 0 (common in VMs), use kernel32 API
        if (totalCapacity == 0)
        {
            try
            {
                if (GetPhysicallyInstalledSystemMemory(out long totalKb))
                {
                    totalCapacity = totalKb * 1024; // Convert KB to bytes
                }
            }
            catch {
                    // Intentionally empty - exception swallowed
                }
        }

        // Fallback to Win32_ComputerSystem
        if (totalCapacity == 0)
        {
            try
            {
                var csItems = await _wmiService.QueryAsync("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem");
                var cs = csItems?.FirstOrDefault();
                totalCapacity = Convert.ToInt64(cs?.GetValueOrDefault("TotalPhysicalMemory") ?? 0);
            }
            catch {
                    // Intentionally empty - exception swallowed
                }
        }

        // A VM exposes virtual memory, not physical DIMM slots. Never invent a
        // DDR generation, bus speed, or upgrade path from the host platform.
        if (_isVirtualMachine)
        {
            slotsTotal = 0;
            slotsUsed = 0;
            maxCapacity = 0;
            speed = 0;
            memoryType = "Unknown";
            manufacturer = $"Virtual ({_vmType})";
            modules.Clear();
        }

        return new RamInfo(
            TotalCapacity: totalCapacity,
            Speed: speed,
            Manufacturer: manufacturer,
            SlotCount: slotsTotal,
            MemoryType: memoryType
        )
        {
            UsedSlotCount = slotsUsed,
            MaxCapacity = maxCapacity,
            Modules = modules,
            SlotCountUnknown = slotsTotal <= 0 && !_isVirtualMachine
        };
    }

    // === DXGI P/Invoke for accurate GPU detection ===
    [DllImport("dxgi.dll", PreserveSig = true)]
    private static extern int CreateDXGIFactory([MarshalAs(UnmanagedType.LPStruct)] Guid riid, out IntPtr ppFactory);

    [ComImport, Guid("7b7166ec-21c7-44ae-b21a-c9ae321ae369"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDXGIFactory
    {
        int EnumAdapters(uint Adapter, out IntPtr ppAdapter);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DXGI_ADAPTER_DESC
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Description;
        public uint VendorId;
        public uint DeviceId;
        public uint SubSysId;
        public uint Revision;
        public nuint DedicatedVideoMemory;
        public nuint DedicatedSystemMemory;
        public nuint SharedSystemMemory;
        public long AdapterLuid;
    }

    public async Task<List<GpuInfo>> GetGpuInfoAsync()
    {
        var gpus = new List<GpuInfo>();

        // NOTE: DXGI COM interop (IDXGIFactory.EnumAdapters) causes AccessViolationException
        // on some systems which cannot be caught by try/catch in .NET 8 and kills the process.
        // Using WMI only for GPU detection (AdapterRAM capped at 4GB for 32-bit field).
        // Original DXGI code disabled below:
#if false // DXGI disabled — causes AccessViolationException
        try
        {
            // Note: async lambda so WMI query can be awaited (never use .Result on UI/async paths).
            await Task.Run(async () =>
            {
                var factoryGuid = typeof(IDXGIFactory).GUID;
                if (CreateDXGIFactory(factoryGuid, out var pFactory) == 0)
                {
                    try
                    {
                        var factory = (IDXGIFactory)Marshal.GetObjectForIUnknown(pFactory);
                        uint i = 0;
                        while (factory.EnumAdapters(i, out var pAdapter) == 0)
                        {
                            try
                            {
                                // GetDesc is at vtable index 8 for IDXGIAdapter
                                var desc = new DXGI_ADAPTER_DESC();
                                // IDXGIAdapter::GetDesc — read vtable manually
                                var vtable = Marshal.ReadIntPtr(pAdapter);
                                var getDescPtr = Marshal.ReadIntPtr(vtable, 8 * IntPtr.Size); // Method index 8
                                var getDesc = Marshal.GetDelegateForFunctionPointer<GetDescDelegate>(getDescPtr);
                                
                                if (getDesc(pAdapter, out desc) == 0)
                                {
                                    var name = desc.Description?.TrimEnd('\0') ?? "Unknown";
                                    var vram = (long)desc.DedicatedVideoMemory;
                                    
                                    // Skip Microsoft Basic Render Driver
                                    if (!name.Contains("Microsoft Basic", StringComparison.OrdinalIgnoreCase) &&
                                        !name.Contains("Basic Render", StringComparison.OrdinalIgnoreCase))
                                    {
                                        var manufacturer = desc.VendorId switch
                                        {
                                            0x10DE => "NVIDIA",
                                            0x1002 or 0x1022 => "AMD",
                                            0x8086 => "Intel",
                                            0x1414 => "Microsoft",
                                            _ => "Unknown"
                                        };

                                        // Get driver version from WMI (DXGI doesn't provide it)
                                        string driverVersion = "Unknown";
                                        try
                                        {
                                            var wmiGpus = await _wmiService.QueryAsync("SELECT DriverVersion FROM Win32_VideoController");
                                            var matched = wmiGpus?.FirstOrDefault(g =>
                                            {
                                                var wmiName = g.GetValueOrDefault("Name")?.ToString() ?? "";
                                                return wmiName.Contains(name.Split(' ')[0], StringComparison.OrdinalIgnoreCase);
                                            });
                                            driverVersion = matched?.GetValueOrDefault("DriverVersion")?.ToString() ?? "Unknown";
                                        }
                                        catch (Exception ex)
                                        {
                                            System.Diagnostics.Debug.WriteLine($"[HardwareService] DXGI path WMI driver version failed: {ex.Message}");
                                        }

                                        gpus.Add(new GpuInfo(name, manufacturer, vram, driverVersion));
                                    }
                                }
                            }
                            finally { Marshal.Release(pAdapter); }
                            i++;
                        }
                    }
                    finally { Marshal.Release(pFactory); }
                }
            });
        }
        catch { /* DXGI not available */ }
#endif

        // === WMI for name/driver + multi-source VRAM (AdapterRAM is uint32 → max ~4GB) ===
        var gpuItems = await _wmiService.QueryAsync(
            "SELECT Name, AdapterCompatibility, AdapterRAM, DriverVersion, PNPDeviceID FROM Win32_VideoController");

        if (gpuItems == null) return new List<GpuInfo>();

        // Registry: HardwareInformation.qwMemorySize is QWORD dedicated VRAM (no 4GB cap)
        var regVramByDesc = ReadGpuVramFromRegistry();

        gpus = new List<GpuInfo>();
        foreach (var gpu in gpuItems)
        {
            var name = GetValue(gpu, "Name") ?? "Unknown";
            var manufacturer = GetValue(gpu, "AdapterCompatibility") ?? "Unknown";
            var driver = GetValue(gpu, "DriverVersion") ?? "Unknown";
            var pnpDeviceId = GetValue(gpu, "PNPDeviceID") ?? "";
            long wmiVram = Convert.ToInt64(gpu.GetValueOrDefault("AdapterRAM") ?? 0);

            if (IsBasicDisplayAdapterName(name))
            {
                var resolved = !string.IsNullOrWhiteSpace(pnpDeviceId)
                    ? PciIdDatabase.ResolveHardwareId(pnpDeviceId)
                    : null;
                if (string.IsNullOrWhiteSpace(resolved))
                    continue;

                name = resolved;
                if (string.IsNullOrWhiteSpace(manufacturer) ||
                    manufacturer.Equals("Unknown", StringComparison.OrdinalIgnoreCase) ||
                    manufacturer.Contains("Standard display", StringComparison.OrdinalIgnoreCase) ||
                    manufacturer.Contains("Microsoft", StringComparison.OrdinalIgnoreCase))
                {
                    manufacturer = InferGpuManufacturer(pnpDeviceId, resolved);
                }
            }

            // Prefer registry QWORD when present and larger / when WMI hits classic 4GB ceiling
            long vram = ResolveDedicatedVram(name, wmiVram, regVramByDesc);

            gpus.Add(new GpuInfo(name, manufacturer, vram, driver));
        }

        return gpus;
    }

    public static GpuInfo? SelectPrimaryGpu(IReadOnlyList<GpuInfo>? gpus)
    {
        if (gpus == null || gpus.Count == 0)
            return null;

        GpuInfo? best = null;
        int bestRank = int.MinValue;
        long bestVram = -1;

        foreach (var gpu in gpus)
        {
            int rank = GetGpuSelectionRank(gpu);
            if (rank > bestRank || (rank == bestRank && gpu.VideoMemory > bestVram))
            {
                best = gpu;
                bestRank = rank;
                bestVram = gpu.VideoMemory;
            }
        }

        return best;
    }

    private static bool IsBasicDisplayAdapterName(string? name) =>
        !string.IsNullOrWhiteSpace(name) &&
        (name.Contains("Microsoft Basic", StringComparison.OrdinalIgnoreCase) ||
         name.Contains("Basic Render", StringComparison.OrdinalIgnoreCase));

    private static string InferGpuManufacturer(string pnpDeviceId, string resolvedName)
    {
        var upperPnp = pnpDeviceId.ToUpperInvariant();
        if (upperPnp.Contains("VEN_10DE") || resolvedName.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase))
            return "NVIDIA";
        if (upperPnp.Contains("VEN_1002") || upperPnp.Contains("VEN_1022") ||
            resolvedName.Contains("AMD", StringComparison.OrdinalIgnoreCase) ||
            resolvedName.Contains("ATI", StringComparison.OrdinalIgnoreCase))
            return "AMD";
        if (upperPnp.Contains("VEN_8086") || resolvedName.Contains("Intel", StringComparison.OrdinalIgnoreCase))
            return "Intel";
        return "Unknown";
    }

    private static int GetGpuSelectionRank(GpuInfo gpu)
    {
        var name = gpu.Name ?? "";
        var mfg = gpu.Manufacturer ?? "";

        if (string.IsNullOrWhiteSpace(name) || IsBasicDisplayAdapterName(name) ||
            name.Contains("Standard VGA", StringComparison.OrdinalIgnoreCase))
            return -1000;

        if (name.Contains("VMware", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("VirtualBox", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("QEMU", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Hyper-V", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Parallels", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Red Hat", StringComparison.OrdinalIgnoreCase))
            return 10;

        // Discrete NVIDIA GPU
        if (mfg.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) ||
            Regex.IsMatch(name, @"\b(?:GeForce|RTX|GTX|Quadro|Tesla|MX\d{3}|T\d{3,4})\b", RegexOptions.IgnoreCase))
            return 1000;

        // Discrete Intel Arc (A-series / B-series / Pro), distinct from integrated "Intel(R) Arc(TM) Graphics" / "130V" / "140V"
        if (Regex.IsMatch(name, @"\bArc\s+(?:[AB]\d{3}M?|Pro\b)", RegexOptions.IgnoreCase))
            return 1000;

        // Discrete AMD Radeon (RX, Pro, FirePro, or discrete 6000M/7000M/7000S)
        if (Regex.IsMatch(name, @"\b(?:Radeon\s+(?:RX|Pro|HD\s*\d{4}M?)|FirePro|RX\s*\d{4}[MSX]?)\b", RegexOptions.IgnoreCase) ||
            Regex.IsMatch(name, @"\bRadeon\b.*\b\d{4}[MS]\b", RegexOptions.IgnoreCase))
            return 1000;

        // Integrated Intel / AMD APU / Apple / Qualcomm
        return 100;
    }

    /// <summary>
    /// Read dedicated VRAM from display-class registry (qwMemorySize is 64-bit).
    /// Key: SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\####
    /// </summary>
    private static Dictionary<string, long> ReadGpuVramFromRegistry()
    {
        var map = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                return map;

            using var classKey = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
            if (classKey == null) return map;

            foreach (var subName in classKey.GetSubKeyNames())
            {
                // Adapter instances are "0000", "0001", ...
                if (subName.Length != 4 || !subName.All(char.IsDigit)) continue;
                try
                {
                    using var adapter = classKey.OpenSubKey(subName);
                    if (adapter == null) continue;

                    var desc = adapter.GetValue("DriverDesc") as string
                               ?? adapter.GetValue("Device Description") as string
                               ?? "";
                    if (string.IsNullOrWhiteSpace(desc)) continue;

                    long bytes = 0;
                    var qw = adapter.GetValue("HardwareInformation.qwMemorySize");
                    if (qw is long l) bytes = l;
                    else if (qw is int i) bytes = unchecked((uint)i);
                    else if (qw is byte[] arr && arr.Length >= 8)
                        bytes = BitConverter.ToInt64(arr, 0);

                    if (bytes > 0)
                        map[desc.Trim()] = bytes;
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[HardwareService] GPU reg {subName}: {ex.Message}");
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[HardwareService] GPU registry VRAM: {ex.Message}");
        }
        return map;
    }

    /// <summary>
    /// Pick best dedicated VRAM: registry QWORD preferred over WMI when WMI is 0 or saturates at ~4GB.
    /// </summary>
    internal static long ResolveDedicatedVram(
        string gpuName,
        long wmiAdapterRam,
        IReadOnlyDictionary<string, long> regVramByDesc)
    {
        long reg = 0;
        if (regVramByDesc.Count > 0)
        {
            // Exact then fuzzy match DriverDesc ↔ WMI Name
            if (regVramByDesc.TryGetValue(gpuName, out var exact))
                reg = exact;
            else
            {
                foreach (var kv in regVramByDesc)
                {
                    if (gpuName.Contains(kv.Key, StringComparison.OrdinalIgnoreCase) ||
                        kv.Key.Contains(gpuName, StringComparison.OrdinalIgnoreCase) ||
                        NamesShareToken(gpuName, kv.Key))
                    {
                        reg = Math.Max(reg, kv.Value);
                    }
                }
            }
        }

        // WMI AdapterRAM is UInt32 — values near 4GB often mean "capped / unknown high"
        const long fourGb = 4L * 1024 * 1024 * 1024;
        bool wmiSuspect = wmiAdapterRam <= 0
                          || wmiAdapterRam >= fourGb - (64L * 1024 * 1024); // ≥ ~3.94 GB

        if (reg > 0 && (wmiSuspect || reg > wmiAdapterRam))
            return reg;
        if (wmiAdapterRam > 0 && !wmiSuspect)
            return wmiAdapterRam;
        if (reg > 0)
            return reg;
        return Math.Max(0, wmiAdapterRam);
    }

    private static bool NamesShareToken(string a, string b)
    {
        // Match on distinctive tokens (e.g. "RTX 4060", "RX 7600")
        static IEnumerable<string> Tokens(string s) =>
            s.Split(new[] { ' ', '/', '(', ')' }, StringSplitOptions.RemoveEmptyEntries)
             .Where(t => t.Length >= 3 && !t.Equals("Intel", StringComparison.OrdinalIgnoreCase)
                                      && !t.Equals("NVIDIA", StringComparison.OrdinalIgnoreCase)
                                      && !t.Equals("AMD", StringComparison.OrdinalIgnoreCase)
                                      && !t.Equals("Graphics", StringComparison.OrdinalIgnoreCase));

        var ta = Tokens(a).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return Tokens(b).Count(t => ta.Contains(t)) >= 2;
    }

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetDescDelegate(IntPtr pAdapter, out DXGI_ADAPTER_DESC pDesc);

    public async Task<List<StorageInfo>> GetStorageInfoAsync()
    {
        // Win32_DiskDrive labels both HDDs and many SSDs as "Fixed hard disk media".
        // The Storage namespace exposes the actual media type and spindle information.
        // Parallel: Storage namespace + DiskDrive (projected columns).
        var physicalTask = _wmiService.QueryAsync(
            "SELECT DeviceId, MediaType, SpindleSpeed, BusType, PhysicalLocation, FriendlyName FROM MSFT_PhysicalDisk",
            @"root\Microsoft\Windows\Storage");
        var diskTask = _wmiService.QueryAsync(
            "SELECT Model, Size, InterfaceType, MediaType, Index, SerialNumber, FirmwareRevision, PNPDeviceID FROM Win32_DiskDrive");
        await Task.WhenAll(physicalTask, diskTask);

        List<Dictionary<string, object?>>? physicalDisks = null;
        try { physicalDisks = await physicalTask; }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[HardwareService] MSFT_PhysicalDisk: {ex.Message}");
        }

        var physicalDiskMap = new Dictionary<int, (int MediaType, uint SpindleSpeed, int BusType, string PhysicalLocation)>();
        foreach (var physicalDisk in physicalDisks ?? [])
        {
            if (!int.TryParse(GetValue(physicalDisk, "DeviceId"), out var deviceId))
                continue;

            physicalDiskMap[deviceId] = (
                GetIntValue(physicalDisk, "MediaType"),
                GetUIntValue(physicalDisk, "SpindleSpeed"),
                GetIntValue(physicalDisk, "BusType"),
                (GetValue(physicalDisk, "PhysicalLocation") ?? "Unknown").Trim());
        }

        var diskItems = await diskTask;
        
        if (diskItems == null) return new List<StorageInfo>();
        
        return diskItems.Select(disk => {
            var model = GetValue(disk, "Model") ?? "Unknown";
            var rawInterface = GetValue(disk, "InterfaceType") ?? "Unknown";
            var mediaType = GetValue(disk, "MediaType") ?? "Unknown";
            var diskIndex = GetIntValue(disk, "Index");
            physicalDiskMap.TryGetValue(diskIndex, out var physicalDisk);

            var interfaceType = DetectStorageInterface(
                model, rawInterface, mediaType,
                physicalDisk.MediaType, physicalDisk.SpindleSpeed, physicalDisk.BusType);
            
            return new StorageInfo(
                Model: model,
                Capacity: Convert.ToInt64(disk.GetValueOrDefault("Size") ?? 0),
                MediaType: mediaType,
                InterfaceType: interfaceType,
                SerialNumber: GetValue(disk, "SerialNumber")?.Trim() ?? "Unknown"
            )
            {
                DiskIndex = diskIndex,
                BusType = physicalDisk.BusType,
                FirmwareRevision = (GetValue(disk, "FirmwareRevision") ?? "Unknown").Trim(),
                PhysicalLocation = physicalDisk.PhysicalLocation ?? "Unknown",
                PnpDeviceId = (GetValue(disk, "PNPDeviceID") ?? "Unknown").Trim()
            };
        }).ToList();
    }

    /// <summary>
    /// Detect actual storage interface type based on model name
    /// WMI often reports "SCSI" for NVMe drives, so we need smarter detection
    /// </summary>
    internal static string DetectStorageInterface(
        string model, string rawInterface, string mediaType,
        int physicalMediaType = 0, uint spindleSpeed = 0, int busType = 0)
    {
        var modelLower = model.ToLowerInvariant();
        var modelUpper = model.ToUpperInvariant();
        var interfaceLower = rawInterface.ToLowerInvariant();

        // MSFT_PhysicalDisk is authoritative when Windows exposes it.
        // MediaType: 3=HDD, 4=SSD, 5=SCM. BusType: 17=NVMe, 11=SATA.
        if (busType == 17)
            return "NVMe";
        if (physicalMediaType is 4 or 5)
            return busType == 11 ? "SATA SSD" : "SSD";
        if (physicalMediaType == 3 && spindleSpeed > 0)
            return "SATA HDD";
        if (physicalMediaType > 0 && spindleSpeed == 0)
            return "SSD";
        
        // USB drives
        if (interfaceLower.Contains("usb") || modelLower.Contains("usb"))
            return "USB";
        
        // SD Card / Memory Card
        if (modelLower.Contains("sd card") || modelLower.Contains("sdcard") || 
            modelLower.Contains("memory card") || modelLower.Contains("card reader"))
            return "SD Card";
        
        // NVMe detection - check interface & tightened model patterns (never match bare
        // samsung 8 / samsung mz / wdc / ct+ssd / liteon which are commonly SATA SSDs).
        if (interfaceLower.Contains("nvme") || interfaceLower.Contains("pcie") ||
            modelLower.Contains("nvme") || modelLower.Contains("pcie"))
            return "NVMe";

        if (StorageTestService.IsNvmeByModelName(modelUpper) ||
            modelLower.Contains("samsung 9") ||
            modelLower.Contains("samsung pm9") ||
            modelLower.Contains("wd_black") || modelLower.Contains("wd pc sn") || modelLower.Contains("wdc pc sn") ||
            modelLower.Contains("hynix pc") || modelLower.Contains("hynix bc") ||
            modelLower.Contains("intel ssdpe") || modelLower.Contains("intel ssdpf") ||
            (modelLower.Contains("micron") && (modelLower.Contains("2200") || modelLower.Contains("2300") || modelLower.Contains("3400"))) ||
            (modelLower.Contains("kingston") && (modelLower.Contains("snv") || modelLower.Contains("kc2") || modelLower.Contains("kc3"))) ||
            modelLower.Contains("crucial p") ||
            modelLower.Contains("sabrent") ||
            (modelLower.Contains("adata") && (modelLower.Contains("sx") || modelLower.Contains("xpg"))) ||
            (modelLower.Contains("toshiba") && modelLower.Contains("kxg")) ||
            modelLower.Contains("kioxia"))
            return "NVMe";

        // Known SATA SSD families (check BEFORE generic SCSI -> NVMe fallback so SATA
        // drives on AHCI/RAID SCSI controllers aren't mislabeled NVMe).
        if (modelLower.Contains("samsung 8") || modelLower.Contains("860 evo") || modelLower.Contains("870 evo") || modelLower.Contains("850 evo") ||
            modelLower.Contains("samsung mz7") || modelLower.Contains("mz7") || modelLower.Contains("mz-7") ||
            modelLower.Contains("mx500") || modelLower.Contains("bx500") || modelLower.Contains("mx300") ||
            modelLower.Contains("wdc wds") || modelLower.Contains("wd blue sa") || modelLower.Contains("wd green") ||
            modelLower.Contains("liteon") || modelLower.Contains("sa400") || modelLower.Contains("kc600") ||
            modelLower.Contains("msata"))
            return "SATA SSD";
        
        // SATA SSD detection
        if (modelLower.Contains("ssd") || modelLower.Contains("solid state"))
        {
            if (interfaceLower.Contains("sata") || interfaceLower.Contains("ide") || 
                !interfaceLower.Contains("scsi"))
                return "SATA SSD";
            
            // Crucial CT...SSD SATA models (e.g. CT500MX500SSD1) must stay SATA SSD
            if (modelLower.StartsWith("ct") && !modelLower.Contains("p1") && !modelLower.Contains("p2") && !modelLower.Contains("p3") && !modelLower.Contains("p5"))
                return "SATA SSD";

            if (interfaceLower.Contains("scsi"))
                return "NVMe";
        }
        
        // SCSI interface with no HDD indicators → likely NVMe (check BEFORE HDD mediaType)
        // Windows reports NVMe drives as SCSI with mediaType "Fixed hard disk media"
        if (interfaceLower.Contains("scsi") && !modelLower.Contains("virtual") &&
            !modelLower.Contains("hdd") && !modelLower.Contains("seagate") && 
            !modelLower.Contains("hitachi") && !modelLower.Contains("hgst"))
            return "NVMe";
        
        // eMMC can also be reported as fixed hard disk media.
        if (modelLower.Contains("emmc") || modelLower.Contains("mmc"))
            return "eMMC";

        // HDD detection - only for a model that positively identifies a spinning disk.
        if (modelLower.Contains("hdd") ||
            modelLower.Contains("seagate") || (modelLower.Contains("western digital") && !modelLower.Contains("sn")) ||
            (modelLower.Contains("toshiba") && !modelLower.Contains("kxg")) ||
            modelLower.Contains("hitachi") || modelLower.Contains("hgst"))
        {
            return "SATA HDD";
        }
        
        // "Fixed hard disk media" alone is ambiguous and must not turn an SSD into an HDD.
        // Preserve a neutral bus label until another source can identify the device.
        if (mediaType.Contains("hard disk", StringComparison.OrdinalIgnoreCase) &&
            (interfaceLower.Contains("sata") || interfaceLower.Contains("ide")))
            return "SATA";
        
        // Return original if can't determine
        return rawInterface;
    }

    public async Task<BatteryInfo?> GetBatteryInfoAsync()
    {
        // Parallel: basic + design + full + cycle + live voltage/AC telemetry
        var batteryTask = _wmiService.QueryAsync(
            "SELECT EstimatedChargeRemaining, Status, BatteryStatus, DesignCapacity, FullChargeCapacity FROM Win32_Battery");
        var designTask = _wmiService.QueryAsync(
            "SELECT DesignedCapacity FROM BatteryStaticData", @"root\WMI");
        var fullTask = _wmiService.QueryAsync(
            "SELECT FullChargedCapacity FROM BatteryFullChargedCapacity", @"root\WMI");
        var cycleTask = _wmiService.QueryAsync(
            "SELECT CycleCount FROM BatteryCycleCount", @"root\WMI");
        var statusTask = _wmiService.QueryAsync(
            "SELECT Voltage, PowerOnline, Charging, ChargeRate FROM BatteryStatus", @"root\WMI");
        await Task.WhenAll(batteryTask, designTask, fullTask, cycleTask, statusTask);

        var battery = (await batteryTask)?.FirstOrDefault();
        if (battery == null) return null;

        var rawChargeObj = battery.GetValueOrDefault("EstimatedChargeRemaining");
        int currentCharge = BatteryTestService.SanitizeWmiInt(rawChargeObj, maxValid: 100);
        bool hasKnownCharge = rawChargeObj != null &&
                              int.TryParse(rawChargeObj.ToString(), out var parsedCharge) &&
                              parsedCharge is >= 0 and <= 100;
        string status = GetValue(battery, "Status") ?? "Unknown";

        int designCapacity = 0;
        int fullCharge = 0;
        int cycleCount = 0;

        var designObj = (await designTask)?.FirstOrDefault();
        if (designObj != null)
            designCapacity = BatteryTestService.SanitizeWmiCapacityMWh(designObj.GetValueOrDefault("DesignedCapacity"));

        var fullObj = (await fullTask)?.FirstOrDefault();
        if (fullObj != null)
            fullCharge = BatteryTestService.SanitizeWmiCapacityMWh(fullObj.GetValueOrDefault("FullChargedCapacity"));

        var cycleObj = (await cycleTask)?.FirstOrDefault();
        if (cycleObj != null)
            cycleCount = BatteryTestService.SanitizeWmiCycleCount(cycleObj.GetValueOrDefault("CycleCount"));

        var statusObj = (await statusTask)?.FirstOrDefault();
        double voltageV = BatteryTestService.SanitizeWmiVoltageV(statusObj?.GetValueOrDefault("Voltage"));

        bool isOnAc = false;
        if (statusObj?.GetValueOrDefault("PowerOnline") is bool po)
        {
            isOnAc = po;
        }
        else if (statusObj?.GetValueOrDefault("Charging") is bool ch && ch)
        {
            isOnAc = true;
        }
        else if (battery.GetValueOrDefault("BatteryStatus") is { } bsRaw &&
                 int.TryParse(bsRaw.ToString(), out var bsCode) &&
                 bsCode is 2 or 6 or 7 or 8 or 9)
        {
            isOnAc = true;
        }
        else if (_wmiService is WindowsWmiService &&
                 TryGetAcLineStatus(out var acLine))
        {
            isOnAc = acLine;
        }

        // Fallback to Win32_Battery values if root/WMI failed
        if (designCapacity == 0)
            designCapacity = BatteryTestService.SanitizeWmiCapacityMWh(battery.GetValueOrDefault("DesignCapacity"));
        if (fullCharge == 0)
            fullCharge = BatteryTestService.SanitizeWmiCapacityMWh(battery.GetValueOrDefault("FullChargeCapacity"));
        // designCapacity == 0 or fullCharge == 0 → unknown health (never invent 100%)
        double health = BatteryHealthMath.ComputePercent(designCapacity, fullCharge);

        // Only real charge current counts: some firmware reports Charging=true on a pack that takes no current.
        bool isAcceptingCharge = BatteryTestService.SanitizeWmiPowerW(statusObj?.GetValueOrDefault("ChargeRate")) > 0;
        if (hasKnownCharge)
            ZeroChargeConfirmation.Current.Observe(currentCharge, isOnAc, isAcceptingCharge);
        bool isAbnormal = (hasKnownCharge && BatteryTestService.IsAbnormalBatteryState(currentCharge, isOnAc, voltageV)) ||
                          BatteryTestService.IsCriticallyLowVoltage(voltageV);

        return new BatteryInfo(
            DesignCapacity: designCapacity,
            FullChargeCapacity: fullCharge,
            CurrentCharge: currentCharge,
            CycleCount: cycleCount,
            HealthPercent: health,
            Status: status
        )
        {
            VoltageV = voltageV,
            IsOnAcPower = isOnAc,
            IsAbnormal = isAbnormal,
            IsZeroChargePending = hasKnownCharge && !isAbnormal && isOnAc && currentCharge == 0
        };
    }

    public async Task<HardwareReport> GetFullReportAsync()
    {
        var useSharedCache = _wmiService is WindowsWmiService;
        if (useSharedCache)
        {
            lock (FullReportLock)
            {
                if (_fullReportCache != null && DateTime.UtcNow < _fullReportExpiresUtc)
                    return _fullReportCache;
            }
        }

        // Await GetSystemInfoAsync first so _isVirtualMachine / _vmType are set
        // before GetRamInfoAsync reads them (prevents VM RAM misdetection race).
        var systemInfo = await GetSystemInfoAsync().ConfigureAwait(false);
        var cpuTask = GetCpuInfoAsync();
        var ramTask = GetRamInfoAsync();
        var gpuTask = GetGpuInfoAsync();
        var storageTask = GetStorageInfoAsync();
        var batteryTask = GetBatteryInfoAsync();

        await Task.WhenAll(cpuTask, ramTask, gpuTask, storageTask, batteryTask).ConfigureAwait(false);

        var report = new HardwareReport(
            System: systemInfo,
            Cpu: await cpuTask,
            Ram: await ramTask,
            Gpus: await gpuTask,
            Storages: await storageTask,
            Battery: await batteryTask,
            ScanTime: DateTime.Now
        );

        if (useSharedCache)
        {
            lock (FullReportLock)
            {
                _fullReportCache = report;
                _fullReportExpiresUtc = DateTime.UtcNow.Add(FullReportTtl);
            }
        }

        return report;
    }

    private static string GetArchitecture(int arch) => arch switch
    {
        0 => "x86",
        9 => "x64",
        12 => "ARM64",
        _ => "Unknown"
    };
    
    // Helper to safely get string value from dictionary
    private string? GetValue(Dictionary<string, object?>? dict, string key)
    {
        if (dict != null && dict.TryGetValue(key, out var val))
        {
            return val?.ToString();
        }
        return null;
    }

    private static int GetIntValue(Dictionary<string, object?> dict, string key) =>
        dict.TryGetValue(key, out var value) && value is not null && int.TryParse(value.ToString(), out var result)
            ? result
            : 0;

    private static uint GetUIntValue(Dictionary<string, object?> dict, string key) =>
        dict.TryGetValue(key, out var value) && value is not null && uint.TryParse(value.ToString(), out var result)
            ? result
            : 0;

    private static long GetLongValue(Dictionary<string, object?> dict, string key) =>
        dict.TryGetValue(key, out var value) && value is not null && long.TryParse(value.ToString(), out var result)
            ? result
            : 0;

    private static string MapSmbiosMemoryType(int value) => value switch
    {
        20 => "DDR",
        21 => "DDR2",
        22 => "DDR2 FB-DIMM",
        24 => "DDR3",
        26 => "DDR4",
        27 => "LPDDR",
        28 => "LPDDR2",
        29 => "LPDDR3",
        30 => "LPDDR4",
        34 => "DDR5",
        35 => "LPDDR5",
        _ => "Unknown"
    };

    [StructLayout(LayoutKind.Sequential)]
    private struct HardwareSystemPowerStatus
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemPowerStatus(out HardwareSystemPowerStatus lpSystemPowerStatus);

    private static bool TryGetAcLineStatus(out bool isOnAc)
    {
        try
        {
            if (GetSystemPowerStatus(out var s))
            {
                isOnAc = s.ACLineStatus == 1;
                return true;
            }
        }
        catch
        {
            // P/Invoke failure — leave false
        }

        isOnAc = false;
        return false;
    }
}
