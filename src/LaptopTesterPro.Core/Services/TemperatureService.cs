using LibreHardwareMonitor.Hardware;
using LaptopTesterPro.Core.Models;
using System.Diagnostics;
using System.Management;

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
            using var searcher = new ManagementObjectSearcher("SELECT MaxClockSpeed FROM Win32_Processor");
            foreach (ManagementObject obj in searcher.Get())
            {
                using (obj)
                {
                    var mhz = Convert.ToUInt32(obj["MaxClockSpeed"] ?? 0);
                    if (mhz > 0) return mhz;
                }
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
                    hardware.Update();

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
                        subHardware.Update();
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
    
    internal static float TryReadCpuTempFromWmi()
    {
        if (!OperatingSystem.IsWindows())
            return 0;

        try
        {
            // Try MSAcpi_ThermalZoneTemperature (available on most systems)
            using var searcher = new ManagementObjectSearcher(@"root\wmi", 
                "SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature");
            foreach (ManagementObject obj in searcher.Get())
            {
                using (obj)
                {
                    var temp = Convert.ToDouble(obj["CurrentTemperature"]);
                    // WMI returns temperature in tenths of Kelvin
                    var celsius = (temp - 2732) / 10.0;
                    if (celsius > 0 && celsius < 150) // Sanity check
                    {
                        return (float)celsius;
                    }
                }
            }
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
                using var searcher = new ManagementObjectSearcher(@"root\cimv2", 
                    "SELECT * FROM Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine");
                // NVIDIA exposes temp differently, this is just for detection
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
                hardware.Update();

                foreach (var sensor in hardware.Sensors)
                {
                    if (sensor.SensorType == SensorType.Fan && sensor.Value.HasValue)
                    {
                        fans[$"{hardware.Name}: {sensor.Name}"] = sensor.Value.Value;
                    }
                }

                foreach (var subHardware in hardware.SubHardware)
                {
                    subHardware.Update();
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

                hardware.Update();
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

                hardware.Update();
                foreach (var sensor in hardware.Sensors)
                {
                    if (sensor.SensorType == SensorType.Load && sensor.Value.HasValue)
                        maxLoad = Math.Max(maxLoad, sensor.Value.Value);
                }
            }
            return maxLoad;
        }, 0.0), cancellationToken);
    }

    public void Dispose()
    {
        _freqReader.Dispose();
        if (_ownsProvider)
            _monitorProvider.Dispose();
        GC.SuppressFinalize(this);
    }
}
