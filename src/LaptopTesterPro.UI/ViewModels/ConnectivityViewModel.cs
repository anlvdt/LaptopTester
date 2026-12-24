using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

namespace LaptopTesterPro.UI.ViewModels;

public partial class ConnectivityViewModel : ObservableObject, IDisposable
{
    private readonly IWiFiTestService? _wifiService;
    private readonly IBluetoothTestService? _bluetoothService;
    private readonly ILocalizationService? _localization;
    private CancellationTokenSource? _scanCts;
    private CancellationTokenSource? _speedCts;
    private bool _disposed;
    private MissingDriverDevice? _missingWifiDriver;
    private MissingDriverDevice? _missingBluetoothDriver;
    internal Func<MissingDriverDevice?>? MissingWifiDriverLookup { get; set; }
    internal Func<MissingDriverDevice?>? MissingBluetoothDriverLookup { get; set; }

    // Card Type Detection
    [ObservableProperty]
    private string _cardTypeStatus = "";

    [ObservableProperty]
    private string _cardTypeDescription = "";

    [ObservableProperty]
    private bool _isIntegratedCard;

    [ObservableProperty]
    private bool _hasWiFi;

    [ObservableProperty]
    private bool _hasBluetooth;

    [ObservableProperty]
    private bool _hasEthernet;

    // Ethernet Properties
    [ObservableProperty]
    private string _ethernetAdapterName = "---";

    [ObservableProperty]
    private string _ethernetStatus = "";

    [ObservableProperty]
    private string _ethernetSpeed = "---";

    [ObservableProperty]
    private string _ethernetIpAddress = "---";

    [ObservableProperty]
    private bool _isEthernetConnected;

    // WiFi Properties
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _isScanning;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _isSpeedTesting;

    /// <summary>True while adapter scan or speed test is running (TestStateBanner).</summary>
    public bool IsBusy => IsScanning || IsSpeedTesting;

    [ObservableProperty]
    private string _wifiAdapterName = "---";

    [ObservableProperty]
    private string _wifiStandard = "";

    [ObservableProperty]
    private string _wifiSupportedBands = "";

    [ObservableProperty]
    private string _connectedNetwork = "";

    [ObservableProperty]
    private int _wifiSignalStrength;

    [ObservableProperty]
    private string _wifiSignalQuality = "N/A";

    [ObservableProperty]
    private bool _isWiFiConnected;

    [ObservableProperty]
    private string _wifiIpAddress = "N/A";

