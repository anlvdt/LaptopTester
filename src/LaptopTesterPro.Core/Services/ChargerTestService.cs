using System.Management;
using System.Runtime.InteropServices;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Power status data from the system
/// </summary>
public record ChargerPowerStatus(
    bool HasBattery,
    bool IsCharging,
    int BatteryPercent,
    double WattageW,
    double VoltageV
);

/// <summary>
/// Adapter assessment result
/// </summary>
public record ChargerAssessment(
    string AssessmentKey,      // Localization key
    string AssessmentColor,    // "Success", "Warning", or "Error"
    double AvgWattage,
    double MaxWattage,
    bool IsUnstable
);

/// <summary>
/// Service for charger/power testing — extracts WMI and P/Invoke logic
/// from ChargerTestView code-behind to follow MVVM pattern.
/// </summary>
public interface IChargerTestService
{
    /// <summary>
    /// Get current system power status (charging state, battery %, etc.)
    /// </summary>
    ChargerPowerStatus GetPowerStatus();
    
    /// <summary>
    /// Get charging power (wattage and voltage) from WMI
    /// </summary>
    (double Wattage, double Voltage) GetChargingPower();
    
    /// <summary>
    /// Get battery full charge capacity in Wh
    /// </summary>
    double GetBatteryCapacityWh();
    
    /// <summary>
    /// Estimate wattage from battery percentage change over time
    /// </summary>
    double EstimateWattageFromPercentChange(int currentPercent, double batteryCapacityWh,
        ref int lastBatteryPercent, ref DateTime lastPercentChangeTime, ref double estimatedWattage);
    
    /// <summary>
    /// Assess adapter quality based on wattage readings
    /// </summary>
    ChargerAssessment AssessAdapter(List<double> wattageReadings);

    /// <summary>
    /// Assess adapter quality taking battery charge percentage (tapering >= 80%) into account.
    /// </summary>
    ChargerAssessment AssessAdapter(List<double> wattageReadings, int? batteryPercent) =>
        AssessAdapter(wattageReadings);
}

