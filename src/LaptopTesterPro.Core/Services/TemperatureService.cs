using LibreHardwareMonitor.Hardware;
using LaptopTesterPro.Core.Models;
using System.Management;

namespace LaptopTesterPro.Core.Services;

public class TemperatureService : ITemperatureService, IDisposable
{
    private readonly IHardwareMonitorProvider _monitorProvider;
    private readonly bool _ownsProvider;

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
        });
    }
    
    private float GetCpuTempFromWmi()
    {
        try
        {
            // Try MSAcpi_ThermalZoneTemperature (available on most systems)
            using var searcher = new ManagementObjectSearcher(@"root\wmi", 
                "SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature");
            foreach (var obj in searcher.Get())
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
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[TemperatureService] GetCpuTempFromWmi error: {ex.Message}");
        }
        
        return 0;
    }
    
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
        }, new Dictionary<string, float>()));
    }

    public async Task<Dictionary<string, float>> GetCpuClockSpeedsAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await Task.Run(() => _monitorProvider.Execute(computer =>
        {
            var clocks = new Dictionary<string, float>();
            foreach (var hardware in computer.Hardware)
            {
                if (hardware.HardwareType != HardwareType.Cpu) continue;

                hardware.Update();
                foreach (var sensor in hardware.Sensors)
                {
                    if (sensor.SensorType == SensorType.Clock && sensor.Value.HasValue)
                    {
                        clocks[sensor.Name] = sensor.Value.Value;
                    }
                }
            }
            return clocks;
        }, new Dictionary<string, float>()));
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
        if (_ownsProvider)
            _monitorProvider.Dispose();
        GC.SuppressFinalize(this);
    }
}
