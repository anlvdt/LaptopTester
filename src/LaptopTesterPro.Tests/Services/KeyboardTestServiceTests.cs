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
}