public class ChargerTestService : IChargerTestService
{
    private volatile int _lastBatteryPercent = -1;
    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public uint BatteryLifeTime;
        public uint BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS status);

    public ChargerPowerStatus GetPowerStatus()
    {
        try
        {
            if (!GetSystemPowerStatus(out var status))
                return new ChargerPowerStatus(false, false, 0, 0, 0);

            // BatteryFlag 128 = no system battery; 255 = unknown. VMware commonly
            // reports AC connected together with flag 128, which must not be
            // interpreted as a laptop actively charging.
            var hasBattery = status.BatteryFlag is not 128 and not 255;
            var isCharging = hasBattery && status.ACLineStatus == 1;
            // 255 = unknown (Win32); never surface as 255%
            var sanitizedPercent = hasBattery
                ? BatteryHealthMath.SanitizeChargePercent(status.BatteryLifePercent)
                : -1;
            if (sanitizedPercent >= 0)
                _lastBatteryPercent = sanitizedPercent;
            var batteryPercent = sanitizedPercent >= 0 ? sanitizedPercent : 0;

            var (wattage, voltage) = hasBattery ? GetChargingPower() : (0d, 0d);

            return new ChargerPowerStatus(hasBattery, isCharging, batteryPercent, wattage, voltage);
        }
        catch
        {
            return new ChargerPowerStatus(false, false, 0, 0, 0);
        }
    }

    public double GetBatteryCapacityWh()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(@"root\wmi", "SELECT * FROM BatteryFullChargedCapacity");
            using var results = searcher.Get();
            foreach (ManagementObject obj in results)
            {
                using (obj)
                {
                    var fullCapacity = Convert.ToDouble(obj["FullChargedCapacity"] ?? 0);
                    if (fullCapacity > 0)
                        return fullCapacity / 1000.0; // mWh to Wh
                }
            }
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[ChargerTestService] BatteryFullChargedCapacity WMI failed: {ex.Message}"); }

        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT * FROM Win32_Battery");
            using var results = searcher.Get();
            foreach (ManagementObject obj in results)
            {
                using (obj)
                {
                    var designCapacity = Convert.ToDouble(obj["DesignCapacity"] ?? 0);
                    if (designCapacity > 0)
                        return designCapacity / 1000.0;
                }
            }
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[ChargerTestService] Win32_Battery capacity WMI failed: {ex.Message}"); }

        // Unknown is not a typical 50 Wh battery. Returning zero disables the
        // percentage-based estimate instead of fabricating adapter wattage.
        return 0;
    }

    public (double Wattage, double Voltage) GetChargingPower()
    {
        double wattage = 0, voltage = 0;

        try
        {
            using var searcher = new ManagementObjectSearcher(@"root\wmi", "SELECT * FROM BatteryStatus");
            using var results = searcher.Get();
            foreach (ManagementObject obj in results)
            {
                using (obj)
                {
                    var chargeRate = Convert.ToDouble(obj["ChargeRate"] ?? 0);
                    voltage = Convert.ToDouble(obj["Voltage"] ?? 0) / 1000.0; // mV to V

                    if (chargeRate > 0)
                    {
                        wattage = chargeRate / 1000.0; // mW to W
                    }
                    else
                    {
                        var dischargeRate = Convert.ToDouble(obj["DischargeRate"] ?? 0);
                        if (dischargeRate < 0)
                            wattage = Math.Abs(dischargeRate) / 1000.0;
                    }
                }
            }
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[ChargerTestService] BatteryStatus WMI failed: {ex.Message}"); }

        // Fallback: Get voltage from Win32_Battery
        if (voltage == 0)
        {
            try
            {
                using var searcher = new ManagementObjectSearcher("SELECT * FROM Win32_Battery");
                using var results = searcher.Get();
                foreach (ManagementObject obj in results)
                {
                    using (obj)
                    {
                        var designVoltage = Convert.ToDouble(obj["DesignVoltage"] ?? 0) / 1000.0;
                        if (designVoltage > 0)
                            voltage = designVoltage;
                    }
                }
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[ChargerTestService] DesignVoltage WMI failed: {ex.Message}"); }
        }

        // Method 4: Estimate from charge time if available
        if (wattage == 0)
        {
            try
            {
                GetSystemPowerStatus(out var status);
                if (status.ACLineStatus == 1)
                {
                    using var searcher = new ManagementObjectSearcher("SELECT * FROM Win32_Battery");
                    using var results = searcher.Get();
                    foreach (ManagementObject obj in results)
                    {
                        using (obj)
                        {
                            var estimatedChargeRemaining = Convert.ToInt32(obj["EstimatedChargeRemaining"] ?? 0);
                            var timeToFullCharge = Convert.ToUInt32(obj["TimeToFullCharge"] ?? 0);
                            var designCapacity = Convert.ToDouble(obj["DesignCapacity"] ?? 0);

                            if (timeToFullCharge > 0 && timeToFullCharge < 65535 && designCapacity > 0)
                            {
                                var remainingPercent = 100 - estimatedChargeRemaining;
                                var remainingCapacity = designCapacity * remainingPercent / 100.0;
                                wattage = (remainingCapacity / timeToFullCharge) * 60 / 1000.0;
                            }
                        }
                    }
                }
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[ChargerTestService] Charge-time estimate WMI failed: {ex.Message}"); }
        }

        return (wattage, voltage);
    }

    public double EstimateWattageFromPercentChange(int currentPercent, double batteryCapacityWh,
        ref int lastBatteryPercent, ref DateTime lastPercentChangeTime, ref double estimatedWattage)
    {
        if (lastBatteryPercent < 0)
        {
            lastBatteryPercent = currentPercent;
            lastPercentChangeTime = DateTime.Now;
            return 0;
        }

        if (currentPercent != lastBatteryPercent)
        {
            var percentChange = currentPercent - lastBatteryPercent;
            var timeElapsed = (DateTime.Now - lastPercentChangeTime).TotalHours;

            if (timeElapsed > 0 && percentChange > 0)
            {
                estimatedWattage = (batteryCapacityWh * percentChange / 100.0) / timeElapsed;
            }

            lastBatteryPercent = currentPercent;
            lastPercentChangeTime = DateTime.Now;
        }

        return estimatedWattage;
    }

    public ChargerAssessment AssessAdapter(List<double> wattageReadings)
    {
        int? cachedPercent = _lastBatteryPercent >= 0 ? _lastBatteryPercent : null;
        return AssessAdapter(wattageReadings, cachedPercent);
    }

    public ChargerAssessment AssessAdapter(List<double> wattageReadings, int? batteryPercent)
    {
        if (wattageReadings == null || wattageReadings.Count < 5)
        {
            return new ChargerAssessment("charger.needData", "Muted", 0, 0, false);
        }

        var avgWattage = wattageReadings.Average();
        var maxWattage = wattageReadings.Max();
        bool isTapering = batteryPercent is >= 80;

        string assessmentKey;
        string color;

        if (maxWattage >= 100)
        {
            assessmentKey = "charger.adapterHigh";
            color = "Success";
        }
        else if (maxWattage >= 65)
        {
            assessmentKey = "charger.adapterStandard";
            color = "Success";
        }
        else if (maxWattage >= 45)
        {
            assessmentKey = "charger.adapterLow";
            color = "Warning";
        }
        else if (maxWattage >= 20)
        {
            assessmentKey = isTapering ? "charger.adapterLow" : "charger.adapterVeryLow";
            color = "Warning";
        }
        else if (isTapering)
        {
            // Charge tapering >= 80% naturally reduces draw below 20W — avoid false Error
            assessmentKey = "charger.adapterVeryLow";
            color = "Warning";
        }
        else
        {
            assessmentKey = "charger.adapterTooLow";
            color = "Error";
        }

        // Check for inconsistent readings (sign of fake adapter)
        // Filter out near-zero readings from charge tapering (battery near 100%)
        var isUnstable = false;
        var significantReadings = wattageReadings.Where(w => w > 2.0).ToList();
        if (significantReadings.Count > 15)
        {
            var sigAvg = significantReadings.Average();
            var stdDev = CalculateStdDev(significantReadings);
            // CV > 0.5 = genuinely unstable (not just normal BMS fluctuation)
            if (sigAvg > 0 && stdDev > sigAvg * 0.5)
            {
                isUnstable = true;
                // Never downgrade an existing Error to Warning
                if (color != "Error")
                    color = "Warning";
            }
        }

        return new ChargerAssessment(assessmentKey, color, avgWattage, maxWattage, isUnstable);
    }

    private static double CalculateStdDev(List<double> values)
    {
        if (values.Count < 2) return 0;
        var avg = values.Average();
        var sumSquares = values.Sum(v => Math.Pow(v - avg, 2));
        return Math.Sqrt(sumSquares / (values.Count - 1));
    }
}
