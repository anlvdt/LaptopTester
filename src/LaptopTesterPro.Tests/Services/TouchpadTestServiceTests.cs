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
}
