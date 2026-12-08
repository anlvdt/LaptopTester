using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

using LaptopTesterPro.Core.Models;
using LaptopTesterPro.UI.Services;

namespace LaptopTesterPro.Tests.ViewModels;

public class StorageTestViewModelTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        using var sut = new StorageTestViewModel();
        sut.Should().NotBeNull();
    }

    [Fact]
    public async Task RunSpeedTestAsync_And_StopTest_HandleCancellationAndDispose()
    {
        var tcs = new TaskCompletionSource<StorageSpeedResult>();
        var storageMock = new Mock<IStorageTestService>();
        storageMock.Setup(s => s.GetDrivesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<StorageDriveInfo>
            {
                new("C:", "Samsung SSD", "NVMe", 512L * 1024 * 1024 * 1024, 256L * 1024 * 1024 * 1024, "NTFS")
            });
        storageMock.Setup(s => s.RunSpeedTestAsync("C:", It.IsAny<CancellationToken>()))
            .Returns((string _, CancellationToken ct) =>
            {
                ct.Register(() => tcs.TrySetCanceled(ct));
                return tcs.Task;
            });

        var locMock = new Mock<ILocalizationService>();
        locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

        using var sut = new StorageTestViewModel(storageMock.Object, localization: locMock.Object);
        await sut.RefreshDrivesCommand.ExecuteAsync(null);
        sut.SelectedDrive.Should().NotBeNull();

        var runTask = sut.RunSpeedTestCommand.ExecuteAsync(null);
        sut.IsTesting.Should().BeTrue();

        sut.StopTestCommand.Execute(null);
        await runTask;

        sut.IsTesting.Should().BeFalse();
        sut.StatusMessage.Should().Be("storage.testStopped");

        sut.Dispose();
        sut.Dispose();
    }
}
