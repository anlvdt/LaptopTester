using System.Reflection;
using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class SettingsServiceTests
{
    private static SettingsService CreateIsolatedService(string settingsFilePath)
    {
        var svc = new SettingsService();
        typeof(SettingsService)
            .GetField("_settingsPath", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(svc, settingsFilePath);
        return svc;
    }

    [Fact]
    public void EffectiveProperties_ResolveDefaultsAndBlankFallbacks()
    {
        var defaults = new AppSettings();
        defaults.EffectiveAiProvider.Should().Be(LlmProviderCatalog.Cloudflare);
        defaults.EffectiveAiModel.Should().BeEmpty();

        var blank = new AppSettings
        {
            AiProvider = "",
            CloudflareApiToken = "",
            AiModel = "",
            AiBaseUrl = ""
        };

        blank.EffectiveAiProvider.Should().BeEmpty();
        blank.EffectiveAiModel.Should().BeEmpty();

        var copy = blank.CreateDiskCopy("enc-token");
        copy.CloudflareApiToken.Should().Be("enc-token");
        copy.Should().NotBeSameAs(blank);
    }

    [Fact]
    public void SaveAndLoad_RoundTripsNonSecretSettingsInIsolatedFile()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "ltp-settings-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var path = Path.Combine(tempDir, "settings.json");
            var writer = CreateIsolatedService(path);
            writer.Settings.Language = "en";
            writer.Settings.Theme = "Light";
            writer.Settings.MaskSensitiveData = true;
            writer.Settings.CloudflareApiToken = ""; // no token -> allowed on non-Windows too
            writer.Save();

            File.Exists(path).Should().BeTrue();

            var reader = CreateIsolatedService(path);
            reader.Load();
            reader.Settings.Language.Should().Be("en");
            reader.Settings.Theme.Should().Be("Light");
            reader.Settings.MaskSensitiveData.Should().BeTrue();
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task ConcurrentLoadAndSave_DoNotThrowUnderContention()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "ltp-settings-race-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var path = Path.Combine(tempDir, "settings.json");
            var sut = CreateIsolatedService(path);
            sut.Settings.CloudflareApiToken = "";
            sut.Save();

            var tasks = Enumerable.Range(0, 16).Select(i => Task.Run(() =>
            {
                if (i % 2 == 0) sut.Save();
                else sut.Load();
            })).ToArray();

            var act = () => Task.WhenAll(tasks);
            await act.Should().NotThrowAsync();
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task SaveDebounced_Flush_AndDispose_UnderConcurrency_LeavesNoInFlightWriteAfterDispose()
    {
        for (int round = 0; round < 5; round++)
        {
            var tempDir = Path.Combine(Path.GetTempPath(), "ltp-settings-dispose-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                var path = Path.Combine(tempDir, "settings.json");
                var sut = CreateIsolatedService(path);
                sut.Settings.CloudflareApiToken = "";
                sut.Settings.Language = "en";

                var workers = Enumerable.Range(0, 12).Select(i => Task.Run(() =>
                {
                    sut.SaveDebounced(delayMs: 10);
                    if (i % 3 == 0) sut.Flush();
                    if (i % 4 == 0) sut.Save();
                })).ToArray();

                await Task.Delay(5);
                var disposeTask = Task.Run(() => sut.Dispose());
                await Task.WhenAll(workers.Append(disposeTask));

                // After Dispose() returns, no timer callback may still be writing;
                // deleting the directory immediately must succeed without IOException/UnauthorizedAccess.
                if (File.Exists(path))
                {
                    var json = File.ReadAllText(path);
                    System.Text.Json.JsonSerializer.Deserialize<AppSettings>(json).Should().NotBeNull();
                }

                Directory.Delete(tempDir, recursive: true);
            }
            catch
            {
                if (Directory.Exists(tempDir))
                    Directory.Delete(tempDir, recursive: true);
                throw;
            }
        }
    }
}
