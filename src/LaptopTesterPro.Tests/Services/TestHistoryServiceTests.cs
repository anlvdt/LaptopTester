using System.Reflection;
using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class TestHistoryServiceTests
{
    private static TestHistoryService CreateIsolatedService(string historyFolder)
    {
        var resolver = new Mock<IAppDataPathResolver>();
        resolver.Setup(r => r.GetHistoryDirectory()).Returns(historyFolder);
        resolver.Setup(r => r.IsReadOnlyMode).Returns(false);
        return new TestHistoryService(usageMetrics: null, pathResolver: resolver.Object);
    }

    [Fact]
    public void SaveLoadDeleteClear_RoundTripsSessionsAndRaisesHistoryChanged()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "ltp-history-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            var sut = CreateIsolatedService(tempDir);
            int events = 0;
            sut.HistoryChanged += (_, _) => events++;

            var older = new TestSession { Id = "sess-1", Date = DateTime.UtcNow.AddHours(-2), MachineModel = "ThinkPad" };
            var newer = new TestSession { Id = "sess-2", Date = DateTime.UtcNow, MachineModel = "XPS" };

            sut.SaveSession(older);
            sut.SaveSession(newer);

            var all = sut.GetAllSessions();
            all.Should().HaveCount(2);
            all[0].Id.Should().Be("sess-2");
            sut.GetSession("sess-1")!.MachineModel.Should().Be("ThinkPad");
            sut.GetSessionsForComparison(1).Should().HaveCount(1);

            sut.DeleteSession("sess-1");
            sut.GetAllSessions().Should().ContainSingle(s => s.Id == "sess-2");

            sut.ClearAllSessions();
            sut.GetAllSessions().Should().BeEmpty();
            events.Should().Be(4);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void GetSession_UsesDirectIdLookup_BeforeScanningAllFiles()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "ltp-history-direct-" + Guid.NewGuid().ToString("N"));
        try
        {
            var sut = CreateIsolatedService(tempDir);
            sut.SaveSession(new TestSession { Id = "direct-123", MachineModel = "Latitude" });

            // Write an unrelated unreadable/corrupt json file; direct lookup should still succeed cleanly
            File.WriteAllText(Path.Combine(tempDir, "other-corrupt.json"), "{ invalid");

            // Fresh instance with empty cache
            var fresh = CreateIsolatedService(tempDir);
            var loaded = fresh.GetSession("direct-123");

            loaded.Should().NotBeNull();
            loaded!.MachineModel.Should().Be("Latitude");
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void ReadOnlyPathResolver_DoesNotThrowOnSaveLoadDeleteClear()
    {
        var resolver = new Mock<IAppDataPathResolver>();
        resolver.Setup(r => r.GetHistoryDirectory()).Returns(string.Empty);
        resolver.Setup(r => r.IsReadOnlyMode).Returns(true);

        var sut = new TestHistoryService(usageMetrics: null, pathResolver: resolver.Object);
        var act = () =>
        {
            sut.SaveSession(new TestSession { Id = "ro-1" });
            sut.GetAllSessions().Should().BeEmpty();
            sut.GetSession("ro-1").Should().BeNull();
            sut.DeleteSession("ro-1");
            sut.ClearAllSessions();
        };

        act.Should().NotThrow();
    }

    [Theory]
    [InlineData("../escape")]
    [InlineData("sub/dir")]
    [InlineData("sub\\dir")]
    [InlineData("C:drive")]
    [InlineData("")]
    public void SaveSession_RejectsUnsafeSessionIdsWithoutWritingOutsideHistoryFolder(string unsafeId)
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "ltp-history-sec-" + Guid.NewGuid().ToString("N"));
        try
        {
            var sut = CreateIsolatedService(tempDir);
            sut.SaveSession(new TestSession { Id = unsafeId });

            Directory.GetFiles(tempDir, "*.json").Should().BeEmpty();
            sut.GetAllSessions().Should().BeEmpty();
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }
}
