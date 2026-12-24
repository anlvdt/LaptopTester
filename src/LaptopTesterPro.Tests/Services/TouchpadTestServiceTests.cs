using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class TouchpadTestServiceTests
{
    [Fact]
    public async Task GetTouchpadInfoAsync_InitializesAndCachesResultWithoutThrowing()
    {
        var sut = new TouchpadTestService();

        var first = await sut.GetTouchpadInfoAsync();
        var second = await sut.GetTouchpadInfoAsync();

        first.Should().NotBeNull();
        second.Should().BeSameAs(first);
        (sut.MaxTouchPoints >= 0).Should().BeTrue();
        sut.IsMultiTouchSupported.Should().Be(sut.MaxTouchPoints > 1);
    }

    [Fact]
    public async Task GetPrecisionSettingsAsync_ReturnsDictionaryWithoutThrowing()
    {
        var sut = new TouchpadTestService();

        var settings = await sut.GetPrecisionSettingsAsync();

        settings.Should().NotBeNull();
        settings.Should().ContainKey("PrecisionTouchpad");
    }

    [Fact]
    public void ClassifyPrecisionTouchpad_RejectsBareHklmKey_AndAcceptsHidPtpUsage()
    {
        TouchpadTestService.ClassifyPrecisionTouchpad(
            name: "HID-compliant touch pad",
            deviceId: @"HID\ELAN1200\4&1234",
            hardwareIds: new[] { @"HID\VID_04F3&PID_304B" },
            hasPtpHidCollection: false,
            hasHklmKeyWithValues: true,
            hasHkcuPrecisionSettings: false).Should().BeFalse();

        TouchpadTestService.ClassifyPrecisionTouchpad(
            name: "HID-compliant touch pad",
            deviceId: @"HID\ELAN1200\4&1234",
            hardwareIds: new[] { @"HID_DEVICE_UP:000D_U:0005" },
            hasPtpHidCollection: false,
            hasHklmKeyWithValues: false,
            hasHkcuPrecisionSettings: false).Should().BeTrue();
    }

    [Fact]
    public async Task GetTouchpadInfoAsync_ForceRefreshTrue_RecomputesWithoutBreakingDefaultCache()
    {
        var sut = new TouchpadTestService();

        var cached1 = await sut.GetTouchpadInfoAsync();
        var cached2 = await sut.GetTouchpadInfoAsync();
        cached2.Should().BeSameAs(cached1);

        var refreshed = await sut.GetTouchpadInfoAsync(forceRefresh: true);
        refreshed.Should().NotBeNull();
        refreshed.Should().NotBeSameAs(cached1);

        var cached3 = await sut.GetTouchpadInfoAsync();
        cached3.Should().BeSameAs(refreshed);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    [InlineData(1L, true)]
    [InlineData(0L, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData("1", true)]
    [InlineData("true", true)]
    [InlineData("0", false)]
    [InlineData(null, false)]
    public void IsRegistryFlagEnabled_HandlesDwordBoolAndStringValues(object? value, bool expected)
    {
        TouchpadTestService.IsRegistryFlagEnabled(value).Should().Be(expected);
    }
}
