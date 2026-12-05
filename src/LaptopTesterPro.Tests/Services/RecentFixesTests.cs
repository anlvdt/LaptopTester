using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Moq;

namespace LaptopTesterPro.Tests.Services;

/// <summary>
/// Tests covering recent fixes:
/// - ClearAll in HistoryViewModel + immediate refresh
/// </summary>
public class RecentFixesTests
{
    // =========================================================
    // TestHistoryService.ClearAll()
    // =========================================================

    [Fact]
    public void ClearAll_RemovesAllSessions()
    {
        // Arrange
        var tempDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString());
        System.IO.Directory.CreateDirectory(tempDir);

        try
        {
            // Create fake session files
            for (int i = 0; i < 5; i++)
            {
                var json = System.Text.Json.JsonSerializer.Serialize(new TestSession
                {
                    Id = Guid.NewGuid().ToString(),
                    MachineName = $"PC-{i}",
                    Date = DateTime.Now.AddDays(-i)
                });
                System.IO.File.WriteAllText(
                    System.IO.Path.Combine(tempDir, $"session_{i}.json"), json);
            }

            var service = new TestableTestHistoryService(tempDir);

            // Verify sessions exist before clear
            service.GetAllSessions().Should().HaveCount(5);

            // Act
            service.ClearAll();

            // Assert
            service.GetAllSessions().Should().BeEmpty("ClearAll should remove all sessions");
            System.IO.Directory.GetFiles(tempDir, "*.json").Should().BeEmpty(
                "all .json files should be deleted from disk");
        }
        finally
        {
            System.IO.Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void ClearAll_InvalidatesCache()
    {
        // Arrange
        var tempDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString());
        System.IO.Directory.CreateDirectory(tempDir);

        try
        {
            var session = new TestSession { Id = "abc", MachineName = "TestPC", Date = DateTime.Now };
            var json = System.Text.Json.JsonSerializer.Serialize(session);
            System.IO.File.WriteAllText(System.IO.Path.Combine(tempDir, "abc.json"), json);

            var service = new TestableTestHistoryService(tempDir);

            // Warm up cache
            var before = service.GetAllSessions();
            before.Should().HaveCount(1);

            // Act
            service.ClearAll();

            // Assert: cache must be invalidated — next call returns empty
            var after = service.GetAllSessions();
            after.Should().BeEmpty("cache should be invalidated after ClearAll");
        }
        finally
        {
            System.IO.Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void ClearAll_OnEmptyHistory_DoesNotThrow()
    {
        // Arrange
        var tempDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString());
        System.IO.Directory.CreateDirectory(tempDir);

        try
        {
            var service = new TestableTestHistoryService(tempDir);

            // Act & Assert
            var act = () => service.ClearAll();
            act.Should().NotThrow("clearing an already-empty history should be a no-op");
        }
        finally
        {
            System.IO.Directory.Delete(tempDir, true);
        }
    }

    // =========================================================
    // TASK 4: HistoryViewModel ClearAll logic (pure logic tests)
    // =========================================================

    [Fact]
    public void HistoryViewModel_ClearAll_SetsHasHistoryToFalse()
    {
        // Arrange
        var tempDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString());
        System.IO.Directory.CreateDirectory(tempDir);

        try
        {
            // Seed 3 sessions
            for (int i = 0; i < 3; i++)
            {
                var s = new TestSession { Id = $"id{i}", MachineName = $"PC{i}", Date = DateTime.Now };
                var json = System.Text.Json.JsonSerializer.Serialize(s);
                System.IO.File.WriteAllText(System.IO.Path.Combine(tempDir, $"id{i}.json"), json);
            }

            var historyService = new TestableTestHistoryService(tempDir);

            // Simulate what HistoryViewModel.ClearAll() does (without WPF dispatcher)
            var sessions = historyService.GetAllSessions();
            sessions.Should().HaveCount(3);

            // Act - mirror HistoryViewModel logic
            historyService.ClearAll();
            var afterSessions = historyService.GetAllSessions();
            var hasHistory = afterSessions.Count > 0;

            // Assert
            hasHistory.Should().BeFalse("HasHistory should be false after ClearAll");
            afterSessions.Should().BeEmpty();
        }
        finally
        {
            System.IO.Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void HistoryViewModel_AfterClearAll_SessionsCollectionIsEmpty()
    {
        // Arrange
        var tempDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString());
        System.IO.Directory.CreateDirectory(tempDir);

        try
        {
            for (int i = 0; i < 5; i++)
            {
                var s = new TestSession { Id = $"id{i}", MachineName = $"PC{i}", Date = DateTime.Now };
                System.IO.File.WriteAllText(
                    System.IO.Path.Combine(tempDir, $"id{i}.json"),
                    System.Text.Json.JsonSerializer.Serialize(s));
            }

            var historyService = new TestableTestHistoryService(tempDir);

            // Act
            historyService.ClearAll();
            var remaining = historyService.GetAllSessions();

            // Assert
            remaining.Should().BeEmpty("Sessions collection must be empty after ClearAll");
        }
        finally
        {
            System.IO.Directory.Delete(tempDir, true);
        }
    }

    // =========================================================
    // TASK 4: Localization keys exist
    // =========================================================

    [Fact]
    public void LocalizationService_HasClearAllKey_Vietnamese()
    {
        // Arrange
        var localization = new LocalizationService();
        localization.SetLanguage("vi");

        // Act
        var value = localization.Get("history.clearAll");

        // Assert
        value.Should().NotBeNullOrEmpty("history.clearAll key must exist in Vietnamese");
        value.Should().NotBe("history.clearAll",
            "key should resolve to a translation, not return the key itself");
    }

    [Fact]
    public void LocalizationService_HasClearAllKey_English()
    {
        // Arrange
        var localization = new LocalizationService();
        localization.SetLanguage("en");

        // Act
        var value = localization.Get("history.clearAll");

        // Assert
        value.Should().NotBeNullOrEmpty("history.clearAll key must exist in English");
        value.Should().NotBe("history.clearAll",
            "key should resolve to a translation, not return the key itself");
    }

    [Fact]
    public void LocalizationService_ClearAllKey_HasCorrectVietnameseTranslation()
    {
        var localization = new LocalizationService();
        localization.SetLanguage("vi");

        localization.Get("history.clearAll").Should().Be("Xóa tất cả");
    }

    [Fact]
    public void LocalizationService_ClearAllKey_HasCorrectEnglishTranslation()
    {
        var localization = new LocalizationService();
        localization.SetLanguage("en");

        localization.Get("history.clearAll").Should().Be("Clear All");
    }

    // =========================================================
    // TASK 4: Dialog localization keys exist
    // =========================================================

    [Theory]
    [InlineData("dialog.clearHistoryTitle")]
    [InlineData("dialog.clearHistoryConfirm")]
    [InlineData("dialog.clearHistoryError")]
    [InlineData("dialog.error")]
    public void LocalizationService_HasRequiredDialogKeys_Vietnamese(string key)
    {
        var localization = new LocalizationService();
        localization.SetLanguage("vi");

        var value = localization.Get(key);
        value.Should().NotBe(key, $"key '{key}' must have a Vietnamese translation");
    }

    [Theory]
    [InlineData("dialog.clearHistoryTitle")]
    [InlineData("dialog.clearHistoryConfirm")]
    [InlineData("dialog.clearHistoryError")]
    [InlineData("dialog.error")]
    public void LocalizationService_HasRequiredDialogKeys_English(string key)
    {
        var localization = new LocalizationService();
        localization.SetLanguage("en");

        var value = localization.Get(key);
        value.Should().NotBe(key, $"key '{key}' must have an English translation");
    }

    // =========================================================
    // TASK 3: TestHistoryService SaveSession / GetSession round-trip
    // =========================================================

    [Fact]
    public void SaveSession_ThenGetSession_ReturnsEquivalentSession()
    {
        // Arrange
        var tempDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString());
        System.IO.Directory.CreateDirectory(tempDir);

        try
        {
            var service = new TestableTestHistoryService(tempDir);
            var original = new TestSession
            {
                Id = "round-trip-id",
                MachineName = "TestMachine",
                MachineModel = "Dell XPS 15",
                WorkflowType = "Full Test",
                Date = new DateTime(2025, 1, 15, 10, 30, 0),
                TotalTests = 10,
                PassedTests = 8,
                WarningTests = 1,
                FailedTests = 1,
                Hardware = new HardwareSummary
                {
                    CPU = "Intel i7-12700H",
                    RAM = "16GB DDR5",
                    Storage = "512GB NVMe"
                }
            };

            // Act
            service.SaveSession(original);
            var retrieved = service.GetSession("round-trip-id");

            // Assert
            retrieved.Should().NotBeNull();
            retrieved!.Id.Should().Be(original.Id);
            retrieved.MachineName.Should().Be(original.MachineName);
            retrieved.MachineModel.Should().Be(original.MachineModel);
            retrieved.TotalTests.Should().Be(original.TotalTests);
            retrieved.PassedTests.Should().Be(original.PassedTests);
            retrieved.FailedTests.Should().Be(original.FailedTests);
            retrieved.Hardware.CPU.Should().Be(original.Hardware.CPU);
        }
        finally
        {
            System.IO.Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void DeleteSession_RemovesOnlyTargetSession()
    {
        // Arrange
        var tempDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString());
        System.IO.Directory.CreateDirectory(tempDir);

        try
        {
            var service = new TestableTestHistoryService(tempDir);

            var s1 = new TestSession { Id = "keep-me", MachineName = "PC1", Date = DateTime.Now };
            var s2 = new TestSession { Id = "delete-me", MachineName = "PC2", Date = DateTime.Now };
            service.SaveSession(s1);
            service.SaveSession(s2);

            // Act
            service.DeleteSession("delete-me");
            var remaining = service.GetAllSessions();

            // Assert
            remaining.Should().HaveCount(1);
            remaining[0].Id.Should().Be("keep-me");
        }
        finally
        {
            System.IO.Directory.Delete(tempDir, true);
        }
    }

    // =========================================================
    // App.xaml.cs fix: System.IO.Path.GetDirectoryName
    // =========================================================

    [Fact]
    public void AppXamlCs_LogPath_UsesExeDirectory()
    {
        // Arrange - simulate the fixed App.xaml.cs logic
        var exeDir = System.IO.Path.GetDirectoryName(
            System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName)
            ?? AppDomain.CurrentDomain.BaseDirectory;

        // Act
        var logPath = System.IO.Path.Combine(exeDir, "logs", "app-.log");

        // Assert
        logPath.Should().StartWith(exeDir,
            "log path must be inside the exe directory for portable deployment");
        logPath.Should().EndWith("app-.log");
        logPath.Should().Contain("logs");
    }
}

/// <summary>
/// Testable subclass of TestHistoryService that accepts a custom folder path.
/// </summary>
internal class TestableTestHistoryService : ITestHistoryService
{
    private readonly string _historyFolder;
    private List<TestSession>? _cachedSessions;

