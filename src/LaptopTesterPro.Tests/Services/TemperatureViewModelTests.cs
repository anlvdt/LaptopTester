using System.Collections.Specialized;
using System.Reflection;
using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using LibreHardwareMonitor.Hardware;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class TemperatureViewModelTests
{
    [Fact]
    public void NativeSystemUsage_GetSystemTimesAndGlobalMemoryStatusEx_ReturnBoundedValues()
    {
        var tempMock = new Mock<ITemperatureService>();
        using var sut = new TemperatureViewModel(tempMock.Object);

        var sampleMethod = typeof(TemperatureViewModel).GetMethod(
            "SampleSystemUsage", BindingFlags.Instance | BindingFlags.NonPublic)!;

        // First sample primes/updates baseline; wait briefly then take second sample for delta
        _ = sampleMethod.Invoke(sut, null);
        Thread.Sleep(30);
        var result = ((double CpuPercent, double TotalGb, double UsedGb, double RamPercent))
            sampleMethod.Invoke(sut, null)!;

        result.CpuPercent.Should().BeInRange(0.0, 100.0);
        result.RamPercent.Should().BeInRange(0.0, 100.0);

        if (OperatingSystem.IsWindows())
        {
            result.TotalGb.Should().BeGreaterThan(0.0);
            result.UsedGb.Should().BeGreaterThanOrEqualTo(0.0);
            result.UsedGb.Should().BeLessOrEqualTo(result.TotalGb);
        }
    }

    [Theory]
    [InlineData(100ul, 200ul, 100ul, 150ul, 300ul, 200ul, 75.0)] // total=200, idle=50 => 75%
    [InlineData(100ul, 200ul, 100ul, 200ul, 300ul, 100ul, 0.0)]  // total=100, idle=100 => 0%
    [InlineData(100ul, 200ul, 100ul, 100ul, 250ul, 150ul, 100.0)] // total=100, idle=0 => 100%
    [InlineData(200ul, 200ul, 100ul, 100ul, 200ul, 100ul, 0.0)]  // counter went backwards => 0%
    public void ComputeCpuPercent_CalculatesBoundedPercentageFromFileTimeDeltas(
        ulong prevIdle, ulong prevKernel, ulong prevUser,
        ulong curIdle, ulong curKernel, ulong curUser,
        double expected)
    {
        var method = typeof(TemperatureViewModel).GetMethod(
            "ComputeCpuPercent", BindingFlags.Static | BindingFlags.NonPublic)!;

        var actual = (double)method.Invoke(null, new object[]
        {
            prevIdle, prevKernel, prevUser, curIdle, curKernel, curUser
        })!;

        actual.Should().BeApproximately(expected, 0.01);
    }

    [Fact]
    public async Task Readings_DiffUpdateInPlace_PreservesItemIdentityWithoutReset()
    {
        var callCount = 0;
        var tempMock = new Mock<ITemperatureService>();
        tempMock.Setup(t => t.GetTemperaturesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                callCount++;
                return callCount == 1
                    ? new Dictionary<string, float>
                    {
                        ["CPU Package"] = 52.0f,
                        ["SSD: NVMe0"] = 39.0f
                    }
                    : new Dictionary<string, float>
                    {
                        ["CPU Package"] = 78.5f,
                        ["GPU: RTX 4060"] = 66.0f
                    };
            });
        tempMock.Setup(t => t.GetFanSpeedsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<string, float>());

        var locMock = new Mock<ILocalizationService>();
        locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

        using var sut = new TemperatureViewModel(tempMock.Object, locMock.Object);

        await sut.RefreshOnceCommand.ExecuteAsync(null);

        sut.Readings.Should().HaveCount(3); // CPU Package, SSD: NVMe0, synthetic Intel iGPU
        var cpuItemBefore = sut.Readings.Single(r => r.Name == "CPU Package");
        cpuItemBefore.Value.Should().BeApproximately(52.0f, 0.01f);
        cpuItemBefore.Status.Should().Be("Warm");

        var resetEvents = 0;
        sut.Readings.CollectionChanged += (_, args) =>
        {
            if (args.Action == NotifyCollectionChangedAction.Reset)
                resetEvents++;
        };

        await sut.RefreshOnceCommand.ExecuteAsync(null);

        resetEvents.Should().Be(0, "diff-update must not call Readings.Clear()");
        sut.Readings.Should().HaveCount(2);

        var cpuItemAfter = sut.Readings.Single(r => r.Name == "CPU Package");
        cpuItemAfter.Should().BeSameAs(cpuItemBefore, "existing sensor entries must be updated in-place");
        cpuItemAfter.Value.Should().BeApproximately(78.5f, 0.01f);
        cpuItemAfter.Status.Should().Be("Hot");

        sut.Readings.Should().Contain(r => r.Name == "GPU: RTX 4060" && Math.Abs(r.Value - 66.0f) < 0.01f);
        sut.Readings.Should().NotContain(r => r.Name == "SSD: NVMe0");
    }

    [Fact]
    public void HardwareMonitorProvider_UpdateHardware_CoalescesWithinCooldown()
    {
        using var provider = new HardwareMonitorProvider(updateCooldownMs: 250, ignorePolicyForTesting: true);
        var hwMock = new Mock<IHardware>();

        provider.UpdateHardware(hwMock.Object);
        provider.UpdateHardware(hwMock.Object);
        provider.UpdateHardware(hwMock.Object);

        hwMock.Verify(h => h.Update(), Times.Once);

        Thread.Sleep(270);
        provider.UpdateHardware(hwMock.Object);

        hwMock.Verify(h => h.Update(), Times.Exactly(2));
    }

    [Fact]
    public async Task OnTemperatureUpdate_IgpuFallback_PreservesPeakMaxGpuTempWhenCpuCools()
    {
        var callCount = 0;
        var tempMock = new Mock<ITemperatureService>();
        tempMock.Setup(t => t.GetTemperaturesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                callCount++;
                return callCount == 1
                    ? new Dictionary<string, float> { ["CPU Package"] = 90.0f }
                    : new Dictionary<string, float> { ["CPU Package"] = 55.0f };
            });
        tempMock.Setup(t => t.GetFanSpeedsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<string, float>());

        var locMock = new Mock<ILocalizationService>();
        locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

        using var sut = new TemperatureViewModel(tempMock.Object, locMock.Object);

        await sut.RefreshOnceCommand.ExecuteAsync(null);
        sut.MaxCpuTemp.Should().BeApproximately(90.0, 0.01);
        sut.MaxGpuTemp.Should().BeApproximately(90.0, 0.01);

        await sut.RefreshOnceCommand.ExecuteAsync(null);
        sut.MaxCpuTemp.Should().BeApproximately(90.0, 0.01);
        sut.MaxGpuTemp.Should().BeApproximately(90.0, 0.01,
            "iGPU fallback must preserve peak MaxGpuTemp rather than overwriting it downward");
    }
}
