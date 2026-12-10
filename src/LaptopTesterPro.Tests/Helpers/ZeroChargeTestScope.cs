using LaptopTesterPro.Core.Services;

namespace LaptopTesterPro.Tests.Helpers;

/// <summary>
/// Scopes <see cref="ZeroChargeConfirmation.Current"/> to a private tracker for the current
/// async flow, so parallel tests never share the process-wide 0%-on-AC observation.
/// </summary>
internal static class ZeroChargeTestScope
{
    /// <summary>A battery already observed stuck at 0% on AC for the full confirmation window.</summary>
    public static IDisposable Confirmed()
    {
        long nowMs = 0;
        var tracker = new ZeroChargeConfirmation(() => nowMs);
        tracker.Observe(chargePercent: 0, isOnAcPower: true, isAcceptingCharge: false);
        nowMs += (long)tracker.Window.TotalMilliseconds;
        return ZeroChargeConfirmation.UseScoped(tracker);
    }

    /// <summary>No prior observation: a 0%-on-AC reading is pending, not abnormal.</summary>
    public static IDisposable Fresh() =>
        ZeroChargeConfirmation.UseScoped(new ZeroChargeConfirmation(() => 0));
}
