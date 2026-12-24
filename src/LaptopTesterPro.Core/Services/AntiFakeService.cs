using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using LaptopTesterPro.Core.Models;

namespace LaptopTesterPro.Core.Services;

public class AntiFakeService : IAntiFakeService
{
    private readonly IWmiService _wmiService;
    private readonly IDisplayTestService? _displayTestService;

    public AntiFakeService(IWmiService wmiService, IDisplayTestService? displayTestService = null)
    {
        _wmiService = wmiService;
        _displayTestService = displayTestService;
    }
    
    // For backwards compatibility
    public AntiFakeService() : this(new WindowsWmiService(), new DisplayTestService()) { }

    // Legitimate hardware monitoring tools - NOT spoofing software
    // These are safe tools used for system monitoring and diagnostics
    private static readonly HashSet<string> MonitoringSoftware = new(StringComparer.OrdinalIgnoreCase)
    {
        "cpuz_x64", "cpuz_x32", "cpu-z", "cpuz",
        "speccy", "speccy64",
        "aida64", "aida64_extreme", "aida64_engineer",
        "hwinfo", "hwinfo32", "hwinfo64", "hwmonitor",
        "gpu-z", "gpuz",
        "crystaldiskinfo", "crystaldiskinfo64", "diskinfo",
        "speedfan",
        "coretemp", "realtemp", "openhardwaremonitor",
        "msi_afterburner", "afterburner"
    };

    // Actual spoofing/editing tools - these CAN modify system info
    private static readonly HashSet<string> SpoofingSoftware = new(StringComparer.OrdinalIgnoreCase)
    {
        // BIOS/SMBIOS editing tools
        "dmiedit", "rweverything", "amibcp", "smbios",
        "biosmod", "mmtool", "uefitool", "afuwin", "afudos",
        // HWID/Serial changers  
        "hwidchanger", "hwid_changer", "hwid-changer", "hwidgen",
        "serialchanger", "serial_changer", "serialkeymaker",
        // GPU spoofing
        "gpuzspoof", "gpuz_spoof", "gpu-z_spoof", "gpufake",
        // CPU/System info spoofing
        "cpuidmasker", "cpuid_fake", "cpufake", "systeminfochanger",
        "sysinfoeditor", "smbioseditor", "dmifix"
    };

