using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class GitHubStarServiceTests
{
    [Fact]
    public async Task StarRepositoryAsync_UsesDirectGhCliWhenAvailable_AndPersistsSettings()
    {
        var settings = new AppSettings();
        var settingsMock = new Mock<ISettingsService>();
        settingsMock.SetupGet(s => s.Settings).Returns(settings);

        string? openedUrl = null;
        var sut = new GitHubStarService(
            settingsMock.Object,
            _ => Task.FromResult(true),
            url => openedUrl = url);

        var res = await sut.StarRepositoryAsync();

        res.Success.Should().BeTrue();
        res.StarredDirectly.Should().BeTrue();
        res.OpenedBrowser.Should().BeFalse();
        res.MessageKey.Should().Be("star.starredDirectly");
        openedUrl.Should().BeNull();
        settings.HasStarredRepo.Should().BeTrue();
        settingsMock.Verify(s => s.SaveDebounced(It.IsAny<int>()), Times.Once);
    }

    [Fact]
    public async Task StarRepositoryAsync_FallsBackToBrowser_WhenGhCliUnavailable()
    {
        var settings = new AppSettings();
        var settingsMock = new Mock<ISettingsService>();
        settingsMock.SetupGet(s => s.Settings).Returns(settings);

        string? openedUrl = null;
        var sut = new GitHubStarService(
            settingsMock.Object,
            _ => Task.FromResult(false),
            url => openedUrl = url);

        var res = await sut.StarRepositoryAsync();

        res.Success.Should().BeTrue();
        res.StarredDirectly.Should().BeFalse();
        res.OpenedBrowser.Should().BeTrue();
        res.MessageKey.Should().Be("star.openedGitHub");
        openedUrl.Should().Be(OfficialSources.GitHubUrl);
        settings.HasStarredRepo.Should().BeFalse("opening the page is not a confirmed star (P3-15)");
    }

    [Fact]
    public async Task StarRepositoryAsync_FailsGracefully_WhenBrowserLaunchThrows()
    {
        var sut = new GitHubStarService(
            settingsService: null,
            _ => Task.FromResult(false),
            _ => throw new InvalidOperationException("No browser"));

        var res = await sut.StarRepositoryAsync();

        res.Success.Should().BeFalse();
        res.MessageKey.Should().Be("star.failed");
    }

    [Fact]
    public void ResolveOnPath_SkipsRelativeEntriesSoCurrentDirectoryIsNeverSearched()
    {
        var dir = Path.Combine(Path.GetTempPath(), "ltp-gh-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "gh.exe"), "");
            var sep = Path.PathSeparator;
            GitHubStarService.ResolveOnPath("gh.exe", $".{sep}relative{sep}{dir}")
                .Should().Be(Path.Combine(dir, "gh.exe"));
            GitHubStarService.ResolveOnPath("gh.exe", $".{sep}relative").Should().BeNull();
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
