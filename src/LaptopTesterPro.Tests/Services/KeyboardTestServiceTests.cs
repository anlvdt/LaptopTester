using FluentAssertions;
using LaptopTesterPro.Core.Services;
using System.Reflection;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class KeyboardTestServiceTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new KeyboardTestService();
        sut.Should().NotBeNull();
    }

    [Fact]
    public void Baseline_matches_primary_keyboard_layout_before_test_starts()
    {
        using var sut = new KeyboardTestService();

        var report = sut.GetCurrentReport();

        report.TotalKeys.Should().Be(77);
        report.Results.Should().HaveCount(86);
        report.Results.Should().Contain(r => r.KeyName == "LeftCtrl");
        report.Results.Should().Contain(r => r.KeyName == "OemQuestion");
        report.Results.Should().NotContain(r => r.KeyName.StartsWith("NumPad"));
    }

    [Fact]
    public void Optional_compact_laptop_keys_remain_testable_but_do_not_block_coverage()
    {
        using var sut = new KeyboardTestService();
        _ = sut.GetCurrentReport();

        sut.RecordKeyPress(0x13); // Pause
        sut.RecordKeyRelease(0x13);

        var report = sut.GetCurrentReport();
        report.TestedKeys.Should().Be(0);
        report.Results.Single(r => r.KeyName == "Pause").Status
            .Should().Be(LaptopTesterPro.Core.Models.KeyStatus.Working);
    }

    [Fact]
    public void Optional_compact_laptop_key_failure_does_not_fail_required_coverage()
    {
        using var sut = new KeyboardTestService();
        _ = sut.GetCurrentReport();

        sut.RecordKeyPress(0x2C); // PrintScreen
        var downTicks = (Dictionary<int, long>)typeof(KeyboardTestService)
            .GetField("_keyDownTick", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(sut)!;
        downTicks[0x2C] = Environment.TickCount64 - 6000;

        var report = sut.GetCurrentReport();

        report.Results.Single(r => r.KeyName == "PrintScreen").Status
            .Should().Be(LaptopTesterPro.Core.Models.KeyStatus.Stuck);
        report.FailedKeys.Should().Be(0);
    }

    [Fact]
    public void Left_and_right_modifiers_are_counted_independently()
    {
        using var sut = new KeyboardTestService();
        _ = sut.GetCurrentReport();

        sut.RecordKeyPress(0xA2);
        sut.RecordKeyPress(0xA3);

        var report = sut.GetCurrentReport();
        report.TestedKeys.Should().Be(2);
        report.Results.Single(r => r.KeyName == "LeftCtrl").Status
            .Should().Be(LaptopTesterPro.Core.Models.KeyStatus.Working);
        report.Results.Single(r => r.KeyName == "RightCtrl").Status
            .Should().Be(LaptopTesterPro.Core.Models.KeyStatus.Working);
    }

    [Fact]
    public void Stuck_keys_emit_KeyTested_once_and_do_not_loop_when_subscriber_queries_report()
    {
        using var sut = new KeyboardTestService();
        _ = sut.GetCurrentReport();

        sut.RecordKeyPress(0x41); // A
        sut.RecordKeyPress(0x42); // B

        var downTicks = (Dictionary<int, long>)typeof(KeyboardTestService)
            .GetField("_keyDownTick", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(sut)!;
        downTicks[0x41] = Environment.TickCount64 - 6000;
        downTicks[0x42] = Environment.TickCount64 - 6000;

        int stuckEvents = 0;
        sut.KeyTested += (_, result) =>
        {
            if (result.Status == LaptopTesterPro.Core.Models.KeyStatus.Stuck)
            {
                stuckEvents++;
                if (stuckEvents > 10)
                {
                    throw new InvalidOperationException("Infinite KeyTested -> GetCurrentReport loop detected.");
                }
                _ = sut.GetCurrentReport();
            }
        };

        var report1 = sut.GetCurrentReport();
        var report2 = sut.GetCurrentReport();
        sut.StopMonitoring();

        stuckEvents.Should().Be(2);
        report1.Results.Single(r => r.KeyName == "A").Status
            .Should().Be(LaptopTesterPro.Core.Models.KeyStatus.Stuck);
        report1.Results.Single(r => r.KeyName == "B").Status
            .Should().Be(LaptopTesterPro.Core.Models.KeyStatus.Stuck);
        report2.FailedKeys.Should().Be(2);
    }

    [Fact]
    public void StopMonitoring_clears_held_keys_so_keys_held_briefly_before_exit_are_not_marked_stuck_later()
    {
        using var sut = new KeyboardTestService();
        _ = sut.GetCurrentReport();

        sut.RecordKeyPress(0x41); // A
        sut.StopMonitoring();

        var heldKeys = (HashSet<int>)typeof(KeyboardTestService)
            .GetField("_currentlyHeldKeys", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(sut)!;
        heldKeys.Should().BeEmpty();

        var report = sut.GetCurrentReport();
        report.Results.Single(r => r.KeyName == "A").Status
            .Should().Be(LaptopTesterPro.Core.Models.KeyStatus.Working);
        report.FailedKeys.Should().Be(0);
    }

    [Fact]
    public async Task StartTestAsync_OverlappingSessionCancellation_DoesNotStopNewerSession()
    {
        using var sut = new KeyboardTestService();
        using var cts1 = new CancellationTokenSource();
        using var cts2 = new CancellationTokenSource();

        var run1 = sut.StartTestAsync(cts1.Token);
        await Task.Delay(30);

        // Start a second session before cancelling run1 (simulating fast reset)
        var run2 = sut.StartTestAsync(cts2.Token);
        await Task.Delay(30);

        cts1.Cancel();
        await run1;

        // Run2 must still be running (EndTime == null) until cts2 is cancelled
        var midReport = sut.GetCurrentReport();
        midReport.EndTime.Should().BeNull();

        cts2.Cancel();
        var finalReport = await run2;
        finalReport.EndTime.Should().NotBeNull();
    }
}
