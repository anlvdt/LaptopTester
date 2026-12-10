using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

/// <summary>P1-02: a single 0%-on-AC sample must not mark a healthy flat battery as faulty.</summary>
public class ZeroChargeConfirmationTests
{
    private long _nowMs;
    private ZeroChargeConfirmation NewTracker() => new(() => _nowMs, TimeSpan.FromMinutes(2));

    [Fact]
    public void FirstZeroOnAcSample_IsPendingNotConfirmed()
    {
        var t = NewTracker();
        t.Observe(0, isOnAcPower: true, isAcceptingCharge: false);
        t.IsConfirmed.Should().BeFalse();
        t.Remaining.Should().Be(TimeSpan.FromMinutes(2));
    }

    [Fact]
    public void ZeroOnAcWithoutChargeCurrent_ConfirmsAfterWindow()
    {
        var t = NewTracker();
        t.Observe(0, true, false);
        _nowMs += 119_000;
        t.Observe(0, true, false);
        t.IsConfirmed.Should().BeFalse();
        _nowMs += 1_000;
        t.IsConfirmed.Should().BeTrue();
        t.Remaining.Should().Be(TimeSpan.Zero);
    }

    [Theory]
    [InlineData(0, true, true)]   // charge current flowing: pack accepts charge (pre-charge / trickle)
    [InlineData(1, true, false)]  // percentage moved
    [InlineData(0, false, false)] // AC removed
    public void AnyHealthySample_ResetsTheObservation(int charge, bool onAc, bool accepting)
    {
        var t = NewTracker();
        t.Observe(0, true, false);
        _nowMs += 90_000;
        t.Observe(charge, onAc, accepting);
        _nowMs += 60_000;
        t.IsConfirmed.Should().BeFalse();
    }

    [Fact]
    public void ScopedTracker_IsIsolatedFromSharedInstance()
    {
        var scoped = NewTracker();
        using (ZeroChargeConfirmation.UseScoped(scoped))
            ZeroChargeConfirmation.Current.Should().BeSameAs(scoped);
        ZeroChargeConfirmation.Current.Should().NotBeSameAs(scoped);
    }
}