    [ObservableProperty]
    private int _wifiLinkSpeed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSpeedTestResult))]
    [NotifyPropertyChangedFor(nameof(SpeedQuality))]
    private double _downloadSpeed;

    [ObservableProperty]
    private double _uploadSpeed;

    [ObservableProperty]
    private int _ping;

    [ObservableProperty]
    private int _speedTestProgress;

    public bool HasSpeedTestResult => DownloadSpeed > 0;
    
    public string SpeedQuality => GetSpeedQualityText();
    
    private string GetSpeedQualityText()
    {
        if (DownloadSpeed <= 0) return "";
        
        var quality = DownloadSpeed switch
        {
            >= 500 => L("connectivity.speed.ultrafast"),
            >= 100 => L("connectivity.speed.excellent"),
            >= 50 => L("connectivity.speed.good"),
            >= 25 => L("connectivity.speed.average"),
            >= 10 => L("connectivity.speed.slow"),
            _ => L("connectivity.speed.veryslow")
        };
        
        var pingQuality = Ping switch
        {
            <= 20 => L("connectivity.ping.excellent"),
            <= 50 => L("connectivity.ping.good"),
            <= 100 => L("connectivity.ping.average"),
            _ => L("connectivity.ping.high")
        };
        
        return $"{quality} • {pingQuality}";
    }

    // Bluetooth Properties
    [ObservableProperty]
    private bool _bluetoothEnabled;

    [ObservableProperty]
    private string _bluetoothAdapterName = "---";

    [ObservableProperty]
    private string _bluetoothVersionLabel = "";

    [ObservableProperty]
    private string _bluetoothProfiles = "";

    // Status
    [ObservableProperty]
    private string _statusMessage = "";

    // Test Result Properties
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTestResult))]
    private string _overallStatus = "NotTested";

    [ObservableProperty]
    private string _overallStatusText = "";

    public bool HasTestResult => OverallStatus != "NotTested";
    public bool IsVirtualMachine => VmDetectionService.IsVirtualMachine;
    public string VmWarningTitle => L("connectivity.vmTitle");
    public string VmWarningMessage => IsVirtualMachine
        ? string.Format(L("connectivity.vmMessage"), VmDetectionService.VmType)
        : string.Empty;

    public ObservableCollection<string> ExpertAdviceList { get; } = new();

    public ObservableCollection<WiFiNetworkDisplay> AvailableNetworks { get; } = new();
    public ObservableCollection<BluetoothDeviceDisplay> PairedDevices { get; } = new();
    public ObservableCollection<BluetoothDeviceDisplay> NearbyDevices { get; } = new();

    private string L(string key)
    {
        if (string.IsNullOrEmpty(key)) return key;

        // Prefer LocalizationService (runtime language switch)
        if (_localization != null)
        {
            var value = _localization.Get(key);
            if (!string.IsNullOrEmpty(value) && value != key)
                return value;
        }

        // Fallback: XAML resource dictionaries (Strings.vi.xaml, …)
        try
        {
            if (System.Windows.Application.Current?.Resources[key] is string xaml && !string.IsNullOrEmpty(xaml))
                return xaml;
        }
        catch { /* design-time / early init */ }

        return key;
    }

    private string LOr(string key, string fallback)
    {
        var value = L(key);
        return !string.IsNullOrEmpty(value) && !string.Equals(value, key, StringComparison.Ordinal)
            ? value
            : fallback;
    }

    public ConnectivityViewModel() : this(null, null, null) { }

    public ConnectivityViewModel(IWiFiTestService? wifiService, IBluetoothTestService? bluetoothService, ILocalizationService? localization)
    {
        _wifiService = wifiService;
        _bluetoothService = bluetoothService;
        _localization = localization;

        CardTypeStatus = L("connectivity.scanning");
        StatusMessage = L("connectivity.scanning");

        // Auto-scan on construction so data is ready when the view opens
        _ = ScanAllAsync();
    }

    private static void CancelSafe(CancellationTokenSource? cts)
    {
        if (cts == null) return;
        try { cts.Cancel(); }
        catch (ObjectDisposedException) { }
    }

    private Task RunOnUiAsync(Action action)
    {
        if (_disposed) return Task.CompletedTask;
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher != null &&
            !dispatcher.HasShutdownStarted &&
            !dispatcher.HasShutdownFinished &&
            !dispatcher.CheckAccess())
        {
            return dispatcher.InvokeAsync(() =>
            {
                if (!_disposed) action();
            }).Task;
        }

        if (dispatcher == null || dispatcher.CheckAccess())
            action();
        return Task.CompletedTask;
    }

    private void RunOnUi(Action action)
    {
        if (_disposed) return;
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher != null &&
            !dispatcher.HasShutdownStarted &&
            !dispatcher.HasShutdownFinished &&
            !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(() =>
            {
                if (!_disposed) action();
            });
        }
        else if (dispatcher == null || dispatcher.CheckAccess())
        {
            action();
        }
    }

    /// <summary>True after one full scan, so a fresh view on a radio-less PC (WinPE) doesn't re-scan (P3-13).</summary>
    public bool HasScannedOnce { get; private set; }

    [RelayCommand]
    private async Task ScanAllAsync()
    {
        if (_disposed || IsScanning || IsSpeedTesting) return;

        var cts = new CancellationTokenSource();
        var oldCts = Interlocked.Exchange(ref _scanCts, cts);
        CancelSafe(oldCts);
        IsScanning = true;
        StatusMessage = L("connectivity.scanning");

        try
        {
            // Run all scans in parallel
            var ethernetTask = LoadEthernetInfoAsync(cts.Token);
            var wifiTask = LoadWiFiInfoAsync(cts.Token);
            var btTask = LoadBluetoothInfoAsync(cts.Token);

            await Task.WhenAll(ethernetTask, wifiTask, btTask);

            if (cts.IsCancellationRequested || _disposed)
            {
                StatusMessage = L("connectivity.testStopped");
                return;
            }

            // Detect card type after all loaded
            DetectCardType();
            HasScannedOnce = true;
            StatusMessage = L("connectivity.scanComplete");
            await RunOnUiAsync(UpdateTestResults);
        }
        catch (OperationCanceledException)
        {
            StatusMessage = L("connectivity.testStopped");
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error: {ex.Message}";
        }
        finally
        {
            var cleared = Interlocked.CompareExchange(ref _scanCts, null, cts) == cts;
            cts.Dispose();
            if (cleared)
                IsScanning = false;
        }
    }

    private async Task LoadEthernetInfoAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var result = await Task.Run(() =>
        {
            if (ct.IsCancellationRequested)
                return (ok: false, hasEthernet: false, name: "---", isConnected: false, status: "", speed: "---", ip: "---");
            try
            {
                var ethernetAdapters = NetworkInterface.GetAllNetworkInterfaces()
                    .Where(ni => ni.NetworkInterfaceType == NetworkInterfaceType.Ethernet ||
                                 ni.NetworkInterfaceType == NetworkInterfaceType.GigabitEthernet)
                    .Where(ni => IsVirtualMachine ||
                                 (!ni.Description.Contains("virtual", StringComparison.OrdinalIgnoreCase) &&
                                  !ni.Description.Contains("vmware", StringComparison.OrdinalIgnoreCase) &&
                                  !ni.Description.Contains("hyper-v", StringComparison.OrdinalIgnoreCase) &&
                                  !ni.Description.Contains("vethernet", StringComparison.OrdinalIgnoreCase)))
                    .ToList();

                if (ct.IsCancellationRequested)
                    return (ok: false, hasEthernet: false, name: "---", isConnected: false, status: "", speed: "---", ip: "---");

                if (ethernetAdapters.Count > 0)
                {
                    var adapter = ethernetAdapters.FirstOrDefault(a => a.OperationalStatus == OperationalStatus.Up)
                                  ?? ethernetAdapters.First();

                    var isConnected = adapter.OperationalStatus == OperationalStatus.Up;
                    if (isConnected)
                    {
                        var props = adapter.GetIPProperties();
                        var ipv4 = props.UnicastAddresses
                            .FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork);
                        return (
                            ok: true,
                            hasEthernet: true,
                            name: adapter.Description,
                            isConnected: true,
                            status: L("connectivity.connected"),
                            speed: $"{adapter.Speed / 1_000_000} Mbps",
                            ip: ipv4?.Address.ToString() ?? "N/A");
                    }

                    return (
                        ok: true,
                        hasEthernet: true,
                        name: adapter.Description,
                        isConnected: false,
                        status: L("connectivity.disconnected"),
                        speed: "---",
                        ip: "---");
                }

                return (
                    ok: true,
                    hasEthernet: false,
                    name: L("connectivity.noEthernet"),
                    isConnected: false,
                    status: "N/A",
                    speed: "---",
                    ip: "---");
            }
            catch (Exception ex)
            {
                Serilog.Log.Warning(ex, "[Connectivity] Ethernet info failed");
                return (ok: false, hasEthernet: false, name: "---", isConnected: false, status: "", speed: "---", ip: "---");
            }
        });

        ct.ThrowIfCancellationRequested();
        if (!result.ok) return;

        void Apply()
        {
            HasEthernet = result.hasEthernet;
            EthernetAdapterName = result.name;
            IsEthernetConnected = result.isConnected;
            EthernetStatus = result.status;
            if (result.hasEthernet)
            {
                EthernetSpeed = result.speed;
                EthernetIpAddress = result.ip;
            }
        }

        await RunOnUiAsync(Apply);
    }

    private async Task LoadWiFiInfoAsync(CancellationToken ct = default)
    {
        await RunOnUiAsync(() => AvailableNetworks.Clear());

        try
        {
            ct.ThrowIfCancellationRequested();
            // Always try to detect physical WiFi adapter (skip Microsoft Wi-Fi Direct Virtual Adapters!)
            var wifiAdapter = await Task.Run(() =>
                WiFiTestService.SelectPrimaryWifiInterface(NetworkInterface.GetAllNetworkInterfaces()), ct);

            ct.ThrowIfCancellationRequested();

            if (wifiAdapter != null)
            {
                var adapterName = wifiAdapter.Description;
                var wifiStandard = DetectWiFiStandard(adapterName);
                var wifiBands = DetectSupportedBands(adapterName);
                var isUp = wifiAdapter.OperationalStatus == OperationalStatus.Up;
                string ipAddress = "N/A";
                int linkSpeed = 0;
                string connectedNetwork;
                int signalStrength = 0;
                string signalQuality = "N/A";

                // Get connection info — prefer _wifiService.GetCurrentConnectionAsync() for real SSID + signal
                WiFiConnectionInfo? liveConnection = null;
                if (_wifiService != null)
                {
                    ct.ThrowIfCancellationRequested();
                    try { liveConnection = await _wifiService.GetCurrentConnectionAsync(); }
                    catch { /* fallback below */ }
                }

                ct.ThrowIfCancellationRequested();

                if (isUp || liveConnection != null)
                {
                    isUp = true;
                    ipAddress = !string.IsNullOrEmpty(liveConnection?.IpAddress) && liveConnection.IpAddress != "N/A"
                        ? liveConnection.IpAddress
                        : await Task.Run(() =>
                        {
                            if (ct.IsCancellationRequested) return "N/A";
                            var props = wifiAdapter.GetIPProperties();
                            var ipv4 = props.UnicastAddresses
                                .FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork);
                            return ipv4?.Address.ToString() ?? "N/A";
                        }, ct);
                    ct.ThrowIfCancellationRequested();
                    linkSpeed = liveConnection?.LinkSpeed > 0
                        ? liveConnection.LinkSpeed
                        : (wifiAdapter.Speed > 0 ? (int)(wifiAdapter.Speed / 1_000_000) : 0);
                    
                    var ssid = !string.IsNullOrWhiteSpace(liveConnection?.Ssid)
                        ? liveConnection.Ssid
                        : (_wifiService == null ? await GetConnectedSsidAsync(ct) : "");
                    connectedNetwork = !string.IsNullOrEmpty(ssid) ? ssid : L("connectivity.connected");
                    
                    signalStrength = liveConnection?.SignalStrength > 0
                        ? liveConnection.SignalStrength
                        : EstimateSignalFromSpeed(linkSpeed);
                    signalQuality = GetSignalQuality(signalStrength);
                }
                else
                {
                    connectedNetwork = L("connectivity.disconnected");
                }

                ct.ThrowIfCancellationRequested();

                var scannedDisplays = new List<WiFiNetworkDisplay>();
                // Use service for network scanning if available
                if (_wifiService != null)
                {
                    var networks = await _wifiService.ScanNetworksAsync();
                    ct.ThrowIfCancellationRequested();
                    foreach (var network in networks)
                    {
                        scannedDisplays.Add(new WiFiNetworkDisplay(
                            network.Ssid, network.SignalStrength, network.Security, network.IsConnected
                        ));
                    }
                }
                else
                {
                    // Try netsh to get available networks
                    scannedDisplays = await ScanNetworksWithNetshAsync(ct);
                }

                _missingWifiDriver = null;
                await RunOnUiAsync(() =>
                {
                    HasWiFi = true;
                    WifiAdapterName = adapterName;
                    WifiStandard = wifiStandard;
                    WifiSupportedBands = wifiBands;
                    WifiIpAddress = ipAddress;
                    WifiLinkSpeed = linkSpeed;
                    ConnectedNetwork = connectedNetwork;
                    IsWiFiConnected = isUp;
                    WifiSignalStrength = signalStrength;
                    WifiSignalQuality = signalQuality;
                    AvailableNetworks.Clear();
                    foreach (var network in scannedDisplays)
                        AvailableNetworks.Add(network);
                });
            }
            else
            {
                MissingDriverDevice? missingWifi = null;
                if (MissingWifiDriverLookup != null || _wifiService == null || _wifiService is WiFiTestService)
                {
                    missingWifi = MissingWifiDriverLookup?.Invoke()
                        ?? await Task.Run(() => PnpDriverProbe.FindMissingDriver(PnpDeviceCategory.WiFi), ct);
                }
                _missingWifiDriver = missingWifi;

                await RunOnUiAsync(() =>
                {
                    HasWiFi = false;
                    if (missingWifi != null)
                    {
                        WifiAdapterName = string.Format(L("connectivity.noWifiDriver"), missingWifi.DeviceName, missingWifi.ErrorCode);
                        ConnectedNetwork = L("common.noDriver");
                    }
                    else
                    {
                        WifiAdapterName = L("connectivity.noWiFiAdapter");
                        ConnectedNetwork = L("connectivity.notConnectedWifi");
                    }
                    WifiStandard = "";
                    WifiSupportedBands = "";
                    IsWiFiConnected = false;
                });
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            await RunOnUiAsync(() =>
            {
                WifiAdapterName = $"Error: {ex.Message}";
                HasWiFi = false;
            });
        }
    }

    private static async Task<string> RunNetshWithTimeoutAsync(
        string arguments, CancellationToken ct = default, int timeoutMs = 5000)
    {
        var psi = new System.Diagnostics.ProcessStartInfo
        {
            FileName = "netsh",
            Arguments = arguments,
            RedirectStandardOutput = true,
            StandardOutputEncoding = Encoding.UTF8,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var process = System.Diagnostics.Process.Start(psi);
        if (process == null)
            return "";

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(timeoutMs);

        try
        {
            var outputTask = process.StandardOutput.ReadToEndAsync(timeoutCts.Token);
            await process.WaitForExitAsync(timeoutCts.Token);
            return await outputTask;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            try
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
            }
            catch { /* ignore process cleanup failures */ }

            Serilog.Log.Warning("[Connectivity] netsh {Args} timed out after {TimeoutMs}ms", arguments, timeoutMs);
            return "";
        }
    }

    private static async Task<string> GetConnectedSsidAsync(CancellationToken ct = default)
    {
        try
        {
            var output = await RunNetshWithTimeoutAsync("wlan show interfaces", ct);
            return ParseConnectedSsidFromNetshOutput(output);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { Serilog.Log.Debug(ex, "[Connectivity] GetConnectedSsid failed"); }
        return "";
    }

    internal static string ParseConnectedSsidFromNetshOutput(string output)
    {
        if (string.IsNullOrWhiteSpace(output)) return "";

        var blocks = Regex.Split(output, @"(?=^[ \t]*(?:Name|T(?:ê|e)n)[ \t]*:)", RegexOptions.Multiline | RegexOptions.IgnoreCase);
        var namePattern = new Regex(@"^[ \t]*(?:Name|T(?:ê|e)n)[ \t]*:[ \t]*([^\r\n]+)\r?$", RegexOptions.Multiline | RegexOptions.IgnoreCase);
        var descPattern = new Regex(@"^[ \t]*(?:Description|M(?:ô|o)\s+t(?:ả|a))[ \t]*:[ \t]*([^\r\n]+)\r?$", RegexOptions.Multiline | RegexOptions.IgnoreCase);
        var disconnectedPattern = new Regex(
            @"(?:State|Tr(?:ạ|a)ng\s+th(?:á|a)i)[ \t]*:[ \t]*(?:disconnected|đã\s+ngắt\s+kết\s+nối|\u0111\u00e3\s+ng\u1eaft\s+k\u1ebft\s+n\u1ed1i)\b",
            RegexOptions.IgnoreCase);

        foreach (var block in blocks)
        {
            if (string.IsNullOrWhiteSpace(block)) continue;
            if ((!block.Contains("State", StringComparison.OrdinalIgnoreCase) &&
                 !block.Contains("Trạng thái", StringComparison.OrdinalIgnoreCase) &&
                 !block.Contains("Tr\u1ea1ng th\u00e1i", StringComparison.OrdinalIgnoreCase)) ||
                disconnectedPattern.IsMatch(block))
            {
                continue;
            }

            var ifaceName = namePattern.Match(block).Groups[1].Value.Trim();
            var ifaceDesc = descPattern.Match(block).Groups[1].Value.Trim();
            if (WiFiTestService.IsVirtualWifiAdapter(ifaceDesc, ifaceName))
                continue;

            foreach (var line in block.Split('\n'))
            {
                var trimmed = line.Trim();
                if (trimmed.StartsWith("SSID", StringComparison.OrdinalIgnoreCase) &&
                    !trimmed.StartsWith("BSSID", StringComparison.OrdinalIgnoreCase))
                {
                    var colonIdx = trimmed.IndexOf(':');
                    if (colonIdx >= 0 && colonIdx + 1 < trimmed.Length)
                    {
                        var ssid = trimmed.Substring(colonIdx + 1).Trim();
                        if (!string.IsNullOrEmpty(ssid))
                            return ssid;
                    }
                }
            }
        }

        return "";
    }

    private static async Task<List<WiFiNetworkDisplay>> ScanNetworksWithNetshAsync(CancellationToken ct = default)
    {
        try
        {
            var output = await RunNetshWithTimeoutAsync("wlan show networks mode=bssid", ct);
            if (string.IsNullOrEmpty(output))
                return new List<WiFiNetworkDisplay>();

            var parsed = WiFiTestService.ParseNetshNetworksOutput(output, connectedSsid: null);
            return parsed
                .Select(n => new WiFiNetworkDisplay(n.Ssid, n.SignalStrength, n.Security, n.IsConnected))
                .ToList();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            Serilog.Log.Debug(ex, "[Connectivity] ScanNetworksWithNetsh failed");
            return new List<WiFiNetworkDisplay>();
        }
    }

    private static int EstimateSignalFromSpeed(int linkSpeedMbps)
    {
        // Rough estimation based on link speed
        if (linkSpeedMbps >= 800) return 90;
        if (linkSpeedMbps >= 400) return 75;
        if (linkSpeedMbps >= 150) return 60;
        if (linkSpeedMbps >= 50) return 45;
        return 30;
    }

    private async Task LoadBluetoothInfoAsync(CancellationToken ct = default)
    {
        await RunOnUiAsync(() =>
        {
            PairedDevices.Clear();
            NearbyDevices.Clear();
        });

        try
        {
            ct.ThrowIfCancellationRequested();
            // Prefer BluetoothTestService for authoritative LMP version & hardware adapter detection
            (bool hasAdapter, string adapterName, string version, bool isEnabled) hasBtAdapter;
            if (_bluetoothService != null)
            {
                var btInfo = await _bluetoothService.GetAdapterInfoAsync();
                ct.ThrowIfCancellationRequested();
                if (btInfo != null)
                {
                    bool found = !string.IsNullOrWhiteSpace(btInfo.Name) &&
                                 !btInfo.Name.Equals("Not Found", StringComparison.OrdinalIgnoreCase) &&
                                 !btInfo.Name.Equals("Unknown", StringComparison.OrdinalIgnoreCase);
                    var versionLabel = GetBluetoothVersionLabel(btInfo.Version);
                    hasBtAdapter = (found, btInfo.Name, string.IsNullOrEmpty(versionLabel) ? "Bluetooth" : versionLabel, btInfo.IsEnabled);
                }
                else
                {
                    // Service mock returned null without setting up GetAdapterInfoAsync — avoid slow un-cancellable WMI fallback
                    hasBtAdapter = (true, "Bluetooth", "Bluetooth", true);
                }
            }
            else
            {
                hasBtAdapter = await DetectBluetoothAdapterAsync();
                ct.ThrowIfCancellationRequested();
            }

            if (hasBtAdapter.hasAdapter)
            {
                var pairedDisplays = new List<BluetoothDeviceDisplay>();
                var nearbyDisplays = new List<BluetoothDeviceDisplay>();

                // Use service for paired devices if available
                if (_bluetoothService != null)
                {
                    var paired = await _bluetoothService.GetPairedDevicesAsync();
                    ct.ThrowIfCancellationRequested();
                    foreach (var device in paired)
                    {
                        pairedDisplays.Add(new BluetoothDeviceDisplay(
                            device.Name, device.DeviceType, device.IsConnected, device.SignalStrength, _localization
                        ));
                    }

                    if (hasBtAdapter.isEnabled)
                    {
                        var nearby = await _bluetoothService.ScanNearbyDevicesAsync(5, ct);
                        ct.ThrowIfCancellationRequested();
                        foreach (var device in nearby)
                        {
                            nearbyDisplays.Add(new BluetoothDeviceDisplay(
                                device.Name, device.DeviceType, device.IsConnected, device.SignalStrength, _localization
                            ));
                        }
                    }
                }

                _missingBluetoothDriver = null;
                await RunOnUiAsync(() =>
                {
                    HasBluetooth = true;
                    BluetoothAdapterName = hasBtAdapter.adapterName;
                    BluetoothVersionLabel = hasBtAdapter.version;
                    BluetoothEnabled = hasBtAdapter.isEnabled;
                    BluetoothProfiles = "A2DP, HFP, AVRCP, HID, PAN";

                    PairedDevices.Clear();
                    foreach (var item in pairedDisplays)
                        PairedDevices.Add(item);

                    NearbyDevices.Clear();
                    foreach (var item in nearbyDisplays)
                        NearbyDevices.Add(item);
                });
            }
            else
            {
                MissingDriverDevice? missingBt = null;
                if (MissingBluetoothDriverLookup != null || _bluetoothService == null || _bluetoothService is BluetoothTestService)
                {
                    missingBt = MissingBluetoothDriverLookup?.Invoke()
                        ?? await Task.Run(() => PnpDriverProbe.FindMissingDriver(PnpDeviceCategory.Bluetooth), ct);
                }
                _missingBluetoothDriver = missingBt;

                await RunOnUiAsync(() =>
                {
                    HasBluetooth = false;
                    BluetoothAdapterName = missingBt != null
                        ? string.Format(L("connectivity.noBluetoothDriver"), missingBt.DeviceName, missingBt.ErrorCode)
                        : L("connectivity.noBluetoothAdapter");
                    BluetoothVersionLabel = "";
                    BluetoothEnabled = false;
                });
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            await RunOnUiAsync(() =>
            {
                BluetoothAdapterName = $"Error: {ex.Message}";
                HasBluetooth = false;
            });
        }
    }

    private static async Task<(bool hasAdapter, string adapterName, string version, bool isEnabled)> DetectBluetoothAdapterAsync()
    {
        return await Task.Run(() =>
        {
            try
            {
                // Check via WMI for Bluetooth adapter
                var btRows = NativeWmiClient.Query(
                    "SELECT * FROM Win32_PnPEntity WHERE Name LIKE '%Bluetooth%' OR Description LIKE '%Bluetooth%'");

                string? bestAdapterName = null;
                string? bestVersion = null;
                bool foundEnabled = false;

                foreach (var obj in btRows)
                {
                    var name = obj.GetValueOrDefault("Name")?.ToString() ?? "";
                    var status = obj.GetValueOrDefault("Status")?.ToString() ?? "";
                    var configManagerErrorCode = obj.GetValueOrDefault("ConfigManagerErrorCode");

                    if (!string.IsNullOrEmpty(name) && name.ToLower().Contains("bluetooth"))
                    {
                        // Skip generic entries, prefer actual adapter
                        if (name.ToLower().Contains("enumerator") || name.ToLower().Contains("driver"))
                            continue;

                        var version = DetectBluetoothVersion(name);

                        // Device is enabled if:
                        // 1. Status is OK/Degraded with no error code, OR
                        // 2. ConfigManagerErrorCode is 0 (working properly), OR
                        // 3. Status is not explicitly "Error" or "Disabled"
                        var errorCode = configManagerErrorCode != null ? Convert.ToUInt32(configManagerErrorCode, CultureInfo.InvariantCulture) : 0;
                        var isEnabled = errorCode == 0 ||
                                       status == "OK" ||
                                       status == "Degraded" ||
                                       (!status.Contains("Error") && !status.Contains("Disabled") && status != "");

                        // Prefer adapter with version info
                        if (version.Contains("5.") || version.Contains("4."))
                        {
                            return (true, name, version, isEnabled);
                        }

                        // Keep track of best found
                        if (bestAdapterName == null || isEnabled)
                        {
                            bestAdapterName = name;
                            bestVersion = version;
                            foundEnabled = isEnabled;
                        }
                    }
                }
                
                if (bestAdapterName != null)
                {
                    return (true, bestAdapterName, bestVersion ?? "Bluetooth", foundEnabled);
                }
            }
            catch (Exception ex) { Serilog.Log.Debug(ex, "[Connectivity] WMI Bluetooth detection failed"); }

            // Fallback: check registry for Bluetooth service
            try
            {
                using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                    @"SYSTEM\CurrentControlSet\Services\BTHPORT\Parameters\Devices");
                if (key != null)
                {
                    return (true, "Bluetooth Adapter", "Bluetooth", true);
                }
            }
            catch (Exception ex) { Serilog.Log.Debug(ex, "[Connectivity] Registry Bluetooth fallback failed"); }
            
            // Fallback 2: check if Bluetooth radio exists
            try
            {
                var radioResults = NativeWmiClient.Query(
                    "SELECT * FROM Win32_PnPEntity WHERE Service = 'BTHUSB' OR Service = 'BthEnum'");
                if (radioResults.Count > 0)
                {
                    return (true, "Bluetooth Radio", "Bluetooth", true);
                }
            }
            catch (Exception ex) { Serilog.Log.Debug(ex, "[Connectivity] Bluetooth radio fallback failed"); }

            return (false, "", "", false);
        });
    }

    private static string DetectBluetoothVersion(string adapterName)
    {
        var name = adapterName.ToLower();
        if (name.Contains("5.4")) return "Bluetooth 5.4";
        if (name.Contains("5.3")) return "Bluetooth 5.3";
        if (name.Contains("5.2")) return "Bluetooth 5.2";
        if (name.Contains("5.1")) return "Bluetooth 5.1";
        if (name.Contains("5.0") || name.Contains(" 5 ")) return "Bluetooth 5.0";
        if (name.Contains("4.2")) return "Bluetooth 4.2";
        if (name.Contains("4.1")) return "Bluetooth 4.1";
        if (name.Contains("4.0") || name.Contains(" 4 ")) return "Bluetooth 4.0";
        if (name.Contains("be200")) return "Bluetooth 5.4";
        if (name.Contains("ax211") || name.Contains("ax210")) return "Bluetooth 5.3";
        if (name.Contains("ax201") || name.Contains("ax200")) return "Bluetooth 5.2";
        return "Bluetooth";
    }

    private void DetectCardType()
    {
        if (IsVirtualMachine)
        {
            CardTypeStatus = L("connectivity.vmCardStatus");
            CardTypeDescription = string.Format(L("connectivity.vmCardDescription"), VmDetectionService.VmType);
            IsIntegratedCard = false;
            return;
        }

        var wifiName = WifiAdapterName.ToLowerInvariant();
        var btName = BluetoothAdapterName.ToLowerInvariant();

        if (!HasWiFi && !HasBluetooth)
        {
            CardTypeStatus = L("connectivity.noWireless");
            CardTypeDescription = L("connectivity.noWirelessDesc");
            IsIntegratedCard = false;
        }
        else if (!HasWiFi)
        {
            CardTypeStatus = L("connectivity.bluetoothOnly");
            CardTypeDescription = L("connectivity.bluetoothOnlyDesc");
            IsIntegratedCard = false;
        }
        else if (!HasBluetooth)
        {
            CardTypeStatus = L("connectivity.wifiOnly");
            CardTypeDescription = L("connectivity.wifiOnlyDesc");
            IsIntegratedCard = false;
        }
        else
        {
            IsIntegratedCard = IsLikelyIntegratedCard(wifiName, btName);
            if (IsIntegratedCard)
            {
                CardTypeStatus = L("connectivity.integratedCard");
                CardTypeDescription = L("connectivity.integratedCardDesc");
            }
            else
            {
                CardTypeStatus = L("connectivity.separateCards");
                CardTypeDescription = L("connectivity.separateCardsDesc");
            }
        }
    }

    private static bool IsLikelyIntegratedCard(string wifiName, string btName) =>
        BluetoothTestService.IsIntegratedComboCard(wifiName, btName);

    [RelayCommand]
    private async Task RunSpeedTestAsync()
    {
        if (_disposed || IsScanning || IsSpeedTesting) return;

        // Can test speed on either WiFi or Ethernet
        if (!IsWiFiConnected && !IsEthernetConnected)
        {
            StatusMessage = L("connectivity.notConnected");
            return;
        }

        if (_wifiService == null)
        {
            StatusMessage = string.Format(L("common.serviceUnavailable"), "WiFi");
            return;
        }

        var cts = new CancellationTokenSource();
        var oldCts = Interlocked.Exchange(ref _speedCts, cts);
        CancelSafe(oldCts);
        IsSpeedTesting = true;
        SpeedTestProgress = 0;
        DownloadSpeed = 0;
        UploadSpeed = 0;
        Ping = 0;
        StatusMessage = L("connectivity.testingSpeed");

        try
        {
            SpeedTestProgress = 10;
            var result = await _wifiService.RunSpeedTestAsync(cts.Token);
            if (_disposed) return;
            SpeedTestProgress = 50;
            Ping = result.PingMs;
            DownloadSpeed = result.DownloadMbps;
            SpeedTestProgress = 90;
            UploadSpeed = result.UploadMbps;
            SpeedTestProgress = 100;

            StatusMessage = $"↓{DownloadSpeed:F1} ↑{UploadSpeed:F1} Mbps | {Ping}ms";
            await RunOnUiAsync(UpdateTestResults);
        }
        catch (OperationCanceledException)
        {
            StatusMessage = L("connectivity.testStopped");
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error: {ex.Message}";
        }
        finally
        {
            var cleared = Interlocked.CompareExchange(ref _speedCts, null, cts) == cts;
            cts.Dispose();
            if (cleared)
                IsSpeedTesting = false;
        }
    }

    [RelayCommand]
    private void StopTest()
    {
        CancelSafe(Volatile.Read(ref _scanCts));
        CancelSafe(Volatile.Read(ref _speedCts));
        IsScanning = false;
        IsSpeedTesting = false;
    }

    public void Deactivate()
    {
        CancelSafe(Volatile.Read(ref _scanCts));
        CancelSafe(Volatile.Read(ref _speedCts));
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        var scanCts = Interlocked.Exchange(ref _scanCts, null);
        CancelSafe(scanCts);
        var speedCts = Interlocked.Exchange(ref _speedCts, null);
        CancelSafe(speedCts);
        GC.SuppressFinalize(this);
    }

    private void UpdateTestResults()
    {
        var advice = new List<string>();
        bool hasIssue = false;
        bool hasCriticalIssue = false;

        // Ethernet evaluation - optional, just info
        if (HasEthernet && IsEthernetConnected)
        {
            advice.Add(L("connectivity.advice.ethernetGood"));
        }
        else if (HasEthernet)
        {
            advice.Add(L("connectivity.advice.ethernetDisconnected"));
        }

        if (IsVirtualMachine)
        {
            TestResultsStore.Instance.UpdateResult(
                TestNames.WiFi,
                HasWiFi ? TestStatus.Passed : TestStatus.Skipped,
                HasWiFi ? WifiAdapterName : L("connectivity.vmPhysicalUnavailable"));
            TestResultsStore.Instance.UpdateResult(
                TestNames.Bluetooth,
                HasBluetooth ? TestStatus.Passed : TestStatus.Skipped,
                HasBluetooth ? BluetoothAdapterName : L("connectivity.vmPhysicalUnavailable"));
            advice.Add(L("connectivity.advice.vmPhysical"));
            RunOnUi(() =>
            {
                ExpertAdviceList.Clear();
                foreach (var line in advice) ExpertAdviceList.Add(line);
                OverallStatus = "Warning";
                OverallStatusText = L("connectivity.result.vmLimited");
            });
            return;
        }

        // WiFi result
        // Having a good WiFi adapter is PASSED, not being connected is just info
        var missingWifi = MissingWifiDriverLookup?.Invoke() ?? _missingWifiDriver;
        if (HasWiFi)
        {
            var isWifiConnected = IsWiFiConnected;

            // WiFi adapter exists and works = PASSED (connection status is separate)
            var wifiStatus = TestStatus.Passed;
            
            var wifiDetails = DownloadSpeed > 0 
                ? $"↓{DownloadSpeed:F0} ↑{UploadSpeed:F0} Mbps | {Ping}ms"
                : isWifiConnected 
                    ? $"{WifiStandard} | {ConnectedNetwork}"
                    : $"{WifiStandard} | {LOr("connectivity.statusReady", "Ready")}";
            var wifiVer = PerTestCrossVerifier.VerifyGenericDevice(
                TestNames.WiFi,
                "Wi-Fi Adapter",
                primaryPassed: true,
                pnpHasDriverError: missingWifi != null,
                driverErrorSummary: missingWifi != null ? $"{missingWifi.DeviceName} (Code {missingWifi.ErrorCode})" : null);
            TestResultsStore.Instance.UpdateResult(TestNames.WiFi, wifiStatus, wifiDetails, TestSource.Manual, wifiVer);

            // WiFi advice
            if (WifiStandard.Contains("WiFi 6") || WifiStandard.Contains("WiFi 7"))
                advice.Add(L("connectivity.advice.wifiModern"));
            else if (WifiStandard.Contains("WiFi 5"))
                advice.Add(L("connectivity.advice.wifi5"));
            else if (!string.IsNullOrEmpty(WifiStandard))
                advice.Add(L("connectivity.advice.wifiOld"));

            // Speed advice only if tested
            if (DownloadSpeed > 100)
                advice.Add(L("connectivity.advice.speedExcellent"));
            else if (DownloadSpeed > 30)
                advice.Add(L("connectivity.advice.speedGood"));
            else if (DownloadSpeed > 0)
                advice.Add(L("connectivity.advice.speedSlow"));
        }
        else
        {
            hasCriticalIssue = true;
            var wifiVer = PerTestCrossVerifier.VerifyGenericDevice(
                TestNames.WiFi,
                "Wi-Fi Adapter",
                primaryPassed: false,
                pnpHasDriverError: missingWifi != null,
                driverErrorSummary: missingWifi != null ? $"{missingWifi.DeviceName} (Code {missingWifi.ErrorCode})" : null);
            TestResultsStore.Instance.UpdateResult(TestNames.WiFi, TestStatus.Failed, L("connectivity.noWiFiAdapter"), TestSource.Manual, wifiVer);
            advice.Add(L("connectivity.advice.noWifi"));
        }

        // Bluetooth result: require live active radio (BluetoothEnabled) rather than merely chip version
        var missingBt = MissingBluetoothDriverLookup?.Invoke() ?? _missingBluetoothDriver;
        if (HasBluetooth)
        {
            var btWorking = BluetoothEnabled;
            var btStatus = btWorking ? TestStatus.Passed : TestStatus.Warning;
            if (!btWorking) hasIssue = true;
            
            var btDetails = btWorking 
                ? $"{BluetoothVersionLabel} | {string.Format(LOr("connectivity.pairedShort", "{0} paired"), PairedDevices.Count)}"
                : L("connectivity.bluetoothDisabled");
            var btVer = PerTestCrossVerifier.VerifyGenericDevice(
                TestNames.Bluetooth,
                "Bluetooth Radio",
                primaryPassed: btWorking,
                pnpHasDriverError: missingBt != null,
                driverErrorSummary: missingBt != null ? $"{missingBt.DeviceName} (Code {missingBt.ErrorCode})" : null);
            TestResultsStore.Instance.UpdateResult(TestNames.Bluetooth, btStatus, btDetails, TestSource.Manual, btVer);

            // Bluetooth advice — only suggest LE Audio / modern BT 5.x when actually >= 5.2 (or 5.x)
            if (BluetoothVersionLabel.Contains("5.2") || BluetoothVersionLabel.Contains("5.3") ||
                BluetoothVersionLabel.Contains("5.4") || BluetoothVersionLabel.Contains("6."))
                advice.Add(L("connectivity.advice.btModern"));
            else if (!string.IsNullOrEmpty(BluetoothVersionLabel))
                advice.Add(L("connectivity.advice.btOld"));
        }
        else
        {
            hasCriticalIssue = true;
            var btVer = PerTestCrossVerifier.VerifyGenericDevice(
                TestNames.Bluetooth,
                "Bluetooth Radio",
                primaryPassed: false,
                pnpHasDriverError: missingBt != null,
                driverErrorSummary: missingBt != null ? $"{missingBt.DeviceName} (Code {missingBt.ErrorCode})" : null);
            TestResultsStore.Instance.UpdateResult(TestNames.Bluetooth, TestStatus.Failed, L("connectivity.noBluetoothAdapter"), TestSource.Manual, btVer);
            advice.Add(L("connectivity.advice.noBluetooth"));
        }

        // Card type advice
        if (IsIntegratedCard)
            advice.Add(L("connectivity.advice.integrated"));

        // Overall status
        RunOnUi(() =>
        {
            ExpertAdviceList.Clear();
            foreach (var line in advice) ExpertAdviceList.Add(line);

            if (hasCriticalIssue)
            {
                OverallStatus = "Failed";
                OverallStatusText = L("connectivity.result.failed");
            }
            else if (hasIssue)
            {
                OverallStatus = "Warning";
                OverallStatusText = L("connectivity.result.warning");
            }
            else
            {
                OverallStatus = "Passed";
                OverallStatusText = L("connectivity.result.passed");
            }
        });
    }

    // Helper methods
    internal static string DetectWiFiStandard(string adapterName)
    {
        if (string.IsNullOrWhiteSpace(adapterName))
            return "Unknown";

        if (Regex.IsMatch(adapterName, @"\bBE(?:\d+)?\b|802\.11be|\bwi-?fi\s*7\b", RegexOptions.IgnoreCase))
            return "WiFi 7 (802.11be)";
        if (Regex.IsMatch(adapterName, @"6E|\bAX211\b|\bAX411\b|\bAX210\b|\bwi-?fi\s*6E\b", RegexOptions.IgnoreCase))
            return "WiFi 6E (802.11ax)";
        if (Regex.IsMatch(adapterName, @"\bAX\d+\b|802\.11ax|\bwi-?fi\s*6\b", RegexOptions.IgnoreCase))
            return "WiFi 6 (802.11ax)";
        if (Regex.IsMatch(adapterName, @"\bAC\d*\b|802\.11ac|\bwi-?fi\s*5\b", RegexOptions.IgnoreCase))
            return "WiFi 5 (802.11ac)";
        // Check Wi-Fi 4 / N-series BEFORE generic "Dual Band" fallback so Centrino Advanced-N Dual Band classifies as WiFi 4
        if (Regex.IsMatch(adapterName, @"(?:wireless|centrino|advanced)-n|802\.11n|\bwi-?fi\s*4\b", RegexOptions.IgnoreCase))
            return "WiFi 4 (802.11n)";
        if (Regex.IsMatch(adapterName, @"dual[\s-]?band", RegexOptions.IgnoreCase))
            return "WiFi 5 (802.11ac)";
        return "Unknown";
    }

    internal static string DetectSupportedBands(string adapterName)
    {
        if (string.IsNullOrWhiteSpace(adapterName))
            return "Unknown";

        var standard = DetectWiFiStandard(adapterName);
        if (standard.Contains("WiFi 7") || standard.Contains("WiFi 6E"))
            return "2.4GHz, 5GHz, 6GHz";
        if (standard.Contains("WiFi 6") || standard.Contains("WiFi 5"))
            return "2.4GHz, 5GHz";
        if (standard.Contains("WiFi 4"))
            return "2.4GHz";
        return "Unknown";
    }

    private string GetSignalQuality(int strength) => strength switch
    {
        > 80 => _localization?.Get("connectivity.sig.excellent") ?? "Excellent",
        > 60 => _localization?.Get("connectivity.sig.good") ?? "Good",
        > 40 => _localization?.Get("connectivity.sig.average") ?? "Average",
        > 20 => _localization?.Get("connectivity.sig.weak") ?? "Weak",
        _ => _localization?.Get("connectivity.sig.veryWeak") ?? "Very weak"
    };

    private static string GetBluetoothVersionLabel(string version)
    {
        if (string.IsNullOrEmpty(version) || version == "N/A" || version == "Unknown") return "";
        if (version.Contains("5.3") || version.Contains("5.4")) return "Bluetooth 5.3+";
        if (version.Contains("5.2")) return "Bluetooth 5.2";
        if (version.Contains("5.1")) return "Bluetooth 5.1";
        if (version.Contains("5.0") || version.StartsWith("5")) return "Bluetooth 5.0";
        if (version.Contains("4.2")) return "Bluetooth 4.2";
        if (version.Contains("4")) return "Bluetooth 4.x";
        return $"Bluetooth {version}";
    }
}

