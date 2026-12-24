using LibreHardwareMonitor.Hardware;
using LaptopTesterPro.Core.Models;
using System.Diagnostics;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// User-mode CPU clock reader using Windows PerformanceCounter
/// ("Processor Information", "% Processor Performance", "_Total") * Win32_Processor.MaxClockSpeed.
/// Used whenever kernel drivers (WinRing0 / LibreHardwareMonitor) are disabled.
/// </summary>
internal sealed class UserModeCpuFrequencyReader : IDisposable
{
    private readonly object _lock = new();
    private PerformanceCounter? _counter;
    private uint _cachedBaseClockMHz;
    private bool _initAttempted;
    private bool _primed;

    public bool IsAvailable
    {
        get
        {
            lock (_lock)
            {
                EnsureInitializedLocked();
                return _counter != null && _cachedBaseClockMHz > 0;
            }
        }
    }

    public void Prime(uint baseClockMHz = 0)
    {
        lock (_lock)
        {
            if (baseClockMHz > 0)
                _cachedBaseClockMHz = baseClockMHz;
            EnsureInitializedLocked();
            if (_counter != null && !_primed)
            {
                try
                {
                    _ = _counter.NextValue();
                    _primed = true;
                }
                catch
                {
                    DisposeCounterLocked();
                }
            }
        }
    }

    public float ReadClockMHz(uint overrideBaseClockMHz = 0)
    {
        if (!OperatingSystem.IsWindows())
            return 0f;

        lock (_lock)
        {
            if (overrideBaseClockMHz > 0)
                _cachedBaseClockMHz = overrideBaseClockMHz;

            EnsureInitializedLocked();
            if (_counter == null || _cachedBaseClockMHz == 0)
                return 0f;

            try
            {
                var pct = _counter.NextValue();
                _primed = true;
                if (pct <= 0)
                    return 0f;
                return _cachedBaseClockMHz * (pct / 100f);
            }
            catch
            {
                DisposeCounterLocked();
                return 0f;
            }
        }
    }

    private void EnsureInitializedLocked()
    {
        if (_initAttempted || !OperatingSystem.IsWindows())
            return;
        _initAttempted = true;

        if (_cachedBaseClockMHz == 0)
            _cachedBaseClockMHz = QueryBaseClockMHz();

        if (_cachedBaseClockMHz == 0)
            return;

        try
        {
            var counter = new PerformanceCounter("Processor Information", "% Processor Performance", "_Total");
            _ = counter.NextValue();
            _counter = counter;
            _primed = true;
        }
        catch
        {
            _counter = null;
        }
    }

    private static uint QueryBaseClockMHz()
    {
        try
        {
            foreach (var obj in NativeWmiClient.Query("SELECT MaxClockSpeed FROM Win32_Processor"))
            {
                var mhz = Convert.ToUInt32(obj.GetValueOrDefault("MaxClockSpeed") ?? 0);
                if (mhz > 0) return mhz;
            }
        }
        catch { /* WMI unavailable */ }
        return 0;
    }

    private void DisposeCounterLocked()
    {
        try { _counter?.Dispose(); } catch { /* ignore */ }
        _counter = null;
    }

    public void Dispose()
    {
        lock (_lock)
        {
            DisposeCounterLocked();
        }
    }
}

public class TemperatureService : ITemperatureService, IDisposable
{
    private readonly IHardwareMonitorProvider _monitorProvider;
    private readonly bool _ownsProvider;
    private readonly UserModeCpuFrequencyReader _freqReader = new();

    public TemperatureService(IHardwareMonitorProvider? monitorProvider = null)
    {
        _monitorProvider = monitorProvider ?? HardwareMonitorProvider.Shared;
        _ownsProvider = monitorProvider != null && !ReferenceEquals(monitorProvider, HardwareMonitorProvider.Shared);
    }

