using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class DisplayTestServiceTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new DisplayTestService();
        sut.Should().NotBeNull();
    }

    [Theory]
    [InlineData(0x0, false)]
    [InlineData(0x1, true)]
    [InlineData(0x8, false)]
    [InlineData(0x9, true)]
    [InlineData(0x10, false)]
    public void IsActiveMonitorState_UsesTheWin32ActiveFlag(int stateFlags, bool expected)
    {
        DisplayTestService.IsActiveMonitorState(stateFlags).Should().Be(expected);
    }

    [Theory]
    [InlineData(@"DISPLAY\BOE0876\4&1234&0&UID4353", @"BOE0876\4&1234&0&UID4353")]
    [InlineData(@"MONITOR\BOE0876\4&1234&0&UID4353", @"BOE0876\4&1234&0&UID4353")]
    [InlineData(@"\\?\DISPLAY#BOE0876#4&1234&0&UID4353#{E6F07B5F-EE97-4A90-B076-33F57BF4EAA7}", @"BOE0876\4&1234&0&UID4353")]
    public void NormalizeDeviceInstance_MapsRegistryAndInterfacePathsToTheSameIdentity(string input, string expected)
    {
        DisplayTestService.NormalizeDeviceInstance(input).Should().Be(expected);
    }

    [Fact]
    public void ApplyEdidOverrides_ReplacesOnlyDeclaredBlocks()
    {
        var raw = Enumerable.Repeat((byte)0x11, 256).ToArray();
        var overrideBlock = Enumerable.Repeat((byte)0x22, 128).ToArray();

        var result = DisplayTestService.ApplyEdidOverrides(
            raw,
            new Dictionary<int, byte[]> { [0] = overrideBlock },
            out var applied);

        applied.Should().BeTrue();
        result.Should().NotBeNull();
        result![..128].Should().OnlyContain(value => value == 0x22);
        result[128..].Should().OnlyContain(value => value == 0x11);
    }

    [Fact]
    public void ApplyEdidOverrides_IgnoresMalformedBlocks()
    {
        var raw = Enumerable.Repeat((byte)0x11, 128).ToArray();

        var result = DisplayTestService.ApplyEdidOverrides(
            raw,
            new Dictionary<int, byte[]> { [0] = new byte[64] },
            out var applied);

        applied.Should().BeFalse();
        result.Should().Equal(raw);
    }
}
