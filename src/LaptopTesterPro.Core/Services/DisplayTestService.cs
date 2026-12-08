using System.Management;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Vortice.DXGI;

namespace LaptopTesterPro.Core.Services;

public class DisplayTestService : IDisplayTestService
{
    [DllImport("user32.dll")]
    private static extern bool EnumDisplayDevices(string? lpDevice, uint iDevNum, ref DISPLAY_DEVICE lpDisplayDevice, uint dwFlags);

    [DllImport("user32.dll")]
    private static extern bool EnumDisplaySettings(string? lpszDeviceName, int iModeNum, ref DEVMODE lpDevMode);

    private const int ENUM_CURRENT_SETTINGS = -1;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    private struct DISPLAY_DEVICE
    {
        public int cb;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceString;
        public int StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceKey;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    private struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string dmDeviceName;
        public short dmSpecVersion;
        public short dmDriverVersion;
        public short dmSize;
        public short dmDriverExtra;
        public int dmFields;
        public int dmPositionX;
        public int dmPositionY;
        public int dmDisplayOrientation;
        public int dmDisplayFixedOutput;
        public short dmColor;
        public short dmDuplex;
        public short dmYResolution;
        public short dmTTOption;
        public short dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel;
        public int dmPelsWidth;
        public int dmPelsHeight;
        public int dmDisplayFlags;
        public int dmDisplayFrequency;
        public int dmICMMethod;
        public int dmICMIntent;
        public int dmMediaType;
        public int dmDitherType;
        public int dmReserved1;
        public int dmReserved2;
        public int dmPanningWidth;
        public int dmPanningHeight;
    }

    private const int DISPLAY_DEVICE_ATTACHED_TO_DESKTOP = 0x1;
    private const int DISPLAY_DEVICE_PRIMARY_DEVICE = 0x4;
    private const int DISPLAY_DEVICE_MIRRORING_DRIVER = 0x8;
    private const int DISPLAY_DEVICE_ACTIVE = 0x1;
    private const int EDD_GET_DEVICE_INTERFACE_NAME = 0x1;

