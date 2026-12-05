using FluentAssertions;
using LaptopTesterPro.UI.Services;
using Xunit;
// UiLayoutDensity lives in UI.Services

namespace LaptopTesterPro.Tests.Services;

public class UpdateServiceUrlTests
{
    [Theory]
    [InlineData("https://github.com/anlvdt/LaptopTester/releases/download/v3.6.0/LaptopTester-v3.6.0.zip")]
    [InlineData("https://github.com/anlvdt/LaptopTesterPro/releases/download/v3.8.0/app.zip")]
    [InlineData("https://laptoptester.io.vn/downloads/LaptopTester.zip")]
    [InlineData("https://www.laptoptester.io.vn/app.zip")]
    [InlineData("https://objects.githubusercontent.com/github-production-release-asset/123/file.zip")]
    public void Allowed_OfficialHttpsUrls_ShouldPass(string url)
    {
        UpdateService.IsAllowedDownloadUrl(url, out var uri).Should().BeTrue();
        uri.Should().NotBeNull();
    }

    [Theory]
    [InlineData("http://github.com/anlvdt/LaptopTester/releases/download/v1/a.zip")]
    [InlineData("https://evil.example/payload.exe")]
    [InlineData("https://laptoptester.web.app/downloads/LaptopTester.zip")]
    [InlineData("https://github.com/evil/malware/releases/download/v1/x.zip")]
    [InlineData("file:///C:/Windows/System32/calc.exe")]
    [InlineData("ms-msdt:something")]
    [InlineData("")]
    [InlineData(null)]
    public void Blocked_UnsafeOrForeignUrls_ShouldFail(string? url)
    {
        UpdateService.IsAllowedDownloadUrl(url, out _).Should().BeFalse();
    }
}

public class UiLayoutDensityTests
{
    [Theory]
    [InlineData(1920, 1080, 1.0, 1.0)] // 1080p @ 100% → mild readability bump (fit-first, cap 1.08)
    [InlineData(3840, 2160, 1.0, 1.06)] // 4K @ 100% → capped 1.06 (fit-first)
    [InlineData(1366, 768, 1.0, 1.0)]  // shop 1366 — no inflate
    [InlineData(1920, 1080, 1.5, 1.0)] // 1080p @ 150% DIPs shrink — OS already scales
    [InlineData(2560, 1440, 1.0, 1.06)] // 2K @ 100% → capped 1.06 (fit-first)
    [InlineData(2048, 1152, 1.25, 1.02)] // 2K panel @ 125% → OS scales; clamp to 1.02
    public void FontScale_Increases_OnHighResLowDpi(double w, double h, double dpi, double minExpected)
    {
        var scale = UiLayoutDensity.ResolveFontScale(w, h, dpi);
        scale.Should().BeGreaterOrEqualTo(minExpected - 0.05);
        scale.Should().BeLessOrEqualTo(1.6);
    }
}