    public async Task<Dictionary<string, float>> GetTemperaturesAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await Task.Run(() =>
        {
            var temps = new Dictionary<string, float>();
            var hasCpuTemp = false;

            _monitorProvider.Execute(computer =>
            {
                foreach (var hardware in computer.Hardware)
                {
                    _monitorProvider.UpdateHardware(hardware);

                    var prefix = hardware.HardwareType switch
                    {
                        HardwareType.Cpu => "CPU",
                        HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel => "GPU",
                        HardwareType.Storage => "SSD",
                        HardwareType.Motherboard => "MB",
                        _ => ""
                    };

                    foreach (var sensor in hardware.Sensors)
                    {
                        if (sensor.SensorType == SensorType.Temperature && sensor.Value.HasValue)
                        {
                            string name;
                            if (hardware.HardwareType == HardwareType.Storage)
                            {
                                name = $"SSD: {hardware.Name}";
                            }
                            else if (!string.IsNullOrEmpty(prefix))
                            {
                                name = $"{prefix}: {sensor.Name}";
                                if (prefix == "CPU") hasCpuTemp = true;
                            }
                            else
                            {
                                name = $"{hardware.Name} - {sensor.Name}";
                            }

                            if (!temps.ContainsKey(name) || temps[name] < sensor.Value.Value)
                            {
                                temps[name] = sensor.Value.Value;
                            }
                        }
                    }

                    foreach (var subHardware in hardware.SubHardware)
                    {
                        _monitorProvider.UpdateHardware(subHardware);
                        foreach (var sensor in subHardware.Sensors)
                        {
                            if (sensor.SensorType == SensorType.Temperature && sensor.Value.HasValue)
                            {
                                var name = $"{subHardware.Name} - {sensor.Name}";
                                if (!temps.ContainsKey(name) || temps[name] < sensor.Value.Value)
                                {
                                    temps[name] = sensor.Value.Value;
                                }
                            }
                        }
                    }
                }
                return true;
            }, false);

            if (!hasCpuTemp)
            {
                try
                {
                    var wmiTemp = GetCpuTempFromWmi();
                    if (wmiTemp > 0)
                    {
                        temps["CPU: Temperature (WMI)"] = wmiTemp;
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[TemperatureService] WMI CPU temp fallback error: {ex.Message}");
                }
            }

            return temps;
        }, cancellationToken);
    }
    
    /// <summary>
    /// Returns the friendly CPU marketing brand name (e.g. "Intel Core i7-6600U CPU @ 2.60GHz")
    /// instead of raw PROCESSOR_IDENTIFIER ("Intel64 Family 6 Model 78 Stepping 3, GenuineIntel").
    /// </summary>
    public static string GetFriendlyCpuName()
    {
        if (OperatingSystem.IsWindows())
        {
            try
            {
                using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                    @"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
                var regName = key?.GetValue("ProcessorNameString")?.ToString();
                if (!string.IsNullOrWhiteSpace(regName))
                    return CleanCpuBrandName(regName);
            }
            catch { /* fallback to WMI */ }

            try
            {
                foreach (var obj in NativeWmiClient.Query("SELECT Name FROM Win32_Processor"))
                {
                    var wmiName = obj.GetValueOrDefault("Name")?.ToString();
                    if (!string.IsNullOrWhiteSpace(wmiName))
                        return CleanCpuBrandName(wmiName);
                }
            }
            catch { /* fallback to env var */ }
        }

        var fallback = Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER");
        return !string.IsNullOrWhiteSpace(fallback) ? fallback.Trim() : "Unknown CPU";
    }

    internal static string CleanCpuBrandName(string rawName)
    {
        if (string.IsNullOrWhiteSpace(rawName))
            return "Unknown CPU";

        var cleaned = rawName
            .Replace("(R)", "", StringComparison.OrdinalIgnoreCase)
            .Replace("(TM)", "", StringComparison.OrdinalIgnoreCase)
            .Replace("\u00AE", "")
            .Replace("\u2122", "");
        return System.Text.RegularExpressions.Regex.Replace(cleaned, @"\s+", " ").Trim();
    }

    internal static float TryReadCpuTempFromWmi()
    {
        if (!OperatingSystem.IsWindows())
            return 0;

        try
        {
            // Try MSAcpi_ThermalZoneTemperature — prefer CPU zone (e.g. ACPI\ThermalZone\CPUZ_0)
            // over dummy 0°C zones like GFXZ_0=2732 (273.2K = 0.0°C)
            var results = NativeWmiClient.Query(
                "SELECT InstanceName, CurrentTemperature FROM MSAcpi_ThermalZoneTemperature",
                @"root\wmi");
            float firstValid = 0;
            foreach (var obj in results)
            {
                var rawTemp = obj.GetValueOrDefault("CurrentTemperature");
                if (rawTemp == null) continue;
                var temp = Convert.ToDouble(rawTemp);
                // WMI returns temperature in tenths of Kelvin
                var celsius = (temp - 2732) / 10.0;
                if (celsius > 1.0 && celsius < 150) // Exclude 2732 (0.0°C dummy zone)
                {
                    var instanceName = obj.GetValueOrDefault("InstanceName")?.ToString() ?? "";
                    if (instanceName.Contains("CPU", StringComparison.OrdinalIgnoreCase))
                        return (float)Math.Round(celsius, 1);
                    if (firstValid <= 0)
                        firstValid = (float)Math.Round(celsius, 1);
                }
            }
            if (firstValid > 0)
                return firstValid;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[TemperatureService] GetCpuTempFromWmi error: {ex.Message}");
        }
        
        return 0;
    }

    private float GetCpuTempFromWmi() => TryReadCpuTempFromWmi();
    