    public async Task<AntiFakeReport> ScanForSpoofingAsync(HardwareReport report)
    {
        var indicators = new List<SpoofingIndicator>();
        var sourceComparisons = new List<SourceComparison>();
        
        // Independent truth sources (CPUID / SMBIOS Type4 / kernel32 RAM / raw SMBIOS)
        var truthTask = Task.Run(() =>
        {
            var cpuid = HardwareTruthSource.GetCpuBrandFromCpuid();
            var ram = HardwareTruthSource.GetInstalledMemoryDisplay();
            var smbios = HardwareTruthSource.ReadRawSmbios();
            // Prefer CPUID; on ARM use Type 4 Processor Version from same SMBIOS pass
            var cpuTruth = !string.IsNullOrWhiteSpace(cpuid)
                ? cpuid
                : smbios?.ProcessorVersion;
            var cpuSource = !string.IsNullOrWhiteSpace(cpuid) ? "CPUID" : "SMBIOS Type4";
            return (cpuTruth, cpuSource, ram, smbios);
        });
        var registryData = await GetRegistryDataAsync().ConfigureAwait(false);
        var (cpuTruthBrand, cpuTruthSource, kernelRam, smbios) = await truthTask.ConfigureAwait(false);

        // ── CPU: WMI vs independent brand (CPUID on x86, SMBIOS Type4 on ARM/fallback) ──
        var cpuWmi = report.Cpu?.Name ?? "N/A";
        if (!string.IsNullOrWhiteSpace(cpuTruthBrand))
        {
            var cpuMatched = CompareCpuNames(cpuWmi, cpuTruthBrand);
            var trust = cpuTruthSource == "CPUID" ? TrustLevel.Hardware : TrustLevel.High;
            var note = cpuTruthSource == "CPUID"
                ? "CPUID brand string (instruction) vs WMI — independent of registry spoof"
                : "SMBIOS Type 4 Processor Version (raw table) vs WMI — works on ARM without CPUID";
            sourceComparisons.Add(new SourceComparison(
                "CPU", cpuWmi, cpuTruthBrand, cpuMatched, trust, note));
        }
        else
        {
            // Last resort: registry mirror — honest Low trust
            var cpuRegistry = registryData.CpuName;
            var cpuMatched = CompareCpuNames(cpuWmi, cpuRegistry);
            sourceComparisons.Add(new SourceComparison(
                "CPU", cpuWmi, cpuRegistry, cpuMatched,
                TrustLevel.Low,
                "No CPUID/SMBIOS Type4 — WMI and Registry share ProcessorNameString"));
        }

        // ── RAM: WMI module sum vs GetPhysicallyInstalledSystemMemory ──
        var ramWmi = report.Ram != null
            ? $"{report.Ram.TotalCapacity / 1024 / 1024 / 1024} GB"
            : "N/A";
        if (!string.IsNullOrWhiteSpace(kernelRam))
        {
            var ramMatched = CompareRamSizes(ramWmi, kernelRam);
            sourceComparisons.Add(new SourceComparison(
                "RAM", ramWmi, kernelRam, ramMatched,
                TrustLevel.Hardware,
                "kernel32 GetPhysicallyInstalledSystemMemory vs WMI PhysicalMemory sum"));
        }
        else
        {
            var ramRegistry = registryData.RamSize;
            var ramMatched = CompareRamSizes(ramWmi, ramRegistry);
            sourceComparisons.Add(new SourceComparison(
                "RAM", ramWmi, ramRegistry, ramMatched,
                TrustLevel.Medium,
                "Physical module sum (truth API unavailable)"));
        }

        // ── BIOS / Model / Serial: WMI vs raw SMBIOS table (GetSystemFirmwareTable) ──
        var biosWmi = report.System?.BiosVersion ?? "N/A";
        var modelWmi = report.System?.Model ?? "N/A";
        var serialWmi = report.System?.SerialNumber ?? "N/A";

        if (smbios != null)
        {
            var biosTruth = smbios.BiosVersion ?? registryData.BiosVersion;
            var biosMatched = !IsUnknownSource(biosWmi) && !IsUnknownSource(biosTruth) &&
                              (string.Equals(biosWmi, biosTruth, StringComparison.OrdinalIgnoreCase) ||
                               biosWmi.Contains(biosTruth, StringComparison.OrdinalIgnoreCase) ||
                               biosTruth.Contains(biosWmi, StringComparison.OrdinalIgnoreCase));
            sourceComparisons.Add(new SourceComparison(
                "BIOS", biosWmi, biosTruth ?? "N/A", biosMatched,
                TrustLevel.Hardware,
                "Raw SMBIOS Type 0 via GetSystemFirmwareTable — not Win32 provider"));

            var modelTruth = smbios.SystemProductName
                             ?? smbios.BaseboardProduct
                             ?? registryData.SystemModel;
            var modelMatched = CompareModelNames(modelWmi, modelTruth ?? "N/A");
            sourceComparisons.Add(new SourceComparison(
                "Model", modelWmi, modelTruth ?? "N/A", modelMatched,
                TrustLevel.Hardware,
                "Raw SMBIOS Type 1 product vs WMI commercial name (SKU vs marketing OK)"));

            var serialTruth = smbios.SystemSerialNumber ?? registryData.SerialNumber;
            var serialMatched = !IsUnknownSource(serialWmi) && !IsUnknownSource(serialTruth) &&
                                string.Equals(serialWmi, serialTruth, StringComparison.OrdinalIgnoreCase);
            sourceComparisons.Add(new SourceComparison(
                "Serial", serialWmi, serialTruth ?? "N/A", serialMatched,
                TrustLevel.Hardware,
                "Raw SMBIOS Type 1 serial — independent of Registry mirror"));
        }
        else
        {
            // Fallback: previous registry path with honest Low/High notes
            var biosRegistry = registryData.BiosVersion;
            var biosMatched = !IsUnknownSource(biosWmi) && !IsUnknownSource(biosRegistry) &&
                              (string.Equals(biosWmi, biosRegistry, StringComparison.OrdinalIgnoreCase) ||
                               biosWmi.Contains(biosRegistry, StringComparison.OrdinalIgnoreCase) ||
                               biosRegistry.Contains(biosWmi, StringComparison.OrdinalIgnoreCase));
            sourceComparisons.Add(new SourceComparison(
                "BIOS", biosWmi, biosRegistry, biosMatched,
                TrustLevel.High, "SMBIOS raw table unavailable — Registry BIOSVersion fallback"));

            var modelRegistry = registryData.SystemModel;
            var modelMatched = CompareModelNames(modelWmi, modelRegistry);
            sourceComparisons.Add(new SourceComparison(
                "Model", modelWmi, modelRegistry, modelMatched,
                TrustLevel.High, "SMBIOS raw unavailable — Registry SystemProductName fallback"));

            var serialRegistry = registryData.SerialNumber;
            var serialMatched = !IsUnknownSource(serialWmi) && !IsUnknownSource(serialRegistry) &&
                                string.Equals(serialWmi, serialRegistry, StringComparison.OrdinalIgnoreCase);
            sourceComparisons.Add(new SourceComparison(
                "Serial", serialWmi, serialRegistry, serialMatched,
                TrustLevel.High, "SMBIOS raw unavailable — Registry/WMI serial fallback"));
        }

        // Add indicators for mismatches — skip Low-trust "same source" CPU noise when matched poorly on ARM
        foreach (var comparison in sourceComparisons.Where(c => !c.IsMatched))
        {
            // Unknown second source is not a mismatch signal
            if (IsUnknownSource(comparison.RegistryValue) || IsUnknownSource(comparison.WmiValue))
                continue;

            var risk = comparison.TrustLevel switch
            {
                TrustLevel.Hardware when comparison.Component == "CPU" => SpoofingRisk.High,
                TrustLevel.Hardware => SpoofingRisk.Medium,
                TrustLevel.High => SpoofingRisk.Medium,
                _ => SpoofingRisk.Low
            };

            indicators.Add(new SpoofingIndicator(
                Component: comparison.Component,
                Issue: string.Format("antifake.issue.mismatch|{0}", comparison.Component),
                ExpectedValue: comparison.RegistryValue,
                ActualValue: comparison.WmiValue,
                Risk: risk
            ));
        }

        // Check CPU validity (basic)
        if (report.Cpu != null && !ValidateCpuInfo(report.Cpu))
        {
            if (!indicators.Any(i => i.Component == "CPU"))
            {
                indicators.Add(new SpoofingIndicator(
                    Component: "CPU",
                    Issue: "antifake.issue.cpuInvalid",
                    ExpectedValue: "antifake.expected.standardSpecs",
                    ActualValue: report.Cpu.Name,
                    Risk: SpoofingRisk.High
                ));
            }
        }
        
        // === CPU CROSS-VALIDATION (catch name-only spoofing) ===
        // Compare core/thread/clock from WMI vs what the CPU name claims
        if (report.Cpu != null)
        {
            var cpuCrossCheck = CrossValidateCpuSpecs(report.Cpu);
            if (cpuCrossCheck != null)
            {
                indicators.Add(cpuCrossCheck);
            }
        }

        // Check RAM validity
        if (report.Ram != null && !ValidateRamInfo(report.Ram))
        {
            if (!indicators.Any(i => i.Component == "RAM"))
            {
                indicators.Add(new SpoofingIndicator(
                    Component: "RAM",
                    Issue: "antifake.issue.ramAbnormal",
                    ExpectedValue: "antifake.expected.standardRam",
                    ActualValue: $"{report.Ram.TotalCapacity / 1024 / 1024 / 1024} GB",
                    Risk: SpoofingRisk.Medium
                ));
            }
        }

        // Check for VM environment
        var vmInfo = await DetectVirtualMachineAsync();
        if (vmInfo.IsVM)
        {
            indicators.Add(new SpoofingIndicator(
                Component: "Environment",
                Issue: "antifake.issue.virtualMachine",
                ExpectedValue: "antifake.expected.physicalMachine",
                ActualValue: vmInfo.VmType,
                Risk: SpoofingRisk.Low // informational: a VM is not hardware fraud (P3-14)
            ));
        }

        // Check for spoofing software
        var spoofingSoftware = await DetectSpoofingSoftwareAsync();
        
        // === BIOS AGE VERIFICATION (competitor-inspired: detect old/swapped mainboard) ===
        var biosAge = await CheckBiosAgeAsync(report.Cpu);
        if (biosAge.Warning != null)
        {
            indicators.Add(new SpoofingIndicator(
                Component: "BIOS",
                Issue: biosAge.Warning,
                ExpectedValue: biosAge.ExpectedRange,
                ActualValue: biosAge.BiosDate?.ToString("yyyy-MM-dd") ?? "Unknown",
                Risk: biosAge.Risk
            ));
        }
        if (biosAge.BiosDate != null)
        {
            var biosAgeYears = (DateTime.Now - biosAge.BiosDate.Value).TotalDays / 365.25;
            sourceComparisons.Add(new SourceComparison(
                "BIOS Date", 
                biosAge.BiosDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                string.Create(CultureInfo.InvariantCulture, $"{biosAgeYears:F1} years old"),
                biosAge.Warning == null,
                TrustLevel.High, 
                "BIOS release date — helps detect mainboard swap or refurbished parts"));
        }

        // === EDID PANEL SWAP DETECTION (competitor-inspired: detect display panel replacement) ===
        var panelCheck = await CheckDisplayPanelAsync(biosAge.BiosDate);
        foreach (var indicator in panelCheck.Indicators)
            indicators.Add(indicator);
        foreach (var comparison in panelCheck.Comparisons)
            sourceComparisons.Add(comparison);

        // The VM notice is shown with the indicators but never counts as spoofing evidence (P3-14).
        var spoofingIndicators = indicators.Where(i => i.Component != "Environment").ToList();
        var overallRisk = CalculateOverallRisk(spoofingIndicators, spoofingSoftware);

        return new AntiFakeReport(
            IsSuspicious: spoofingIndicators.Count > 0 || spoofingSoftware.Count > 0,
            OverallRisk: overallRisk,
            Indicators: indicators,
            DetectedSpoofingSoftware: spoofingSoftware,
            SourceComparisons: sourceComparisons,
            ScanTime: DateTime.Now
        )
        {
            IsVirtualMachine = vmInfo.IsVM
        };
    }