    public async Task<DisplayInfo> GetDisplayInfoAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var displays = await GetAllDisplaysAsync();
        return displays.FirstOrDefault(d => d.IsPrimary) ?? displays.FirstOrDefault()
            ?? new DisplayInfo("Unknown", 0, 0, 0, 0, true);
    }

    public async Task<List<DisplayInfo>> GetAllDisplaysAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await Task.Run(() =>
        {
            var displays = new List<DisplayInfo>();
            var panelInfos = GetRegistryPanelInfos();

            try
            {
                var adapter = new DISPLAY_DEVICE();
                adapter.cb = Marshal.SizeOf(adapter);
                uint adapterIndex = 0;

                while (EnumDisplayDevices(null, adapterIndex, ref adapter, 0))
                {
                    var isActiveDesktopAdapter =
                        (adapter.StateFlags & DISPLAY_DEVICE_ATTACHED_TO_DESKTOP) != 0 &&
                        (adapter.StateFlags & DISPLAY_DEVICE_MIRRORING_DRIVER) == 0;

                    if (isActiveDesktopAdapter)
                    {
                        var devMode = new DEVMODE();
                        devMode.dmSize = (short)Marshal.SizeOf(devMode);

                        if (EnumDisplaySettings(adapter.DeviceName, ENUM_CURRENT_SETTINGS, ref devMode))
                        {
                            var adaptersArePrimary = (adapter.StateFlags & DISPLAY_DEVICE_PRIMARY_DEVICE) != 0;
                            var monitors = GetActiveMonitors(adapter.DeviceName);
                            if (monitors.Count == 0)
                            {
                                monitors.Add(new MonitorIdentity(string.Empty, adapter.DeviceString, adapter.DeviceID));
                            }

                            foreach (var monitor in monitors)
                            {
                                var panel = MatchPanel(panelInfos, monitor.DeviceId);
                                var capability = GetOutputCapability(devMode.dmPositionX, devMode.dmPositionY);
                                if (panel != null)
                                {
                                    panel = panel with { Capability = capability };
                                }
                                else if (capability != null)
                                {
                                    panel = new PanelInfo(
                                        "Unknown",
                                        "Unknown",
                                        string.Empty,
                                        string.Empty,
                                        0,
                                        0,
                                        Capability: capability);
                                }

                                var name = BuildDisplayName(panel, monitor.Description, adapter.DeviceString);
                                var isPrimary = adaptersArePrimary && devMode.dmPositionX == 0 && devMode.dmPositionY == 0;
                                displays.Add(new DisplayInfo(
                                    name,
                                    devMode.dmPelsWidth,
                                    devMode.dmPelsHeight,
                                    devMode.dmDisplayFrequency,
                                    devMode.dmBitsPerPel,
                                    isPrimary,
                                    panel));
                            }
                        }
                    }

                    adapter.cb = Marshal.SizeOf(adapter);
                    adapterIndex++;
                }

                // Fallback to WMI if no displays found
                if (displays.Count == 0)
                {
                    using var searcher = new ManagementObjectSearcher("SELECT * FROM Win32_VideoController");
                    using var videoResults = searcher.Get();
                    foreach (ManagementObject video in videoResults)
                    {
                        using (video)
                        {
                            var name = video["Name"]?.ToString() ?? "Unknown";
                            var width = Convert.ToInt32(video["CurrentHorizontalResolution"] ?? 0);
                            var height = Convert.ToInt32(video["CurrentVerticalResolution"] ?? 0);
                            var refresh = Convert.ToInt32(video["CurrentRefreshRate"] ?? 60);
                            var bits = Convert.ToInt32(video["CurrentBitsPerPixel"] ?? 32);

                            displays.Add(new DisplayInfo(name, width, height, refresh, bits, displays.Count == 0));
                        }
                    }
                }

                if (displays.All(display => !display.IsPrimary))
                {
                    var first = displays.FirstOrDefault();
                    if (first != null)
                    {
                        displays[0] = first with { IsPrimary = true };
                    }
                }
            }

            catch
            {
                // Intentionally empty - exception swallowed
            }

            return displays;
        });
    }

    private static List<MonitorIdentity> GetActiveMonitors(string adapterDeviceName)
    {
        var results = new List<MonitorIdentity>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var monitor = new DISPLAY_DEVICE();
        monitor.cb = Marshal.SizeOf(monitor);
        uint monitorIndex = 0;

        while (EnumDisplayDevices(adapterDeviceName, monitorIndex, ref monitor, EDD_GET_DEVICE_INTERFACE_NAME))
        {
            if (IsActiveMonitorState(monitor.StateFlags) &&
                !string.IsNullOrWhiteSpace(monitor.DeviceID) &&
                seen.Add(monitor.DeviceID))
            {
                results.Add(new MonitorIdentity(monitor.DeviceName, monitor.DeviceString, monitor.DeviceID));
            }

            monitor.cb = Marshal.SizeOf(monitor);
            monitorIndex++;
        }

        return results;
    }

    private static List<RegistryPanel> GetRegistryPanelInfos()
    {
        var results = new List<RegistryPanel>();
        try
        {
            using var displayRoot = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\DISPLAY");
            if (displayRoot == null)
            {
                return results;
            }

            foreach (var vendorId in displayRoot.GetSubKeyNames())
            {
                using var vendorKey = displayRoot.OpenSubKey(vendorId);
                if (vendorKey == null) continue;

                foreach (var instanceId in vendorKey.GetSubKeyNames())
                {
                    using var parameters = vendorKey.OpenSubKey(instanceId + @"\Device Parameters");
                    if (parameters == null) continue;

                    var edid = ReadEdid(parameters, out var metadataSource);
                    if (!EdidParser.TryParse(edid, out var parsed)) continue;

                    var panel = new PanelInfo(
                        parsed.ManufacturerCode,
                        EdidParser.GetManufacturerName(parsed.ManufacturerCode),
                        parsed.ProductCode,
                        parsed.SerialNumber,
                        parsed.ManufactureYear,
                        parsed.ManufactureWeek,
                        parsed.PanelType,
                        parsed.ModelName,
                        parsed.NativeWidth,
                        parsed.NativeHeight,
                        Math.Round(parsed.DiagonalInches, 1),
                        parsed.PhysicalWidthMm,
                        parsed.PhysicalHeightMm,
                        parsed.PreferredRefreshRateHz,
                        MetadataSource: metadataSource);
                    results.Add(new RegistryPanel($"DISPLAY\\{vendorId}\\{instanceId}", panel));
                }
            }
        }
        catch
        {
            System.Diagnostics.Debug.WriteLine("[DisplayTestService] Raw monitor EDID is not available.");
        }

        return results;
    }

    private static byte[]? ReadEdid(Microsoft.Win32.RegistryKey parameters, out PanelMetadataSource metadataSource)
    {
        metadataSource = PanelMetadataSource.None;
        var rawEdid = parameters.GetValue("EDID") as byte[];
        var overrideBlocks = new Dictionary<int, byte[]>();

        using (var overrideKey = parameters.OpenSubKey("EDID_OVERRIDE"))
        {
            if (overrideKey != null)
            {
                foreach (var valueName in overrideKey.GetValueNames())
                {
                    if (int.TryParse(valueName, out var blockNumber) &&
                        overrideKey.GetValue(valueName) is byte[] block)
                    {
                        overrideBlocks[blockNumber] = block;
                    }
                }
            }
        }

        // Retain compatibility with older local builds that used this non-standard value.
        if (parameters.GetValue("EDID_OVERWRITE") is byte[] legacyOverride)
        {
            overrideBlocks.TryAdd(0, legacyOverride);
        }

        var effectiveEdid = ApplyEdidOverrides(rawEdid, overrideBlocks, out var overrideApplied);
        metadataSource = overrideApplied
            ? PanelMetadataSource.EdidOverride
            : effectiveEdid != null
                ? PanelMetadataSource.Edid
                : PanelMetadataSource.None;
        return effectiveEdid;
    }

    internal static byte[]? ApplyEdidOverrides(
        byte[]? rawEdid,
        IReadOnlyDictionary<int, byte[]> overrideBlocks,
        out bool overrideApplied)
    {
        overrideApplied = false;
        var validBlocks = overrideBlocks
            .Where(pair => pair.Key >= 0 && pair.Value.Length == 128)
            .OrderBy(pair => pair.Key)
            .ToArray();

        if (rawEdid == null && validBlocks.All(pair => pair.Key != 0))
        {
            return null;
        }

        var requiredLength = Math.Max(
            rawEdid?.Length ?? 0,
            validBlocks.Length == 0 ? 0 : (validBlocks[^1].Key + 1) * 128);
        if (requiredLength == 0)
        {
            return null;
        }

        var effectiveEdid = new byte[requiredLength];
        rawEdid?.CopyTo(effectiveEdid, 0);
        foreach (var (blockNumber, block) in validBlocks)
        {
            block.CopyTo(effectiveEdid, blockNumber * 128);
            overrideApplied = true;
        }

        return effectiveEdid;
    }

    private static PanelInfo? MatchPanel(List<RegistryPanel> panels, string deviceId)
    {
        if (panels.Count == 0 || string.IsNullOrWhiteSpace(deviceId))
        {
            return null;
        }

        var normalizedDeviceId = NormalizeDeviceInstance(deviceId);
        var exactMatch = panels.FirstOrDefault(panel => NormalizeDeviceInstance(panel.InstancePath) == normalizedDeviceId);
        if (exactMatch != null)
        {
            return exactMatch.Info;
        }

        var hardwareToken = normalizedDeviceId
            .Split('\\', StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault();
        if (string.IsNullOrWhiteSpace(hardwareToken))
        {
            return null;
        }

        var matches = panels.Where(panel =>
        {
            var expected = $"{panel.Info.ManufacturerCode}{panel.Info.ProductCode}";
            return string.Equals(hardwareToken, expected, StringComparison.OrdinalIgnoreCase);
        }).ToList();

        if (matches.Count <= 1)
        {
            return matches.FirstOrDefault()?.Info;
        }

        var uid = normalizedDeviceId.Split('\\').LastOrDefault(value => !string.IsNullOrWhiteSpace(value));
        return matches.FirstOrDefault(panel => NormalizeDeviceInstance(panel.InstancePath).EndsWith(uid ?? "", StringComparison.OrdinalIgnoreCase))?.Info
            ?? matches[0].Info;
    }

    internal static string NormalizeDeviceInstance(string value)
    {
        var normalized = value.Trim().ToUpperInvariant().Replace('/', '\\');
        if (normalized.StartsWith(@"\\?\", StringComparison.Ordinal))
        {
            normalized = normalized[4..];
        }

        normalized = normalized.Replace('#', '\\');
        normalized = Regex.Replace(normalized, @"\\\{[0-9A-F-]{36}\}$", string.Empty);
        foreach (var prefix in (string[])["DISPLAY\\", "MONITOR\\"])
        {
            if (normalized.StartsWith(prefix, StringComparison.Ordinal))
            {
                normalized = normalized[prefix.Length..];
            }
        }

        return normalized.Trim('\\');
    }

    internal static bool IsActiveMonitorState(int stateFlags)
    {
        return (stateFlags & DISPLAY_DEVICE_ACTIVE) != 0;
    }

    private static string BuildDisplayName(PanelInfo? panel, string monitorDescription, string adapterDescription)
    {
        if (panel != null && !string.IsNullOrWhiteSpace(panel.ModelName))
        {
            return panel.ModelName;
        }

        if (!IsGenericMonitorName(monitorDescription))
        {
            return monitorDescription;
        }

        if (panel != null && !string.IsNullOrWhiteSpace(panel.ManufacturerName))
        {
            var model = string.IsNullOrWhiteSpace(panel.ModelName) ? panel.ProductCode : panel.ModelName;
            return string.IsNullOrWhiteSpace(model) ? panel.ManufacturerName : $"{panel.ManufacturerName} {model}";
        }

        return IsGenericMonitorName(adapterDescription) ? "Display" : adapterDescription;
    }

    private static bool IsGenericMonitorName(string value)
    {
        return string.IsNullOrWhiteSpace(value) ||
               value.Contains("PnP Monitor", StringComparison.OrdinalIgnoreCase) ||
               value.Equals("Display", StringComparison.OrdinalIgnoreCase);
    }

    private static DisplayCapability? GetOutputCapability(int positionX, int positionY)
    {
        try
        {
            using var factory = DXGI.CreateDXGIFactory1<IDXGIFactory2>();
            for (uint adapterIndex = 0; factory.EnumAdapters1(adapterIndex, out var adapter).Success; adapterIndex++)
            {
                if (adapter == null) continue;
                using (adapter)
                {
                    for (uint outputIndex = 0; adapter.EnumOutputs(outputIndex, out var output).Success; outputIndex++)
                    {
                        if (output == null) continue;
                        using (output)
                        {
                            var bounds = output.Description.DesktopCoordinates;
                            var containsPoint =
                                positionX >= bounds.Left && positionX < bounds.Right &&
                                positionY >= bounds.Top && positionY < bounds.Bottom;
                            if (!containsPoint) continue;

                            using var output6 = output.QueryInterfaceOrNull<IDXGIOutput6>();
                            if (output6 == null) return null;

                            var desc = output6.Description1;
                            return new DisplayCapability(
                                (int)desc.BitsPerColor,
                                desc.ColorSpace.ToString(),
                                desc.ColorSpace == ColorSpaceType.RgbFullG2084NoneP2020,
                                desc.RedPrimary[0],
                                desc.RedPrimary[1],
                                desc.GreenPrimary[0],
                                desc.GreenPrimary[1],
                                desc.BluePrimary[0],
                                desc.BluePrimary[1],
                                desc.WhitePoint[0],
                                desc.WhitePoint[1],
                                desc.MinLuminance,
                                desc.MaxLuminance,
                                desc.MaxFullFrameLuminance);
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[DisplayTestService] DXGI capability query failed: {ex.Message}");
        }

        return null;
    }

    private sealed record MonitorIdentity(string DeviceName, string Description, string DeviceId);

    private sealed record RegistryPanel(string InstancePath, PanelInfo Info);

    /// <summary>
    /// Returns a list of test colors for dead pixel detection.
    /// The UI should display each color fullscreen and let the user inspect for anomalies.
    /// </summary>
    public static List<DeadPixelTestInfo> GetDeadPixelTestColors()
    {
        return new List<DeadPixelTestInfo>
        {
            new("Red",   "#FF0000", "Look for black dots or pixels stuck on other colors against the red background"),
            new("Green", "#00FF00", "Look for black dots or pixels stuck on other colors against the green background"),
            new("Blue",  "#0000FF", "Look for black dots or pixels stuck on other colors against the blue background"),
            new("White", "#FFFFFF", "Dead pixels appear as black/dark dots against the white background — easiest to spot"),
            new("Black", "#000000", "Stuck/hot pixels appear as bright dots (red, green, blue, or white) against the black background"),
            new("Gray",  "#808080", "50% gray helps reveal sub-pixel defects and uneven backlighting/clouding"),
        };
    }
}
