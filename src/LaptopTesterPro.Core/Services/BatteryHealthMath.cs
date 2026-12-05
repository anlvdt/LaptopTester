namespace LaptopTesterPro.Core.Services;

/// <summary>Shared battery health math — never invents 100% when capacity is missing.</summary>
internal static class BatteryHealthMath
{
    /// <summary>
    /// Returns health percent, or -1 when design/full capacity cannot be trusted.
    /// </summary>
    public static double ComputePercent(int designCapacity, int fullChargeCapacity)
    {
        if (designCapacity <= 0 || fullChargeCapacity <= 0)
            return -1;
        return Math.Round((double)fullChargeCapacity / designCapacity * 100, 1);
    }

    /// <summary>
    /// Win32 <c>SYSTEM_POWER_STATUS.BatteryLifePercent</c> is 0–100;
    /// value <c>255</c> (and any out-of-range) means unknown — never treat as 255%.
    /// </summary>
    public static int SanitizeChargePercent(int rawPercent)
        => rawPercent is >= 0 and <= 100 ? rawPercent : -1;

    /// <summary>True when charge percent is a usable 0–100 reading.</summary>
    public static bool IsKnownChargePercent(int chargePercent)
        => chargePercent is >= 0 and <= 100;
}