    private record RegistryData(string CpuName, string RamSize, string BiosVersion, string SystemModel, string SerialNumber);

    private async Task<RegistryData> GetRegistryDataAsync()
    {
        var cpuName = "N/A";
        var ramSize = "N/A";
        var biosVersion = "N/A";
        var systemModel = "N/A";
        var serialNumber = "N/A";

        try
        {
            // CPU from Registry
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                using var cpuKey = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
                cpuName = cpuKey?.GetValue("ProcessorNameString")?.ToString()?.Trim() ?? "N/A";
            }
        }
        catch {
                    // Intentionally empty - exception swallowed
                }

        try
        {
            // BIOS from Registry
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                using var biosKey = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS");
                biosVersion = biosKey?.GetValue("BIOSVersion")?.ToString() ?? "N/A";
                systemModel = biosKey?.GetValue("SystemProductName")?.ToString() ?? "N/A";
                serialNumber = biosKey?.GetValue("SystemSerialNumber")?.ToString() ?? "N/A";
            }
        }
        catch {
                    // Intentionally empty - exception swallowed
                }

        // NOTE: Do NOT overwrite systemModel with WMI Win32_ComputerSystemProduct here.
        // The Registry column should show the raw Registry value (SystemProductName = internal SKU)
        // to provide a meaningful comparison against the WMI column (commercial name).
        // This is intentional — comparing the SAME source defeats the purpose of cross-validation.

        // Fallback: Get serial from WMI if Registry doesn't have it
        if (string.IsNullOrEmpty(serialNumber) || serialNumber == "N/A")
        {
            try
            {
                var biosItems = await _wmiService.QueryAsync("SELECT SerialNumber FROM Win32_BIOS");
                foreach (var obj in biosItems)
                {
                    var serial = obj.GetValueOrDefault("SerialNumber")?.ToString()?.Trim();
                    if (!string.IsNullOrEmpty(serial) && serial != "None" && serial != "To Be Filled By O.E.M.")
                    {
                        serialNumber = serial;
                        break;
                    }
                }
            }
            catch {
                    // Intentionally empty - exception swallowed
                }
        }

        // Another fallback: Get from Win32_ComputerSystemProduct
        if (string.IsNullOrEmpty(serialNumber) || serialNumber == "N/A")
        {
            try
            {
                var cspItems = await _wmiService.QueryAsync("SELECT IdentifyingNumber FROM Win32_ComputerSystemProduct");
                foreach (var obj in cspItems)
                {
                    var serial = obj.GetValueOrDefault("IdentifyingNumber")?.ToString()?.Trim();
                    if (!string.IsNullOrEmpty(serial) && serial != "None" && serial != "To Be Filled By O.E.M.")
                    {
                        serialNumber = serial;
                        break;
                    }
                }
            }
            catch {
                    // Intentionally empty - exception swallowed
                }
        }

        try
        {
            // RAM from SMBIOS - sum of all physical memory modules
            var ramItems = await _wmiService.QueryAsync("SELECT Capacity FROM Win32_PhysicalMemory");
            long totalBytes = 0;
            foreach (var obj in ramItems)
            {
                totalBytes += Convert.ToInt64(obj.GetValueOrDefault("Capacity") ?? 0, CultureInfo.InvariantCulture);
            }
            if (totalBytes > 0)
            {
                ramSize = $"{totalBytes / 1024 / 1024 / 1024} GB";
            }
        }
        catch {
                    // Intentionally empty - exception swallowed
                }

        return new RegistryData(cpuName, ramSize, biosVersion, systemModel, serialNumber);
    }

    /// <summary>Missing / placeholder values must not count as a successful match.</summary>
    internal static bool IsUnknownSource(string? value) =>
        string.IsNullOrWhiteSpace(value) ||
        value.Equals("N/A", StringComparison.OrdinalIgnoreCase) ||
        value.Equals("Unknown", StringComparison.OrdinalIgnoreCase) ||
        value.Equals("To Be Filled By O.E.M.", StringComparison.OrdinalIgnoreCase) ||
        value.Equals("Default string", StringComparison.OrdinalIgnoreCase);

    private bool CompareCpuNames(string wmi, string registry)
    {
        if (IsUnknownSource(wmi) || IsUnknownSource(registry)) return false;

        var wmiSkuTokens = ExtractCpuSkuTokens(wmi);
        var regSkuTokens = ExtractCpuSkuTokens(registry);

        var wmiNorm = NormalizeCpuName(wmi);
        var regNorm = NormalizeCpuName(registry);

        // Enforce exact SKU/model token match ONLY when BOTH sides expose a concrete model token
        // (e.g. i7-13700H vs i7-6500U -> false, Ryzen 5 5600 vs 5600H -> false),
        // while still allowing generic tier strings like "Intel Core i5" vs "12th Gen Intel(R) Core(TM) i5-1235U".
        if (wmiSkuTokens.Count > 0 && regSkuTokens.Count > 0)
        {
            if (!wmiSkuTokens.SetEquals(regSkuTokens))
                return false;

            var wmiTier = ExtractCpuTierToken(wmi);
            var regTier = ExtractCpuTierToken(registry);
            if (!string.IsNullOrEmpty(wmiTier) && !string.IsNullOrEmpty(regTier) &&
                !string.Equals(wmiTier, regTier, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            bool wmiIntel = wmiNorm.Contains("intel");
            bool regIntel = regNorm.Contains("intel");
            bool wmiAmd = wmiNorm.Contains("amd") || wmiNorm.Contains("ryzen");
            bool regAmd = regNorm.Contains("amd") || regNorm.Contains("ryzen");
            if ((wmiIntel && regAmd) || (wmiAmd && regIntel))
                return false;

            return true;
        }

        return wmiNorm.Contains(regNorm) || regNorm.Contains(wmiNorm) ||
               wmiNorm == regNorm;
    }

    private static string CleanCpuBrandForTokens(string name)
    {
        var cleaned = Regex.Replace(
            name,
            @"\(Detection may be limited by Windows\)",
            "",
            RegexOptions.IgnoreCase);
        cleaned = cleaned
            .Replace("(r)", " ", StringComparison.OrdinalIgnoreCase)
            .Replace("(tm)", " ", StringComparison.OrdinalIgnoreCase)
            .Replace("®", " ")
            .Replace("™", " ");
        cleaned = Regex.Replace(cleaned, @"@\s*\d+(?:\.\d+)?\s*[GM]Hz", " ", RegexOptions.IgnoreCase);
        cleaned = Regex.Replace(cleaned, @"\b\d+(?:st|nd|rd|th)\s+Gen\b", " ", RegexOptions.IgnoreCase);
        cleaned = Regex.Replace(cleaned, @"\s+(?:with|w/)\s+Radeon.*$", " ", RegexOptions.IgnoreCase);
        cleaned = Regex.Replace(cleaned, @"\bCPU\b", " ", RegexOptions.IgnoreCase);
        return Regex.Replace(cleaned, @"\s+", " ").Trim();
    }

    private static HashSet<string> ExtractCpuSkuTokens(string name)
    {
        var tokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var cleaned = CleanCpuBrandForTokens(name);

        // Intel i-series / Core m / Xeon (e.g. i5-1235U, i3-N305, W-11855M)
        foreach (Match m in Regex.Matches(cleaned, @"\b(?:i[3579]|m[357]|e[357]|w)[\s-]+([a-z]?\d{3,5}[a-z0-9]*)\b", RegexOptions.IgnoreCase))
            tokens.Add(m.Groups[1].Value.ToLowerInvariant());

        // Intel Core Ultra / Core 3/5/7/9 3-digit SKUs (e.g. Ultra 7 155H, Ultra 7 Processor 155H, Core 5 120U)
        foreach (Match m in Regex.Matches(cleaned, @"\b(?:ultra|core)\s+[3579]\s+(?:processor\s+)?(\d{3}[a-z]{1,3})\b", RegexOptions.IgnoreCase))
            tokens.Add(m.Groups[1].Value.ToLowerInvariant());

        // Intel N/U-series (e.g. N100, N200, N305, U300)
        foreach (Match m in Regex.Matches(cleaned, @"\b([nu]\d{3,4}|g\d{4}[a-z]?)\b", RegexOptions.IgnoreCase))
            tokens.Add(m.Groups[1].Value.ToLowerInvariant());

        // AMD Ryzen AI 300 (e.g. Ryzen AI 9 HX 370, Ryzen AI 7 350)
        foreach (Match m in Regex.Matches(cleaned, @"\b(?:ai\s+[3579]\s+(?:hx|pro)?\s*)(\d{3})\b", RegexOptions.IgnoreCase))
            tokens.Add(m.Groups[1].Value.ToLowerInvariant());

        // General 4-5 digit CPU model tokens including X3D/HX3D (e.g. 5600, 5600H, 5800X3D, 7945HX3D, 7840HS, 1235U, 13700H, 1065G7)
        foreach (Match m in Regex.Matches(cleaned, @"\b(\d{4,5}(?:[a-z]*3d|[a-z]{0,3}))\b", RegexOptions.IgnoreCase))
            tokens.Add(m.Groups[1].Value.ToLowerInvariant());

        return tokens;
    }

    private static string? ExtractCpuTierToken(string name)
    {
        var cleaned = CleanCpuBrandForTokens(name);
        var iMatch = Regex.Match(cleaned, @"\b(i[3579])\b", RegexOptions.IgnoreCase);
        if (iMatch.Success) return iMatch.Groups[1].Value.ToLowerInvariant();

        var ultraMatch = Regex.Match(cleaned, @"\b(ultra\s+[579])\b", RegexOptions.IgnoreCase);
        if (ultraMatch.Success) return Regex.Replace(ultraMatch.Groups[1].Value.ToLowerInvariant(), @"\s+", "");

        var ryzenMatch = Regex.Match(cleaned, @"\bryzen\s+(?:ai\s+)?([3579])\b", RegexOptions.IgnoreCase);
        if (ryzenMatch.Success) return "ryzen" + ryzenMatch.Groups[1].Value;

        var coreMatch = Regex.Match(cleaned, @"\bcore\s+([3579])\b", RegexOptions.IgnoreCase);
        if (coreMatch.Success) return "core" + coreMatch.Groups[1].Value;

        return null;
    }
    
    private static string NormalizeCpuName(string name)
    {
        var cleaned = Regex.Replace(
            name,
            @"\(Detection may be limited by Windows\)",
            "",
            RegexOptions.IgnoreCase);
        return cleaned.ToLowerInvariant()
            .Replace("(r)", "")
            .Replace("(tm)", "")
            .Replace("®", "")
            .Replace("™", "")
            .Replace(" ", "")
            .Replace("-", "")
            .Replace("@", "")
            .Trim();
    }

    /// <summary>
    /// Compare model names from WMI (commercial name) vs Registry (internal SKU/code).
    /// WMI often returns "HP ProBook 430 G8" while Registry returns "SBKPFV3" (SKU).
    /// These are legitimately different — we only flag mismatch when BOTH look like real model names.
    /// </summary>
    private static string NormalizeModelForComparison(string name)
    {
        var stripped = Regex.Replace(
            name,
            @"\b(Notebook\s+PC|Notebook|Laptop)\b",
            "",
            RegexOptions.IgnoreCase);
        return Regex.Replace(stripped, @"\s+", " ").Trim();
    }

    private bool CompareModelNames(string wmi, string registry)
    {
        if (IsUnknownSource(wmi) || IsUnknownSource(registry)) return false;
        
        // Direct match (case-insensitive)
        if (string.Equals(wmi, registry, StringComparison.OrdinalIgnoreCase)) return true;

        // Strip generic marketing suffixes and collapse whitespace on BOTH sides
        // so e.g. "Surface  5" matches raw SMBIOS "Surface Laptop 5".
        var wmiNorm = NormalizeModelForComparison(wmi);
        var regNorm = NormalizeModelForComparison(registry);
        if (!string.IsNullOrEmpty(wmiNorm) && !string.IsNullOrEmpty(regNorm))
        {
            if (string.Equals(wmiNorm, regNorm, StringComparison.OrdinalIgnoreCase)) return true;
            if (wmiNorm.Contains(regNorm, StringComparison.OrdinalIgnoreCase) ||
                regNorm.Contains(wmiNorm, StringComparison.OrdinalIgnoreCase)) return true;
        }
        
        // Substring match
        if (wmi.Contains(registry, StringComparison.OrdinalIgnoreCase) ||
            registry.Contains(wmi, StringComparison.OrdinalIgnoreCase)) return true;
        
        // One is an internal code (no spaces, alphanumeric only like "SBKPFV3", "83B3", "20Y1S02400")
        // and the other is a commercial name (contains spaces like "HP ProBook 430 G8")
        // → This is NORMAL, not a mismatch
        bool wmiIsCode = !wmi.Contains(' ') && wmi.Length <= 15;
        bool regIsCode = !registry.Contains(' ') && registry.Length <= 15;
        bool wmiIsName = wmi.Contains(' ');
        bool regIsName = registry.Contains(' ');
        
        // If one looks like a code and the other looks like a real name → normal, not spoofed
        if ((wmiIsCode && regIsName) || (regIsCode && wmiIsName)) return true;
        
        // Both are codes → can't tell, assume OK
        if (wmiIsCode && regIsCode) return true;
        
        // Both are names but different → suspicious
        return false;
    }

    private bool CompareRamSizes(string wmi, string registry)
    {
        if (IsUnknownSource(wmi) || IsUnknownSource(registry)) return false;
        
        // Extract numbers
        var wmiNum = ExtractNumber(wmi);
        var regNum = ExtractNumber(registry);
        
        // Allow small difference (rounding)
        return Math.Abs(wmiNum - regNum) <= 1;
    }

    private long ExtractNumber(string s)
    {
        var numStr = new string(s.Where(char.IsDigit).ToArray());
        return long.TryParse(numStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out var num) ? num : 0;
    }

    public async Task<List<string>> DetectSpoofingSoftwareAsync()
    {
        return await Task.Run(() =>
        {
            var detected = new List<string>();
            var processes = Process.GetProcesses();

            foreach (var process in processes)
            {
                using (process)
                {
                    try
                    {
                        var name = process.ProcessName;

                        // Check for actual spoofing tools (high risk)
                        if (SpoofingSoftware.Contains(name))
                        {
                            detected.Add($"antifake.spoofing.toolDetected|{name}");
                        }
                        // Note: Monitoring software is NOT flagged as suspicious
                        // CPU-Z, HWiNFO, etc. are legitimate diagnostic tools
                    }
                    catch {
                        // Intentionally empty - exception swallowed
                    }
                }
            }

            // Check for BIOS editing tools in common locations
            var suspiciousPaths = new[]
            {
                @"C:\Program Files\RW-Everything",
                @"C:\Program Files (x86)\RW-Everything",
                @"C:\DMIEdit",
                @"C:\AMIBCP"
            };

            foreach (var path in suspiciousPaths)
            {
                if (Directory.Exists(path))
                {
                    detected.Add($"antifake.spoofing.directoryFound|{path}");
                }
            }

            return detected;
        });
    }

    public bool ValidateCpuInfo(CpuInfo cpu)
    {
        // Basic validation rules
        if (string.IsNullOrEmpty(cpu.Name) || cpu.Name == "Unknown")
            return false;

        if (cpu.Cores <= 0 || cpu.Threads <= 0)
            return false;

        // Threads should be >= Cores
        if (cpu.Threads < cpu.Cores)
            return false;

        // Max clock speed should be reasonable (500 MHz - 10 GHz to support future CPUs)
        if (cpu.MaxClockSpeed < 500 || cpu.MaxClockSpeed > 10000)
            return false;

        return true;
    }

    public bool ValidateRamInfo(RamInfo ram)
    {
        // Real machines ship power-of-2 modules or common mixed combos
        // (4+2=6, 8+4=12, 16+4=20, 32+8=40...), so any even total inside a
        // physically plausible range is legitimate.
        const double bytesPerGb = 1024.0 * 1024 * 1024;
        double exactGb = ram.TotalCapacity / bytesPerGb;
        long gbSize = ram.TotalCapacity / 1024 / 1024 / 1024;

        if (gbSize < 2 || gbSize > 1024) return false;

        // Even totals are standard module combinations
        if (gbSize % 2 == 0) return true;

        // Odd integer GB totals are only plausible for 3GB (2+1GB) or when byte-level
        // truncation fell just below an even capacity (e.g. 15.8 GB -> 15 GB).
        if (gbSize == 3) return true;
        return Math.Round(exactGb) % 2 == 0;
    }

    /// <summary>
    /// Cross-validate CPU name vs actual core/thread/clock specs.
    /// Catches registry-only spoofing (e.g., i3 renamed to i7 but only has 2 cores).
    /// </summary>
    private SpoofingIndicator? CrossValidateCpuSpecs(CpuInfo cpu)
    {
        var name = cpu.Name?.ToUpperInvariant() ?? "";
        var issues = new List<string>();
        
        // Intel CPU cross-validation. Do not infer a minimum core count from an
        // i9/Core/Ultra tier label: legitimate SKUs vary (for example the
        // i9-8950HK is 6C/12T), and Windows/BIOS can expose fewer active cores.
        // A core-count mismatch is only actionable when it comes from a
        // maintained exact-SKU specification source, which we do not have here.
        if (name.Contains("INTEL"))
        {
            // Intel Core Ultra 7 / i7: min 2 cores (1st gen mobile Arrandale = 2C/4T)
            if (name.Contains("ULTRA 7") || name.Contains("I7") || name.Contains("CORE 7"))
            {
                if (cpu.Cores < 2)
                    issues.Add($"antifake.cpu.tooFewCores|i7/Ultra 7|{cpu.Cores}|2");
                if (cpu.Threads < 4)
                    issues.Add($"antifake.cpu.tooFewThreads|i7/Ultra 7|{cpu.Threads}|4");
            }
            // Intel Core Ultra 5 / i5: min 2 cores (mobile Arrandale/Ivy Bridge = 2C)
            else if (name.Contains("ULTRA 5") || name.Contains("I5") || name.Contains("CORE 5"))
            {
                if (cpu.Cores < 2)
                    issues.Add($"antifake.cpu.tooFewCores|i5/Ultra 5|{cpu.Cores}|2");
            }
        }
        // AMD CPU cross-validation (word-bounded RYZEN 9/7/5/3 so Radeon R7/R5 APUs don't match)
        else if (name.Contains("AMD"))
        {
            // Ryzen 9: min 6 cores (all Ryzen 9 have 8+ but use 6 for safety)
            if (Regex.IsMatch(name, @"\bRYZEN\s+9\b"))
            {
                if (cpu.Cores < 6)
                    issues.Add($"antifake.cpu.tooFewCores|Ryzen 9|{cpu.Cores}|8");
            }
            // Ryzen 7: min 4 cores (Ryzen 7 3750H/3700U = 4C/8T)
            else if (Regex.IsMatch(name, @"\bRYZEN\s+7\b"))
            {
                if (cpu.Cores < 4)
                    issues.Add($"antifake.cpu.tooFewCores|Ryzen 7|{cpu.Cores}|4");
            }
            // Ryzen 5: min 2 cores (safety threshold — all Ryzen 5 have 4+)
            else if (Regex.IsMatch(name, @"\bRYZEN\s+5\b"))
            {
                if (cpu.Cores < 2)
                    issues.Add($"antifake.cpu.tooFewCores|Ryzen 5|{cpu.Cores}|4");
            }
            // Ryzen 3: min 2 cores (all Ryzen 3 have 2+ cores)
            else if (Regex.IsMatch(name, @"\bRYZEN\s+3\b"))
            {
                if (cpu.Cores < 2)
                    issues.Add($"antifake.cpu.tooFewCores|Ryzen 3|{cpu.Cores}|2");
            }
        }
        
        // Generic check: CPU name claims high-end but specs say otherwise
        // Use a 500 MHz floor so legitimate low-base-clock U/G7/Y ultrabooks
        // (e.g. i7-1065G7 1300 MHz, i7-1250U 1100 MHz) don't false-positive.
        if (name.Contains("ULTRA 9") || name.Contains("ULTRA 7") || 
            name.Contains("I7") || name.Contains("I9") || 
            Regex.IsMatch(name, @"\bRYZEN\s+[79]\b"))
        {
            if (cpu.MaxClockSpeed > 0 && cpu.MaxClockSpeed < 500)
                issues.Add($"antifake.cpu.lowClock|{cpu.MaxClockSpeed}");
        }

        if (issues.Count > 0)
        {
            return new SpoofingIndicator(
                Component: "CPU",
                Issue: "antifake.issue.cpuSpecsMismatch",
                ExpectedValue: string.Join("; ", issues),
                ActualValue: $"{cpu.Name} ({cpu.Cores}C/{cpu.Threads}T @ {cpu.MaxClockSpeed}MHz)",
                Risk: SpoofingRisk.Critical
            );
        }
        
        return null;
    }

    private static SpoofingRisk CalculateOverallRisk(
        List<SpoofingIndicator> indicators, 
        List<string> spoofingSoftware)
    {
        if (indicators.Any(i => i.Risk == SpoofingRisk.Critical))
            return SpoofingRisk.Critical;

        if (spoofingSoftware.Count > 2 || indicators.Any(i => i.Risk == SpoofingRisk.High))
            return SpoofingRisk.High;

        if (spoofingSoftware.Count > 0 || indicators.Any(i => i.Risk == SpoofingRisk.Medium))
            return SpoofingRisk.Medium;

        if (indicators.Count > 0)
            return SpoofingRisk.Low;

        return SpoofingRisk.None;
    }

    /// <summary>
    /// Detect if running in a virtual machine environment
    /// Checks for Hyper-V, VMware, VirtualBox, QEMU, Parallels
    /// </summary>
    public async Task<(bool IsVM, string VmType)> DetectVirtualMachineAsync()
    {
        return await Task.Run(async () =>
        {
            try
            {
                // Check 1: WMI ComputerSystem - specific hypervisors BEFORE generic "VIRTUAL"/VMware
                var csItems = await _wmiService.QueryAsync("SELECT Model, Manufacturer FROM Win32_ComputerSystem");
                foreach (var obj in csItems)
                {
                    var model = obj.GetValueOrDefault("Model")?.ToString()?.ToUpperInvariant() ?? "";
                    var manufacturer = obj.GetValueOrDefault("Manufacturer")?.ToString()?.ToUpperInvariant() ?? "";
                    
                    if (model.Contains("VIRTUALBOX") || manufacturer.Contains("INNOTEK") || manufacturer.Contains("ORACLE"))
                        return (true, "VirtualBox");
                    if (manufacturer.Contains("MICROSOFT") && model.Contains("VIRTUAL"))
                        return (true, "Hyper-V");
                    if (manufacturer.Contains("PARALLELS") || model.Contains("PARALLELS"))
                        return (true, "Parallels");
                    if (manufacturer.Contains("QEMU") || model.Contains("QEMU") || model.Contains("KVM"))
                        return (true, "QEMU/KVM");
                    if (manufacturer.Contains("XEN") || model.Contains("XEN"))
                        return (true, "Xen");
                    if (manufacturer.Contains("VMWARE") || model.Contains("VMWARE") || model.Contains("VIRTUAL"))
                        return (true, "VMware");
                }

                // Check 2: BIOS - SerialNumber or Version contains VM indicators
                var biosItems = await _wmiService.QueryAsync("SELECT SerialNumber, Version FROM Win32_BIOS");
                foreach (var obj in biosItems)
                {
                    var serial = obj.GetValueOrDefault("SerialNumber")?.ToString()?.ToUpperInvariant() ?? "";
                    var version = obj.GetValueOrDefault("Version")?.ToString()?.ToUpperInvariant() ?? "";
                    
                    if (serial.Contains("VBOX") || version.Contains("VBOX") || version.Contains("VIRTUALBOX"))
                        return (true, "VirtualBox");
                    if (version.Contains("HYPER-V") || serial.Contains("YOURKIT"))
                        return (true, "Hyper-V");
                    if (serial.Contains("VMWARE") || version.Contains("VMWARE"))
                        return (true, "VMware");
                }

                // Check 3: Baseboard - Product contains VM indicators (specific before generic "VIRTUAL")
                var bbItems = await _wmiService.QueryAsync("SELECT Product, Manufacturer FROM Win32_BaseBoard");
                foreach (var obj in bbItems)
                {
                    var product = obj.GetValueOrDefault("Product")?.ToString()?.ToUpperInvariant() ?? "";
                    var manufacturer = obj.GetValueOrDefault("Manufacturer")?.ToString()?.ToUpperInvariant() ?? "";
                    
                    if (product.Contains("VIRTUALBOX") || manufacturer.Contains("ORACLE") || manufacturer.Contains("INNOTEK"))
                        return (true, "VirtualBox");
                    if (manufacturer.Contains("MICROSOFT") && product.Contains("VIRTUAL"))
                        return (true, "Hyper-V");
                    if (manufacturer.Contains("PARALLELS") || product.Contains("PARALLELS"))
                        return (true, "Parallels");
                    if (manufacturer.Contains("QEMU") || product.Contains("QEMU"))
                        return (true, "QEMU/KVM");
                    if (manufacturer.Contains("VMWARE") || product.Contains("VMWARE") || product.Contains("VIRTUAL"))
                        return (true, "VMware");
                }

                // Check 4: Registry - Hyper-V specific
                if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                {
                    using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Virtual Machine\Guest\Parameters");
                    if (key != null)
                    {
                        var hostName = key.GetValue("HostName")?.ToString();
                        if (!string.IsNullOrEmpty(hostName))
                            return (true, "Hyper-V");
                    }
                }

                // Check 5: Known VM processes
                var vmProcesses = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    { "vmtoolsd", "VMware" },
                    { "vmwaretray", "VMware" },
                    { "vmwareuser", "VMware" },
                    { "VBoxService", "VirtualBox" },
                    { "VBoxTray", "VirtualBox" },
                    { "prl_tools", "Parallels" },
                    { "prl_cc", "Parallels" }
                };

                var processes = Process.GetProcesses();
                try
                {
                    foreach (var proc in processes)
                    {
                        try
                        {
                            if (vmProcesses.TryGetValue(proc.ProcessName, out var vmType))
                                return (true, vmType);
                        }
                        catch {
                            // Intentionally empty - exception swallowed
                        }
                    }
                }
                finally
                {
                    foreach (var proc in processes)
                    {
                        try { proc.Dispose(); } catch { /* ignore */ }
                    }
                }

                return (false, "Physical Machine");
            }
            catch
            {
                return (false, "Unknown");
            }
        });
    }

    // ============= BIOS Age Verification =============

    private record BiosAgeResult(DateTime? BiosDate, string? Warning, string ExpectedRange, SpoofingRisk Risk);

    private async Task<BiosAgeResult> CheckBiosAgeAsync(CpuInfo? cpu)
    {
        try
        {
            var biosItems = await _wmiService.QueryAsync("SELECT ReleaseDate FROM Win32_BIOS");
            var biosObj = biosItems?.FirstOrDefault();
            if (biosObj == null)
                return new BiosAgeResult(null, null, "", SpoofingRisk.None);

            var releaseDateStr = biosObj.GetValueOrDefault("ReleaseDate")?.ToString();
            if (string.IsNullOrEmpty(releaseDateStr))
                return new BiosAgeResult(null, null, "", SpoofingRisk.None);

            // WMI date format: 20230115000000.000000+000
            DateTime biosDate;
            if (releaseDateStr.Length >= 8)
            {
                var dateStr = releaseDateStr[..8]; // YYYYMMDD
                if (!DateTime.TryParseExact(dateStr, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out biosDate))
                    return new BiosAgeResult(null, null, "", SpoofingRisk.None);
            }
            else
            {
                return new BiosAgeResult(null, null, "", SpoofingRisk.None);
            }

            var ageYears = (DateTime.Now - biosDate).TotalDays / 365.25;

            // If BIOS is unreasonably old (>15 years) or in the future, flag it
            if (ageYears > 15)
            {
                return new BiosAgeResult(biosDate,
                    string.Format("antifake.issue.biosOld|{0:F0}", ageYears),
                    "antifake.expected.biosAge", SpoofingRisk.Medium);
            }
            if (ageYears < -0.5)
            {
                return new BiosAgeResult(biosDate,
                    "antifake.issue.biosFuture",
                    "antifake.expected.biosPastDate", SpoofingRisk.High);
            }

            return new BiosAgeResult(biosDate, null, $"{ageYears:F1} years", SpoofingRisk.None);
        }
        catch
        {
            return new BiosAgeResult(null, null, "", SpoofingRisk.None);
        }
    }

    // ============= Display Panel Swap Detection =============

    private record DisplayPanelResult(List<SpoofingIndicator> Indicators, List<SourceComparison> Comparisons);

    private async Task<DisplayPanelResult> CheckDisplayPanelAsync(DateTime? biosDate)
    {
        var indicators = new List<SpoofingIndicator>();
        var comparisons = new List<SourceComparison>();

        try
        {
            if (_displayTestService == null)
                return new DisplayPanelResult(indicators, comparisons);

            // Get display panel manufacture year via WMI (from EDID data)
            await Task.Run(() =>
            {
                try
                {
                    var panelRows = NativeWmiClient.Query(
                        "SELECT YearOfManufacture, UserFriendlyName, ManufacturerName FROM WmiMonitorID",
                        @"root\wmi");
                    var monitorIndex = 0;
                    foreach (var monitor in panelRows)
                    {
                        monitorIndex++;
                        var year = Convert.ToInt32(monitor.GetValueOrDefault("YearOfManufacture") ?? 0, CultureInfo.InvariantCulture);
                        
                        // Build descriptive label from EDID data
                        var friendlyName = DecodeWmiCharArray(monitor.GetValueOrDefault("UserFriendlyName"));
                        var mfgName = DecodeWmiCharArray(monitor.GetValueOrDefault("ManufacturerName"));
                        
                        string displayLabel;
                        if (!string.IsNullOrWhiteSpace(friendlyName))
                            displayLabel = $"Panel: {friendlyName}";
                        else if (!string.IsNullOrWhiteSpace(mfgName))
                            displayLabel = $"Panel: {mfgName}";
                        else
                            displayLabel = $"Panel {monitorIndex}";
                        
                        if (year > 0)
                        {
                            var currentYear = DateTime.Now.Year;
                            var panelAge = currentYear - year;
                            var plausibleYear = IsPlausiblePanelManufactureYear(year, currentYear);
                            if (!plausibleYear)
                            {
                                indicators.Add(new SpoofingIndicator(
                                    Component: displayLabel,
                                    Issue: "antifake.issue.panelMetadataInvalid",
                                    ExpectedValue: $"1990-{currentYear + 1}",
                                    ActualValue: $"Panel year: {year}",
                                    Risk: SpoofingRisk.Medium
                                ));
                            }

                            var biosComparisonLabel = biosDate.HasValue
                                ? $"BIOS year: {biosDate.Value.Year}"
                                : "BIOS year: N/A";
                            comparisons.Add(new SourceComparison(
                                displayLabel, $"Panel year: {year}", biosComparisonLabel,
                                plausibleYear, TrustLevel.Low,
                                $"EDID metadata only; reported panel age: {panelAge} years — not proof of factory origin"));
                        }
                    }
                }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[AntiFakeService] WmiMonitorID not available: {ex.Message}"); }
            });
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[AntiFakeService] EDID/WmiMonitor not available: {ex.Message}");
        }

        return new DisplayPanelResult(indicators, comparisons);
    }

    internal static bool IsPlausiblePanelManufactureYear(int year, int currentYear)
    {
        return year >= 1990 && year <= currentYear + 1;
    }

    /// <summary>
    /// Decode WmiMonitorID char array (UInt16[]) to string.
    /// EDID stores names as arrays of character codes.
    /// </summary>
    private static string DecodeWmiCharArray(object? wmiValue)
    {
        try
        {
            if (wmiValue is ushort[] charArray)
            {
                var chars = charArray.Where(c => c != 0).Select(c => (char)c).ToArray();
                return new string(chars).Trim();
            }
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[AntiFakeService] DecodeWmiCharArray failed: {ex.Message}"); }
        return "";
    }
}
