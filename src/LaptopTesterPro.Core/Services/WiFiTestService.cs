using System.Diagnostics;
using System.Globalization;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace LaptopTesterPro.Core.Services;

public class WiFiTestService : IWiFiTestService
{
    // Shared HttpClient — avoids socket exhaustion from repeated new HttpClient()
    private static readonly HttpClient _httpClient = CreateHttpClient();

    private static HttpClient CreateHttpClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        c.DefaultRequestHeaders.TryAddWithoutValidation(
            "User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) LaptopTesterPro/3.8");
        return c;
    }
    // === Native WiFi API P/Invoke ===
    [DllImport("wlanapi.dll", SetLastError = true)]
    private static extern int WlanOpenHandle(int dwClientVersion, IntPtr pReserved, out int pdwNegotiatedVersion, out IntPtr phClientHandle);
    
    [DllImport("wlanapi.dll", SetLastError = true)]
    private static extern int WlanCloseHandle(IntPtr hClientHandle, IntPtr pReserved);
    
    [DllImport("wlanapi.dll", SetLastError = true)]
    private static extern int WlanEnumInterfaces(IntPtr hClientHandle, IntPtr pReserved, out IntPtr ppInterfaceList);
    
    [DllImport("wlanapi.dll")]
    private static extern void WlanFreeMemory(IntPtr pMemory);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WLAN_INTERFACE_INFO
    {
        public Guid InterfaceGuid;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string strInterfaceDescription;
        public int isState; // WLAN_INTERFACE_STATE
    }

    public static bool IsVirtualWifiAdapter(string? description, string? name = null)
    {
        var desc = description ?? "";
        var ifaceName = name ?? "";
        return desc.Contains("Wi-Fi Direct", StringComparison.OrdinalIgnoreCase) ||
               desc.Contains("Virtual", StringComparison.OrdinalIgnoreCase) ||
               desc.Contains("Hosted Network", StringComparison.OrdinalIgnoreCase) ||
               desc.Contains("Miniport", StringComparison.OrdinalIgnoreCase) ||
               desc.Contains("Loopback", StringComparison.OrdinalIgnoreCase) ||
               ifaceName.Contains("Local Area Connection*", StringComparison.OrdinalIgnoreCase);
    }

    public static NetworkInterface? SelectPrimaryWifiInterface(IEnumerable<NetworkInterface> interfaces)
    {
        var wireless = interfaces
            .Where(ni => ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
            .ToList();
        if (wireless.Count == 0) return null;

        return wireless.FirstOrDefault(ni => !IsVirtualWifiAdapter(ni.Description, ni.Name) && ni.OperationalStatus == OperationalStatus.Up)
            ?? wireless.FirstOrDefault(ni => !IsVirtualWifiAdapter(ni.Description, ni.Name))
            ?? wireless.FirstOrDefault(ni => ni.OperationalStatus == OperationalStatus.Up)
            ?? wireless.First();
    }

    public async Task<WiFiAdapterInfo> GetAdapterInfoAsync()
    {
        return await Task.Run(() =>
        {
            try
            {
                // === Layer 1: Native WiFi API (language-independent, most reliable) ===
                try
                {
                    if (WlanOpenHandle(2, IntPtr.Zero, out _, out var clientHandle) == 0)
                    {
                        try
                        {
                            if (WlanEnumInterfaces(clientHandle, IntPtr.Zero, out var pList) == 0 && pList != IntPtr.Zero)
                            {
                                try
                                {
                                    // First 4 bytes = dwNumberOfItems
                                    int count = Marshal.ReadInt32(pList);
                                    if (count > 0)
                                    {
                                        int structSize = Marshal.SizeOf<WLAN_INTERFACE_INFO>();
                                        WLAN_INTERFACE_INFO? selected = null;
                                        for (int i = 0; i < count; i++)
                                        {
                                            var infoPtr = pList + 8 + i * structSize;
                                            var candidate = Marshal.PtrToStructure<WLAN_INTERFACE_INFO>(infoPtr);
                                            if (IsVirtualWifiAdapter(candidate.strInterfaceDescription))
                                                continue;
                                            if (selected == null || candidate.isState > 0)
                                            {
                                                selected = candidate;
                                                if (candidate.isState > 0)
                                                    break;
                                            }
                                        }

                                        if (selected is WLAN_INTERFACE_INFO info)
                                        {
                                            // Get MAC from NetworkInterface matching this adapter
                                            string mac = "Unknown";
                                            bool enabled = info.isState > 0; // 0 = not_ready

                                            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                                            {
                                                if (ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 &&
                                                    ni.Description == info.strInterfaceDescription)
                                                {
                                                    mac = string.Join(":", ni.GetPhysicalAddress().GetAddressBytes().Select(b => b.ToString("X2")));
                                                    enabled = ni.OperationalStatus == OperationalStatus.Up;
                                                    break;
                                                }
                                            }

                                            return new WiFiAdapterInfo(info.strInterfaceDescription, mac, enabled);
                                        }
                                    }
                                }
                                finally { WlanFreeMemory(pList); }
                            }
                        }
                        finally { WlanCloseHandle(clientHandle, IntPtr.Zero); }
                    }
                }
                catch { /* Native WiFi not available, try WMI */ }

                // === Layer 2: WMI with AdapterTypeID=9 (language-independent) ===
                WiFiAdapterInfo? firstPhysicalWmi = null;
                foreach (var adapter in NativeWmiClient.Query(
                    "SELECT Name, MACAddress, NetEnabled FROM Win32_NetworkAdapter WHERE " +
                    "(AdapterTypeID = 9 OR Name LIKE '%Wi-Fi%' OR Name LIKE '%Wireless%' OR " +
                    "Name LIKE '%WLAN%' OR Name LIKE '%802.11%' OR Name LIKE '%WiFi%') " +
                    "AND PhysicalAdapter = TRUE"))
                {
                    var name = adapter.GetValueOrDefault("Name")?.ToString() ?? "Unknown";
                    if (IsVirtualWifiAdapter(name)) continue;

                    var mac = adapter.GetValueOrDefault("MACAddress")?.ToString() ?? "Unknown";
                    var enabled = Convert.ToBoolean(adapter.GetValueOrDefault("NetEnabled") ?? false, CultureInfo.InvariantCulture);

                    var info = new WiFiAdapterInfo(name, mac, enabled);
                    if (enabled) return info;
                    firstPhysicalWmi ??= info;
                }
                if (firstPhysicalWmi != null)
                    return firstPhysicalWmi;

                // === Layer 3: .NET NetworkInterface (prefer physical & Up, skip Wi-Fi Direct virtual adapters) ===
                var primaryWifi = SelectPrimaryWifiInterface(NetworkInterface.GetAllNetworkInterfaces());
                if (primaryWifi != null)
                {
                    var mac = string.Join(":", primaryWifi.GetPhysicalAddress().GetAddressBytes().Select(b => b.ToString("X2")));
                    return new WiFiAdapterInfo(primaryWifi.Description, mac, primaryWifi.OperationalStatus == OperationalStatus.Up);
                }

                return new WiFiAdapterInfo("Not Found", "N/A", false);
            }
            catch
            {
                return new WiFiAdapterInfo("Unknown", "N/A", false);
            }
        });
    }

    private static string? RunNetshCommand(string arguments, int timeoutMs = 5000)
    {
        var psi = new ProcessStartInfo
        {
            FileName = "netsh",
            Arguments = arguments,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var process = Process.Start(psi);
        if (process == null) return null;

        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(timeoutMs))
        {
            try { process.Kill(entireProcessTree: true); } catch { /* ignore */ }
            return null;
        }

        try { Task.WaitAll(new Task[] { stdoutTask, stderrTask }, 1000); } catch { /* ignore */ }
        return stdoutTask.IsCompletedSuccessfully ? stdoutTask.Result : null;
    }

    public async Task<List<WiFiNetworkInfo>> ScanNetworksAsync()
    {
        return await Task.Run(() =>
        {
            try
            {
                var output = RunNetshCommand("wlan show networks mode=bssid");
                if (string.IsNullOrWhiteSpace(output))
                    return new List<WiFiNetworkInfo>();

                var currentConnection = GetCurrentConnectionSync();
                return ParseNetshNetworksOutput(output, currentConnection?.Ssid, currentConnection?.SignalStrength ?? 0);
            }
            catch
            {
                return new List<WiFiNetworkInfo>();
            }
        });
    }

    public static List<WiFiNetworkInfo> ParseNetshNetworksOutput(string output, string? connectedSsid, int connectedSignalStrength = 0)
    {
        var networks = new Dictionary<string, WiFiNetworkInfo>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(output))
            return new List<WiFiNetworkInfo>();

        // Split into per-SSID blocks so multiple BSSIDs per SSID never misalign signals/auth
        var blocks = Regex.Split(output, @"(?=^[ \t]*SSID\s+\d+[ \t]*:)", RegexOptions.Multiline);
        // Use [ \t]* (horizontal whitespace only) and \r?$ (Windows CRLF-safe with RegexOptions.Multiline)
        // so hidden SSIDs ("SSID 4 : \r\n    Network type : Infrastructure") NEVER cross lines!
        var ssidPattern = new Regex(@"^[ \t]*SSID\s+\d+[ \t]*:[ \t]*([^\r\n]*)\r?$", RegexOptions.Multiline);
        var signalPattern = new Regex(@"(?:Signal|T(?:í|i)n\s+hi(?:ệ|e)u)[ \t]*:[ \t]*(\d+)%", RegexOptions.IgnoreCase);
        var authPattern = new Regex(@"(?:Authentication|X(?:á|a)c\s+th(?:ự|u)c)[ \t]*:[ \t]*([^\r\n]+)", RegexOptions.IgnoreCase);

        foreach (var block in blocks)
        {
            var ssidMatch = ssidPattern.Match(block);
            if (!ssidMatch.Success) continue;

            var ssid = ssidMatch.Groups[1].Value.Trim();
            if (string.IsNullOrEmpty(ssid)) continue;

            var authMatch = authPattern.Match(block);
            var auth = authMatch.Success ? authMatch.Groups[1].Value.Trim() : "Unknown";

            // Take strongest BSSID signal within THIS SSID block
            int bestSignal = 0;
            foreach (Match sm in signalPattern.Matches(block))
            {
                if (int.TryParse(sm.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int sig) && sig > bestSignal)
                    bestSignal = sig;
            }

            var isConnected = !string.IsNullOrEmpty(connectedSsid) &&
                              string.Equals(connectedSsid, ssid, StringComparison.Ordinal);

            // On Windows 11 24H2+, netsh show networks may omit BSSID/Signal lines for non-elevated apps
            // while netsh show interfaces still reports the connected network's real signal strength.
            if (isConnected && bestSignal == 0 && connectedSignalStrength > 0)
                bestSignal = connectedSignalStrength;

            if (networks.TryGetValue(ssid, out var existing))
            {
                if (bestSignal > existing.SignalStrength || (isConnected && !existing.IsConnected))
                {
                    networks[ssid] = new WiFiNetworkInfo(
                        ssid,
                        Math.Max(bestSignal, existing.SignalStrength),
                        auth != "Unknown" ? auth : existing.Security,
                        isConnected || existing.IsConnected);
                }
            }
            else
            {
                networks[ssid] = new WiFiNetworkInfo(ssid, bestSignal, auth, isConnected);
            }
        }

        return networks.Values
            .OrderByDescending(n => n.IsConnected)
            .ThenByDescending(n => n.SignalStrength)
            .ToList();
    }

    public async Task<WiFiConnectionInfo?> GetCurrentConnectionAsync()
    {
        return await Task.Run(GetCurrentConnectionSync);
    }

    private WiFiConnectionInfo? GetCurrentConnectionSync()
    {
        try
        {
            var output = RunNetshCommand("wlan show interfaces");
            if (string.IsNullOrWhiteSpace(output))
                return null;

            // Get IP info from primary physical Up Wi-Fi interface (skip Wi-Fi Direct virtual adapters)
            string ip = "N/A", gateway = "N/A";
            var activeWifi = SelectPrimaryWifiInterface(NetworkInterface.GetAllNetworkInterfaces());
            if (activeWifi != null && activeWifi.OperationalStatus == OperationalStatus.Up)
            {
                var props = activeWifi.GetIPProperties();
                var ipv4 = props.UnicastAddresses
                    .FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork);
                if (ipv4 != null) ip = ipv4.Address.ToString();

                var gw = props.GatewayAddresses
                    .FirstOrDefault(g => g.Address.AddressFamily == AddressFamily.InterNetwork);
                if (gw != null) gateway = gw.Address.ToString();
            }

            return ParseNetshInterfaceOutput(output, ip, gateway);
        }
        catch
        {
            return null;
        }
    }

    internal static WiFiConnectionInfo? ParseNetshInterfaceOutput(string output, string ip = "N/A", string gateway = "N/A")
    {
        if (string.IsNullOrWhiteSpace(output))
            return null;

        // Split multi-interface output into per-interface blocks so one disconnected or virtual interface
        // does not mask an active physical Wi-Fi connection.
        var blocks = Regex.Split(output, @"(?=^[ \t]*(?:Name|T(?:ê|e)n)[ \t]*:)", RegexOptions.Multiline | RegexOptions.IgnoreCase);
        var namePattern = new Regex(@"^[ \t]*(?:Name|T(?:ê|e)n)[ \t]*:[ \t]*([^\r\n]+)\r?$", RegexOptions.Multiline | RegexOptions.IgnoreCase);
        var descPattern = new Regex(@"^[ \t]*(?:Description|M(?:ô|o)\s+t(?:ả|a))[ \t]*:[ \t]*([^\r\n]+)\r?$", RegexOptions.Multiline | RegexOptions.IgnoreCase);
        var disconnectedPattern = new Regex(
            @"(?:State|Tr(?:ạ|a)ng\s+th(?:á|a)i)[ \t]*:[ \t]*(?:disconnected|đã\s+ngắt\s+kết\s+nối|\u0111\u00e3\s+ng\u1eaft\s+k\u1ebft\s+n\u1ed1i)\b",
            RegexOptions.IgnoreCase);

        foreach (var block in blocks)
        {
            if (string.IsNullOrWhiteSpace(block))
                continue;

            if ((!block.Contains("State", StringComparison.OrdinalIgnoreCase) &&
                 !block.Contains("Trạng thái", StringComparison.OrdinalIgnoreCase) &&
                 !block.Contains("Tr\u1ea1ng th\u00e1i", StringComparison.OrdinalIgnoreCase)) ||
                disconnectedPattern.IsMatch(block))
            {
                continue;
            }

            var ifaceName = namePattern.Match(block).Groups[1].Value.Trim();
            var ifaceDesc = descPattern.Match(block).Groups[1].Value.Trim();
            if (IsVirtualWifiAdapter(ifaceDesc, ifaceName))
                continue;

            // Bilingual regex patterns for EN and VI netsh output (horizontal whitespace + CRLF-safe \r?$)
            var ssidMatch = Regex.Match(block, @"^[ \t]*SSID[ \t]*:[ \t]*([^\r\n]+)\r?$", RegexOptions.Multiline | RegexOptions.IgnoreCase);
            if (!ssidMatch.Success) continue;

            var signalMatch = Regex.Match(block, @"(?:Signal|T(?:í|i)n\s+hi(?:ệ|e)u)[ \t]*:[ \t]*(\d+)%", RegexOptions.IgnoreCase);
            var speedMatch = Regex.Match(block, @"(?:Receive rate \(Mbps\)|T(?:ố|o)c đ(?:ộ|o) nh(?:ậ|a)n \(Mbps\))[ \t]*:[ \t]*(\d+)", RegexOptions.IgnoreCase);
            var channelMatch = Regex.Match(block, @"(?:Channel|K(?:ê|e)nh)[ \t]*:[ \t]*(\d+)", RegexOptions.IgnoreCase);
            var bandMatch = Regex.Match(block, @"(?:Band|B(?:ă|a)ng\s+t(?:ầ|a)n)[ \t]*:[ \t]*([^\r\n]+)", RegexOptions.IgnoreCase);
            var radioTypeMatch = Regex.Match(block, @"(?:Radio type|Lo(?:ạ|a)i ph(?:á|a)t thanh)[ \t]*:[ \t]*([^\r\n]+)", RegexOptions.IgnoreCase);

            var ssid = ssidMatch.Groups[1].Value.Trim();
            var signal = signalMatch.Success ? int.Parse(signalMatch.Groups[1].Value, CultureInfo.InvariantCulture) : 0;
            var speed = speedMatch.Success ? int.Parse(speedMatch.Groups[1].Value, CultureInfo.InvariantCulture) : 0;
            var channel = channelMatch.Success ? int.Parse(channelMatch.Groups[1].Value, CultureInfo.InvariantCulture) : 0;
            var bandLine = bandMatch.Success ? bandMatch.Groups[1].Value.Trim() : null;
            var radioType = radioTypeMatch.Success ? radioTypeMatch.Groups[1].Value.Trim() : null;

            var band = DetermineWiFiBand(channel, bandLine, radioType, speed);

            // Band warning: connected to 2.4GHz when adapter supports 5GHz
            string? bandWarning = null;
            if (band.StartsWith("2.4"))
            {
                if (speed > 72) // If adapter supports high link speeds, it likely supports 5GHz
                    bandWarning = "ℹ️ Connected to 2.4 GHz band — try connecting to 5 GHz for better speed";
                else
                    bandWarning = "ℹ️ Connected to 2.4 GHz band — range is good but speed is limited";
            }

            return new WiFiConnectionInfo(ssid, signal, ip, gateway, speed, band, channel, bandWarning);
        }

        return null;
    }

    internal static string DetermineWiFiBand(int channel, string? bandLine, string? radioType, int speedMbps)
    {
        // Explicit Band line from Windows 11 netsh is authoritative (disambiguates 6 GHz channels 1..177)
        if (!string.IsNullOrWhiteSpace(bandLine))
        {
            if (bandLine.Contains("6", StringComparison.OrdinalIgnoreCase) && !bandLine.Contains("2.4"))
                return "6 GHz";
            if (bandLine.Contains("5", StringComparison.OrdinalIgnoreCase))
                return "5 GHz";
            if (bandLine.Contains("2.4", StringComparison.OrdinalIgnoreCase))
                return "2.4 GHz";
        }

        if (channel > 0)
        {
            if ((channel >= 15 && channel <= 35) || (channel > 177 && channel <= 233))
                return "6 GHz";
            if (channel >= 1 && channel <= 14)
                return "2.4 GHz";
            if (channel >= 36 && channel <= 177)
                return "5 GHz";
        }

        if (!string.IsNullOrWhiteSpace(radioType))
        {
            var rt = radioType.ToLowerInvariant();
            if (rt.Contains("be"))
                return "6 GHz (estimated)";
            if (rt.Contains("ax") || rt.Contains("ac") || rt.Contains("n"))
                return speedMbps > 72 ? "5 GHz (estimated)" : "2.4 GHz (estimated)";
        }

        return "Unknown";
    }

    public async Task<SpeedTestResult> RunSpeedTestAsync(CancellationToken ct = default)
    {
        // Real speed test using ping, download and upload
        var (ping, jitter) = await MeasurePingWithJitterAsync(ct);
        var download = await MeasureDownloadSpeedAsync(ct);
        var upload = await MeasureUploadSpeedAsync(ct);

        return new SpeedTestResult(download, upload, ping, jitter);
    }

    private async Task<(int avgPing, double jitter)> MeasurePingWithJitterAsync(CancellationToken ct)
    {
        try
        {
            using var ping = new Ping();
            var targets = new[] { "8.8.8.8", "1.1.1.1", "208.67.222.222" };
            var times = new List<long>();

            // 10 pings for better statistical significance (jitter needs multiple samples)
            for (int round = 0; round < 3; round++)
            {
                foreach (var target in targets)
                {
                    if (ct.IsCancellationRequested) break;
                    try
                    {
                        var reply = await ping.SendPingAsync(target, 1000);
                        if (reply.Status == IPStatus.Success)
                            times.Add(reply.RoundtripTime);
                    }
                    catch {
                        // Intentionally empty - exception swallowed
                    }
                }
            }

            if (times.Count == 0) return (999, 0);

            var avgPing = (int)times.Average();

            // Jitter = standard deviation of RTTs
            var mean = times.Average();
            var sumSquaredDiffs = times.Sum(t => (t - mean) * (t - mean));
            var jitter = Math.Round(Math.Sqrt(sumSquaredDiffs / times.Count), 1);

            return (avgPing, jitter);
        }
        catch
        {
            return (999, 0);
        }
    }

    private async Task<double> MeasureDownloadSpeedAsync(CancellationToken ct)
    {
        // Prefer Cloudflare (CDN, accurate streaming). Fallback list for blocked regions.
        // Sample 2 successful endpoints and take max (avoids under-report from cold path).
        var testUrls = new[]
        {
            ("https://speed.cloudflare.com/__down?bytes=25000000", 25_000_000L),
            ("https://speed.cloudflare.com/__down?bytes=10000000", 10_000_000L),
            ("http://speedtest.tele2.net/10MB.zip", 10_485_760L),
            ("http://ipv4.download.thinkbroadband.com/10MB.zip", 10_485_760L),
        };

        var samples = new List<double>(3);
        foreach (var (url, maxBytes) in testUrls)
        {
            if (ct.IsCancellationRequested || samples.Count >= 2) break;
            try
            {
                var sw = Stopwatch.StartNew();
                using var response = await _httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct)
                    .ConfigureAwait(false);
                if (!response.IsSuccessStatusCode) continue;

                await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                var buffer = new byte[128 * 1024];
                long totalBytes = 0;
                int bytesRead;
                // Longer sample window = better accuracy on high-Mbps links
                while ((bytesRead = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), ct).ConfigureAwait(false)) > 0)
                {
                    totalBytes += bytesRead;
                    if (sw.Elapsed.TotalSeconds >= 8 || totalBytes >= maxBytes) break;
                }
                sw.Stop();

                // Accept high-throughput links that finish maxBytes quickly (e.g. >0.15s) while still guarding against cached/instant 0ms hits
                if (totalBytes >= 500_000 && sw.Elapsed.TotalSeconds >= 0.15 && (sw.Elapsed.TotalSeconds >= 1.0 || totalBytes >= maxBytes))
                {
                    var sizeMb = totalBytes / 1024.0 / 1024.0;
                    var speedMbps = (sizeMb * 8) / sw.Elapsed.TotalSeconds;
                    samples.Add(speedMbps);
                }
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                Debug.WriteLine($"[WiFiTestService] Download sample failed: {ex.Message}");
            }
        }

        if (samples.Count == 0) return 0;
        // Best successful sample (CDN path usually highest / most representative of peak)
        return Math.Round(samples.Max(), 1);
    }
    
    private async Task<double> MeasureUploadSpeedAsync(CancellationToken ct)
    {
        // 4MB payload — 1MB under-reports on fast links (handshake dominates)
        var data = new byte[4 * 1_048_576];
        Random.Shared.NextBytes(data);

        var testUrls = new[]
        {
            "https://speed.cloudflare.com/__up",
            "https://httpbin.org/post"
        };

        var samples = new List<double>(2);
        foreach (var url in testUrls)
        {
            if (ct.IsCancellationRequested || samples.Count >= 2) break;
            try
            {
                var sw = Stopwatch.StartNew();
                using var content = new ByteArrayContent(data);
                content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");
                using var response = await _httpClient.PostAsync(url, content, ct).ConfigureAwait(false);
                sw.Stop();

                if (response.IsSuccessStatusCode && sw.Elapsed.TotalSeconds >= 0.15)
                {
                    var sizeMb = data.Length / 1024.0 / 1024.0;
                    samples.Add((sizeMb * 8) / sw.Elapsed.TotalSeconds);
                }
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                Debug.WriteLine($"[WiFiTestService] Upload sample failed: {ex.Message}");
            }
        }

        if (samples.Count == 0) return 0;
        return Math.Round(samples.Max(), 1);
    }
}