    private float GetGpuTempFromWmi()
    {
        try
        {
            // Try to get GPU temp from Win32_VideoController thermal info
            // Note: Intel integrated GPUs typically don't expose temperature via WMI
            // This is a best-effort attempt
            
            // Method 1: Try NVIDIA WMI if available
            try
            {
                _ = NativeWmiClient.Query(
                    "SELECT Name FROM Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine",
                    @"root\cimv2");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[TemperatureService] NVIDIA WMI query error: {ex.Message}");
            }
            
            // Method 2: For Intel iGPU, temperature is often shared with CPU package
            // Return 0 to indicate no separate GPU temp available
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[TemperatureService] GetGpuTempFromWmi error: {ex.Message}");
        }
        
        return 0;
    }

    public async Task StartMonitoringAsync(
        Action<Dictionary<string, float>> onUpdate, 
        CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                var temps = await GetTemperaturesAsync();
                onUpdate(temps);
                await Task.Delay(1000, cancellationToken);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[TemperatureService] Monitoring error: {ex.Message}");
                try { await Task.Delay(2000, cancellationToken); }
                catch (OperationCanceledException) { break; }
            }
        }
    }

    public async Task<Dictionary<string, float>> GetFanSpeedsAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await Task.Run(() => _monitorProvider.Execute(computer =>
        {
            var fans = new Dictionary<string, float>();
            foreach (var hardware in computer.Hardware)
            {
                _monitorProvider.UpdateHardware(hardware);

                foreach (var sensor in hardware.Sensors)
                {
                    if (sensor.SensorType == SensorType.Fan && sensor.Value.HasValue)
                    {
                        fans[$"{hardware.Name}: {sensor.Name}"] = sensor.Value.Value;
                    }
                }

                foreach (var subHardware in hardware.SubHardware)
                {
                    _monitorProvider.UpdateHardware(subHardware);
                    foreach (var sensor in subHardware.Sensors)
                    {
                        if (sensor.SensorType == SensorType.Fan && sensor.Value.HasValue)
                        {
                            fans[$"{subHardware.Name}: {sensor.Name}"] = sensor.Value.Value;
                        }
                    }
                }
            }
            return fans;
        }, new Dictionary<string, float>()), cancellationToken);
    }

    public async Task<Dictionary<string, float>> GetCpuClockSpeedsAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var clocks = await Task.Run(() => _monitorProvider.Execute(computer =>
        {
            var result = new Dictionary<string, float>();
            foreach (var hardware in computer.Hardware)
            {
                if (hardware.HardwareType != HardwareType.Cpu) continue;

                _monitorProvider.UpdateHardware(hardware);
                foreach (var sensor in hardware.Sensors)
                {
                    if (sensor.SensorType == SensorType.Clock && sensor.Value.HasValue)
                    {
                        result[sensor.Name] = sensor.Value.Value;
                    }
                }
            }
            return result;
        }, new Dictionary<string, float>()), cancellationToken).ConfigureAwait(false);

        if (clocks.Count == 0 && _freqReader.IsAvailable)
        {
            var mhz = _freqReader.ReadClockMHz();
            if (mhz <= 0)
            {
                await Task.Delay(100, cancellationToken).ConfigureAwait(false);
                mhz = _freqReader.ReadClockMHz();
            }
            if (mhz > 0)
                clocks["CPU Average (PerfCounter)"] = mhz;
        }

        return clocks;
    }

    public async Task<double> GetGpuLoadPercentAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await Task.Run(() => _monitorProvider.Execute(computer =>
        {
            double maxLoad = 0;
            foreach (var hardware in computer.Hardware)
            {
                if (hardware.HardwareType is not (HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel))
                    continue;

                _monitorProvider.UpdateHardware(hardware);
                foreach (var sensor in hardware.Sensors)
                {
                    if (sensor.SensorType == SensorType.Load && sensor.Value.HasValue)
                        maxLoad = Math.Max(maxLoad, sensor.Value.Value);
                }
            }
            return maxLoad;
        }, 0.0), cancellationToken);
    }

    /// <summary>
    /// Reads independent ACPI ThermalZone temperatures (MSAcpi_ThermalZoneTemperature)
    /// converted from tenths-of-Kelvin to Celsius, filtered to physically valid 1..125°C.
    /// </summary>
    public static List<double> ReadAcpiThermalZonesCelsius()
    {
        var zones = new List<double>();
        if (!OperatingSystem.IsWindows())
            return zones;

        try
        {
            foreach (var obj in NativeWmiClient.Query(
                "SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature",
                @"root\WMI"))
            {
                var raw = obj.GetValueOrDefault("CurrentTemperature");
                if (raw == null) continue;
                var tenthsK = Convert.ToDouble(raw);
                var celsius = (tenthsK / 10.0) - 273.15;
                if (celsius is >= 1.0 and <= 125.0)
                    zones.Add(celsius);
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[TemperatureService] ACPI ThermalZone read failed: {ex.Message}");
        }
        return zones;
    }

    public void Dispose()
    {
        _freqReader.Dispose();
        if (_ownsProvider)
            _monitorProvider.Dispose();
        GC.SuppressFinalize(this);
    }
}
