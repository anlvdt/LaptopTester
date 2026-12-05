using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

public class PhysicalInspectionViewModelTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new PhysicalInspectionViewModel();
        sut.Should().NotBeNull();
        sut.IsThinkPad.Should().BeFalse();
    }

    [Fact]
    public async Task ThinkPad_guidance_is_only_enabled_for_matching_physical_hardware()
    {
        var hardware = new Mock<IHardwareService>();
        hardware.Setup(h => h.GetSystemInfoAsync())
            .ReturnsAsync(new Core.Models.SystemInfo("Lenovo", "ThinkPad T14", "SN", "BIOS", "Windows"));
        var sut = new PhysicalInspectionViewModel(
            new LocalizationService(),
            hardware.Object,
            isVirtualMachineProvider: () => false);

        var method = typeof(PhysicalInspectionViewModel).GetMethod(
            "DetectDeviceFamilyAsync",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        method.Should().NotBeNull();
        await ((Task)method!.Invoke(sut, null)!);

        sut.IsThinkPad.Should().BeTrue();
    }
}