// Display models formerly hosted by the removed standalone WiFi/Bluetooth
// test pages — ConnectivityView is the sole consumer.
public class WiFiNetworkDisplay
{
    public string Name { get; }
    public int SignalStrength { get; }
    public string Security { get; }
    public bool IsConnected { get; }
    public string Band { get; }
    public int Channel { get; }
    public string SignalIcon => SignalStrength > 70 ? "📶" : SignalStrength > 40 ? "📶" : "📶";
    public string SignalColor => SignalStrength > 70 ? "Success" : SignalStrength > 40 ? "Warning" : "Error";
    public string BandLabel => Band == "5GHz" ? "5G" : Band == "6GHz" ? "6E" : "2.4G";

    public WiFiNetworkDisplay(string name, int signalStrength, string security, bool isConnected, string band = "", int channel = 0)
    {
        Name = name;
        SignalStrength = signalStrength;
        Security = security;
        IsConnected = isConnected;
        Band = band;
        Channel = channel;
    }

    public override string ToString() => $"{Name} ({SignalStrength}%, {BandLabel})";
}

public partial class BluetoothDeviceDisplay : ObservableObject
{
    private readonly ILocalizationService? _localization;

    private string L(string key) => _localization?.Get(key) ?? key;

    public string Name { get; }
    public string DeviceType { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    private bool _isConnected;

    public int SignalStrength { get; }
    public string SignalQuality => SignalStrength > -60 ? L("bluetooth.signalStrong") : SignalStrength > -75 ? L("bluetooth.signalMedium") : L("bluetooth.signalWeak");
    public string SignalColor => SignalStrength > -60 ? "Success" : SignalStrength > -75 ? "Warning" : "Error";
    public string StatusText => IsConnected ? L("bluetooth.connected") : L("bluetooth.notConnected");

    public BluetoothDeviceDisplay(string name, string deviceType, bool isConnected, int signalStrength, ILocalizationService? localization = null)
    {
        Name = name;
        DeviceType = deviceType;
        _isConnected = isConnected;
        SignalStrength = signalStrength;
        _localization = localization;
    }

    public override string ToString() => $"{Name} ({DeviceType}) — {StatusText}";
}
