using System.Reflection;
using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class TestHistoryServiceTests
{
    private static TestHistoryService CreateIsolatedService(string historyFolder)
    {
        var svc = new TestHistoryService();
        typeof(TestHistoryService)
            .GetField("_historyFolder", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(svc, historyFolder);
        typeof(TestHistoryService)
            .GetField("_cachedSessions", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(svc, null);
        Directory.CreateDirectory(historyFolder);
        return svc;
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
