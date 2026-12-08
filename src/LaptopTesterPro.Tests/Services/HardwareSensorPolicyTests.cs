using FluentAssertions;
using LaptopTesterPro.Core.Services;

namespace LaptopTesterPro.Tests.Services;

public class HardwareSensorPolicyTests
{
    [Fact]
    public void Release_policy_does_not_enable_the_legacy_kernel_sensor_driver()
    {
        HardwareSensorPolicy.LegacyKernelSensorsEnabled.Should().BeFalse();
    }

    [Fact]
    public void SharedMonitorProvider_RespectsLegacyKernelSensorPolicyWithoutThrowing()
    {
        var executed = HardwareMonitorProvider.Shared.Execute(_ => true, fallback: false);
        executed.Should().Be(HardwareSensorPolicy.LegacyKernelSensorsEnabled);
    }
}
