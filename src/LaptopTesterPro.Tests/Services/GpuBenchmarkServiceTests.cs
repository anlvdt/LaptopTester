using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class GpuBenchmarkServiceTests
{
    [Fact]
    public void RankAdapter_PrefersDiscreteHardwareOverIntegratedVirtualAndWarp()
    {
        var discrete = GpuBenchmarkService.RankAdapter("NVIDIA GeForce RTX 4060 Laptop GPU", (nuint)(2UL * 1024 * 1024 * 1024), true);
        var integrated = GpuBenchmarkService.RankAdapter("Intel(R) UHD Graphics", 0, true);
        var vm = GpuBenchmarkService.RankAdapter("VMware SVGA 3D", (nuint)(1024UL * 1024 * 1024), true);
        var warp = GpuBenchmarkService.RankAdapter("Microsoft Basic Render Driver", 0, false);

        discrete.Should().BeGreaterThan(integrated);
        integrated.Should().BeGreaterThan(vm);
        vm.Should().BeGreaterThan(warp);
    }

    [Fact]
    public void SelectPrimaryGpu_PrefersDiscreteGpuOverIntegratedOnHybridLaptop()
    {
        var gpus = new List<GpuInfo>
        {
            new("Microsoft Basic Display Adapter", "Microsoft", 0, "10.0"),
            new("Intel(R) Iris(R) Xe Graphics", "Intel", 128L * 1024 * 1024, "31.0"),
            new("NVIDIA GeForce RTX 4060 Laptop GPU", "NVIDIA", 8L * 1024 * 1024 * 1024, "32.0")
        };

        var primary = HardwareService.SelectPrimaryGpu(gpus);

        primary.Should().NotBeNull();
        primary!.Name.Should().Be("NVIDIA GeForce RTX 4060 Laptop GPU");
    }

    [Fact]
    public async Task HardwareService_GetGpuInfoAsync_ResolvesMicrosoftBasicDisplayViaPciIdDatabase()
    {
        var wmi = new Mock<IWmiService>();
        wmi.Setup(w => w.QueryAsync(It.IsAny<string>())).ReturnsAsync(new List<Dictionary<string, object?>>());
        wmi.Setup(w => w.QueryAsync(It.Is<string>(q => q.Contains("Win32_VideoController"))))
            .ReturnsAsync(new List<Dictionary<string, object?>>
            {
                new()
                {
                    ["Name"] = "Microsoft Basic Display Adapter",
                    ["AdapterCompatibility"] = "(Standard display types)",
                    ["AdapterRAM"] = 0L,
                    ["DriverVersion"] = "10.0.22621.1",
                    ["PNPDeviceID"] = @"PCI\VEN_10DE&DEV_28E0&SUBSYS_12341028&REV_A1\4&1234&0&0008"
                }
            });

        var svc = new HardwareService(wmi.Object);
        var gpus = await svc.GetGpuInfoAsync();

        gpus.Should().ContainSingle();
        gpus[0].Name.Should().Contain("NVIDIA");
        gpus[0].Manufacturer.Should().Be("NVIDIA");
    }
}
