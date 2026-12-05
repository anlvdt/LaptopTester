using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class GpuVramResolveTests
{
    private const long Gb = 1024L * 1024 * 1024;

    [Fact]
    public void PreferRegistry_WhenWmiCappedAt4Gb()
    {
        var reg = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase)
        {
            ["NVIDIA GeForce RTX 4060 Laptop GPU"] = 8 * Gb
        };

        var result = HardwareService.ResolveDedicatedVram(
            "NVIDIA GeForce RTX 4060 Laptop GPU",
            wmiAdapterRam: 4 * Gb - 1, // classic WMI ceiling
            reg);

        result.Should().Be(8 * Gb);
    }

    [Fact]
    public void PreferWmi_WhenReasonableAndRegistryMissing()
    {
        var result = HardwareService.ResolveDedicatedVram(
            "Intel(R) UHD Graphics",
            wmiAdapterRam: 1 * Gb,
            new Dictionary<string, long>());

        result.Should().Be(1 * Gb);
    }

    [Fact]
    public void FuzzyMatch_RegistryDesc()
    {
        var reg = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase)
        {
            ["NVIDIA GeForce RTX 4070"] = 8 * Gb
        };

        var result = HardwareService.ResolveDedicatedVram(
            "NVIDIA GeForce RTX 4070 Laptop GPU",
            wmiAdapterRam: 0,
            reg);

        result.Should().Be(8 * Gb);
    }

    [Fact]
    public void ZeroWhenNothingKnown()
    {
        HardwareService.ResolveDedicatedVram("Unknown GPU", 0, new Dictionary<string, long>())
            .Should().Be(0);
    }
}
