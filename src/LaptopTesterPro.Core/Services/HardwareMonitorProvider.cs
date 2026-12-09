using LibreHardwareMonitor.Hardware;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Thread-safe shared lifecycle manager for LibreHardwareMonitor's <see cref="Computer"/>.
/// Avoids multiple concurrent hardware monitor instances contending for MSR/SMBus/EC sensors.
/// </summary>
public interface IHardwareMonitorProvider : IDisposable
{
    bool IsAvailable { get; }
    T Execute<T>(Func<Computer, T> action, T fallback);
    void UpdateHardware(IHardware hardware) => hardware?.Update();
}

public sealed class HardwareMonitorProvider : IHardwareMonitorProvider
{
    public static HardwareMonitorProvider Shared { get; } = new();

    private const long DefaultUpdateCooldownMs = 200;

    private readonly object _lock = new();
    private readonly long _updateCooldownMs;
    private readonly bool _ignorePolicyForTesting;
    private readonly Dictionary<IHardware, long> _lastUpdateTicks = new(ReferenceEqualityComparer.Instance);
    private Computer? _computer;
    private bool _initAttempted;
    private bool _disposed;

    public HardwareMonitorProvider() : this(DefaultUpdateCooldownMs, false)
    {
    }

    internal HardwareMonitorProvider(long updateCooldownMs, bool ignorePolicyForTesting = false)
    {
        _updateCooldownMs = Math.Max(0, updateCooldownMs);
        _ignorePolicyForTesting = ignorePolicyForTesting;
    }

    public bool IsAvailable
    {
        get
        {
            if (_disposed || !HardwareSensorPolicy.LegacyKernelSensorsEnabled)
                return false;

            lock (_lock)
            {
                EnsureInitializedLocked();
                return _computer != null;
            }
        }
    }

    public T Execute<T>(Func<Computer, T> action, T fallback)
    {
        if (action == null || _disposed || !HardwareSensorPolicy.LegacyKernelSensorsEnabled)
            return fallback;

        lock (_lock)
        {
            if (_disposed)
                return fallback;

            EnsureInitializedLocked();
            if (_computer == null)
                return fallback;

            try
            {
                return action(_computer);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[HardwareMonitorProvider] Query failed: {ex.Message}");
                return fallback;
            }
        }
    }

    public void UpdateHardware(IHardware hardware)
    {
        if (hardware == null || _disposed || (!_ignorePolicyForTesting && !HardwareSensorPolicy.LegacyKernelSensorsEnabled))
            return;

        lock (_lock)
        {
            if (_disposed)
                return;

            var now = Environment.TickCount64;
            if (_updateCooldownMs > 0 &&
                _lastUpdateTicks.TryGetValue(hardware, out var lastTick) &&
                now - lastTick < _updateCooldownMs)
            {
                return;
            }

            hardware.Update();
            _lastUpdateTicks[hardware] = Environment.TickCount64;
        }
    }

    private void EnsureInitializedLocked()
    {
        if (_computer != null || _initAttempted || _disposed)
            return;

        _initAttempted = true;
        if (!HardwareSensorPolicy.LegacyKernelSensorsEnabled)
            return;

        try
        {
            var computer = new Computer
            {
                IsCpuEnabled = true,
                IsGpuEnabled = true,
                IsMotherboardEnabled = true,
                IsStorageEnabled = true
            };
            computer.Open();
            _computer = computer;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[HardwareMonitorProvider] LHM Open failed: {ex.Message}");
            _computer = null;
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed)
                return;
            _disposed = true;
            try
            {
                _computer?.Close();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[HardwareMonitorProvider] Close failed: {ex.Message}");
            }
            _computer = null;
            _lastUpdateTicks.Clear();
        }
    }
}
