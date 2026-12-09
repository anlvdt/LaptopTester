using System.Reflection;
using FluentAssertions;
using LaptopTesterPro.UI.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class VmDetectionServiceTests
{
    private static void ResetVmCache()
    {
        var reset = typeof(VmDetectionService).GetMethod(
            "ResetCacheForTesting", BindingFlags.Static | BindingFlags.NonPublic)!;
        reset.Invoke(null, null);
    }

    [Fact]
    public async Task DetectVmAsync_CachesProbeResultAcrossConcurrentAndSequentialCalls()
    {
        ResetVmCache();
        try
        {
            var probeMethod = typeof(VmDetectionService).GetMethod(
                "DetectVmWithProbeAsync", BindingFlags.Static | BindingFlags.NonPublic)!;

            int probeInvocations = 0;
            Func<(string? Manufacturer, string? Model)> probe = () =>
            {
                Interlocked.Increment(ref probeInvocations);
                Thread.Sleep(25);
                return ("VMware, Inc.", "VMware Virtual Platform");
            };

            var tasks = Enumerable.Range(0, 5)
                .Select(_ => (Task<(bool IsVm, string VmType)>)probeMethod.Invoke(
                    null, new object[] { probe, CancellationToken.None })!)
                .ToArray();

            var results = await Task.WhenAll(tasks);

            probeInvocations.Should().Be(1, "concurrent callers must coalesce onto one background probe");
            results.Should().OnlyContain(r => r.IsVm && r.VmType == "VMware");

            var cached = await VmDetectionService.DetectVmAsync();
            cached.Should().Be((true, "VMware"));
            VmDetectionService.IsVirtualMachine.Should().BeTrue();
            VmDetectionService.VmType.Should().Be("VMware");
        }
        finally
        {
            ResetVmCache();
        }
    }

    [Fact]
    public async Task DetectVmAsync_CachesPhysicalMachineResultWithoutRepeatingProbe()
    {
        ResetVmCache();
        try
        {
            var probeMethod = typeof(VmDetectionService).GetMethod(
                "DetectVmWithProbeAsync", BindingFlags.Static | BindingFlags.NonPublic)!;

            int probeInvocations = 0;
            Func<(string? Manufacturer, string? Model)> probe = () =>
            {
                Interlocked.Increment(ref probeInvocations);
                return ("Microsoft Corporation", "Surface Laptop 5");
            };

            var first = await (Task<(bool IsVm, string VmType)>)probeMethod.Invoke(
                null, new object[] { probe, CancellationToken.None })!;
            var second = await (Task<(bool IsVm, string VmType)>)probeMethod.Invoke(
                null, new object[] { probe, CancellationToken.None })!;

            probeInvocations.Should().Be(1);
            first.Should().Be((false, ""));
            second.Should().Be((false, ""));
        }
        finally
        {
            ResetVmCache();
        }
    }
}
