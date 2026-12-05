using LibreHardwareMonitor.Hardware;
using LaptopTesterPro.Core.Models;
using System.Management;

namespace LaptopTesterPro.Core.Services;

public class TemperatureService : ITemperatureService, IDisposable
{
    private readonly Computer _computer;
    private bool _isInitialized;

    public TemperatureService()
    {
        _computer = new Computer
        {
            IsCpuEnabled = true,
            IsGpuEnabled = true,
            IsMotherboardEnabled = true,
            IsStorageEnabled = true
        };
    }

    private void EnsureInitialized()
    {
        if (!HardwareSensorPolicy.LegacyKernelSensorsEnabled)
            return;

        if (!_isInitialized)
        {
            try
            {
                _computer.Open();
                _isInitialized = true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[TemperatureService] Failed to open hardware monitor: {ex.Message}");
            }
        }
    }

    public async Task<Dictionary<string, float>> GetTemperaturesAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await Task.Run(() =>
        {
            EnsureInitialized();
            var temps = new Dictionary<string, float>();
            
            if (!_isInitialized)
            {
                // Hardware monitor failed to open — try WMI fallback only
                try
                {
                    var wmiTemp = GetCpuTempFromWmi();
                    if (wmiTemp > 0) temps["CPU: Temperature (WMI)"] = wmiTemp;
                }
                catch { /* WMI also failed */ }
                return temps;
            }
            
            bool hasCpuTemp = false;

            foreach (var hardware in _computer.Hardware)
            {
                hardware.Update();
                
                // Determine component type prefix for clearer display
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
                            // For storage, show drive name clearly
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
                        
                        // Avoid duplicates - keep highest temp for same component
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
            
            // Fallback: Try WMI for CPU temperature if LibreHardwareMonitor didn't find it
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
        EnsureInitialized();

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
        return await Task.Run(() =>
        {
            EnsureInitialized();
            var fans = new Dictionary<string, float>();
            
            if (!_isInitialized) return fans;

            foreach (var hardware in _computer.Hardware)
            {
                hardware.Update();
                
                // Fan sensors are typically on motherboard or its sub-hardware
                foreach (var sensor in hardware.Sensors)
                {
                    if (sensor.SensorType == SensorType.Fan && sensor.Value.HasValue)
                    {
                        var name = $"{hardware.Name}: {sensor.Name}";
                        fans[name] = sensor.Value.Value;
                    }
                }

                foreach (var subHardware in hardware.SubHardware)
                {
                    subHardware.Update();
                    foreach (var sensor in subHardware.Sensors)
                    {
                        if (sensor.SensorType == SensorType.Fan && sensor.Value.HasValue)
                        {
                            var name = $"{subHardware.Name}: {sensor.Name}";
                            fans[name] = sensor.Value.Value;
                        }
                    }
                }
            }

            return fans;
        });
    }

    public async Task<Dictionary<string, float>> GetCpuClockSpeedsAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await Task.Run(() =>
        {
            EnsureInitialized();
            var clocks = new Dictionary<string, float>();
            
            if (!_isInitialized) return clocks;

            foreach (var hardware in _computer.Hardware)
            {
                if (hardware.HardwareType != HardwareType.Cpu) continue;
                
                hardware.Update();
                
                foreach (var sensor in hardware.Sensors)
                {
                    if (sensor.SensorType == SensorType.Clock && sensor.Value.HasValue)
                    {
                        var name = sensor.Name; // e.g., "Core #0", "Core #1", "Bus Speed"
                        clocks[name] = sensor.Value.Value; // MHz
                    }
                }
            }

            return clocks;
        });
    }

    public async Task<double> GetGpuLoadPercentAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await Task.Run(() =>
        {
            EnsureInitialized();
            if (!_isInitialized) return 0;

            double maxLoad = 0;
            foreach (var hardware in _computer.Hardware)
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
        }, cancellationToken);
    }

    public void Dispose()
    {
        if (_isInitialized)
        {
            _computer.Close();
        }
        GC.SuppressFinalize(this);
    }
}