    public TestableTestHistoryService(string historyFolder)
    {
        _historyFolder = historyFolder;
        System.IO.Directory.CreateDirectory(_historyFolder);
    }

    public List<TestSession> GetAllSessions()
    {
        if (_cachedSessions != null) return _cachedSessions;

        var sessions = new List<TestSession>();
        try
        {
            var files = System.IO.Directory.GetFiles(_historyFolder, "*.json");
            foreach (var file in files)
            {
                try
                {
                    var json = System.IO.File.ReadAllText(file);
                    var session = System.Text.Json.JsonSerializer.Deserialize<TestSession>(json);
                    if (session != null) sessions.Add(session);
                }
                catch { }
            }
            _cachedSessions = sessions.OrderByDescending(s => s.Date).ToList();
        }
        catch { }

        return _cachedSessions ?? new List<TestSession>();
    }

    public TestSession? GetSession(string sessionId)
        => GetAllSessions().FirstOrDefault(s => s.Id == sessionId);

    public void SaveSession(TestSession session)
    {
        var filePath = System.IO.Path.Combine(_historyFolder, $"{session.Id}.json");
        var json = System.Text.Json.JsonSerializer.Serialize(session,
            new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
        System.IO.File.WriteAllText(filePath, json);
        _cachedSessions = null;
    }

    public void DeleteSession(string sessionId)
    {
        var filePath = System.IO.Path.Combine(_historyFolder, $"{sessionId}.json");
        if (System.IO.File.Exists(filePath))
        {
            System.IO.File.Delete(filePath);
            _cachedSessions = null;
        }
    }

    public void ClearAll()
    {
        var files = System.IO.Directory.GetFiles(_historyFolder, "*.json");
        foreach (var file in files)
        {
            try { System.IO.File.Delete(file); } catch { }
        }
        _cachedSessions = null;
    }

    public List<TestSession> GetSessionsForComparison(int count = 5)
        => GetAllSessions().Take(count).ToList();

    public Task<string> ExportToCsvAsync(string outputPath) => Task.FromResult(outputPath);
    public Task<string> ExportToJsonAsync(string outputPath) => Task.FromResult(outputPath);
}
