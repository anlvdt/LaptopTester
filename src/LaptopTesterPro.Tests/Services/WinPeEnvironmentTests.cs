using System.ComponentModel;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Controls;
using LaptopTesterPro.UI.ViewModels;
using LaptopTesterPro.UI.Views;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class WinPeEnvironmentTests
{
    [Fact]
    public void WinPeEnvironment_DetectsMiniNtRegistryKey()
    {
        var probe = new Mock<IWinPeProbe>();
        probe.Setup(p => p.HasMiniNtRegistryKey()).Returns(true);
        probe.Setup(p => p.GetSystemRoot()).Returns(@"C:\Windows");
        probe.Setup(p => p.IsReadOnlyMedia()).Returns(false);
        probe.Setup(p => p.IsIconFontInstalled()).Returns(false);
        probe.Setup(p => p.ProbeCapabilities()).Returns(
            new WinPeCapabilities(HasWmi: true, HasAudio: false, HasShell: false, HasDwm: false, HasNetwork: true));

        var sut = new WinPeEnvironment(probe.Object);

        sut.IsWinPe.Should().BeTrue();
        sut.SystemDrive.Should().Be("C:");
        sut.IsReadOnlyMedia.Should().BeFalse();
        sut.IsIconFontInstalled.Should().BeFalse();
        sut.Capabilities.HasWmi.Should().BeTrue();
        sut.Capabilities.HasAudio.Should().BeFalse();
        sut.Capabilities.HasShell.Should().BeFalse();
        sut.Capabilities.HasDwm.Should().BeFalse();
        sut.Capabilities.HasNetwork.Should().BeTrue();
    }

    [Theory]
    [InlineData(@"X:\Windows")]
    [InlineData(@"x:\windows\System32")]
    [InlineData("X:/Windows")]
    public void WinPeEnvironment_DetectsXDriveSystemRoot_EvenWithoutMiniNtKey(string sysRoot)
    {
        var probe = new Mock<IWinPeProbe>();
        probe.Setup(p => p.HasMiniNtRegistryKey()).Returns(false);
        probe.Setup(p => p.GetSystemRoot()).Returns(sysRoot);
        probe.Setup(p => p.IsReadOnlyMedia()).Returns(true);
        probe.Setup(p => p.IsIconFontInstalled()).Returns(false);

        var sut = new WinPeEnvironment(probe.Object);

        sut.IsWinPe.Should().BeTrue();
        sut.SystemDrive.Should().Be("X:");
        sut.IsReadOnlyMedia.Should().BeTrue();
    }

    [Fact]
    public void WinPeEnvironment_StandardWindows_ReturnsNotWinPe()
    {
        var probe = new Mock<IWinPeProbe>();
        probe.Setup(p => p.HasMiniNtRegistryKey()).Returns(false);
        probe.Setup(p => p.GetSystemRoot()).Returns(@"C:\Windows");
        probe.Setup(p => p.IsReadOnlyMedia()).Returns(false);
        probe.Setup(p => p.IsIconFontInstalled()).Returns(true);
        probe.Setup(p => p.ProbeCapabilities()).Returns(
            new WinPeCapabilities(true, true, true, true, true));

        var sut = new WinPeEnvironment(probe.Object);

        sut.IsWinPe.Should().BeFalse();
        sut.SystemDrive.Should().Be("C:");
        sut.IsIconFontInstalled.Should().BeTrue();
        sut.Capabilities.Should().Be(new WinPeCapabilities(true, true, true, true, true));
    }

    [Fact]
    public void WinPeEnvironment_WhenProbeThrows_FailsSoftWithoutThrowing()
    {
        var probe = new Mock<IWinPeProbe>();
        probe.Setup(p => p.HasMiniNtRegistryKey()).Throws(new UnauthorizedAccessException());
        probe.Setup(p => p.GetSystemRoot()).Throws(new InvalidOperationException());
        probe.Setup(p => p.IsReadOnlyMedia()).Throws(new IOException());
        probe.Setup(p => p.IsIconFontInstalled()).Throws(new Exception());
        probe.Setup(p => p.ProbeCapabilities()).Throws(new Exception());

        var sut = new WinPeEnvironment(probe.Object);

        sut.IsWinPe.Should().BeFalse();
        sut.SystemDrive.Should().Be("C:");
        sut.Capabilities.Should().Be(new WinPeCapabilities(false, false, false, false, false));
    }

    [Fact]
    public async Task StorageTestService_ExcludesRamDiskAndXDriveInWinPe()
    {
        var winPeMock = new Mock<IWinPeEnvironment>();
        winPeMock.Setup(w => w.IsWinPe).Returns(true);
        winPeMock.Setup(w => w.SystemDrive).Returns("X:");

        StorageTestService.ShouldExcludeDrive("C:", DriveType.Ram, winPeMock.Object).Should().BeTrue();
        StorageTestService.ShouldExcludeDrive("X:", DriveType.Fixed, winPeMock.Object).Should().BeTrue();
        StorageTestService.ShouldExcludeDrive("x:\\", DriveType.Fixed, winPeMock.Object).Should().BeTrue();
        StorageTestService.ShouldExcludeDrive("C:", DriveType.Fixed, winPeMock.Object).Should().BeFalse();

        var stdWinMock = new Mock<IWinPeEnvironment>();
        stdWinMock.Setup(w => w.IsWinPe).Returns(false);
        stdWinMock.Setup(w => w.SystemDrive).Returns("C:");
        StorageTestService.ShouldExcludeDrive("X:", DriveType.Fixed, stdWinMock.Object).Should().BeFalse();

        var sut = new StorageTestService(winPeMock.Object);
        var act = () => sut.RunSpeedTestAsync("X:");
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*WinPE*");
    }

    [Fact]
    public void SettingsService_UnprotectToken_PreservesUnreadableDpapiTokenAcrossLoadAndSave()
    {
        const string foreignDpapi = "dpapi:Zm9yZWlnbi1tYWNoaW5lLWtleQ==";

        // Direct UnprotectToken returns raw dpapi:... untouched on failure
        SettingsService.UnprotectToken(foreignDpapi).Should().Be(foreignDpapi);

        var tempDir = Path.Combine(Path.GetTempPath(), "ltp-dpapi-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var settingsPath = Path.Combine(tempDir, "settings.json");
            File.WriteAllText(settingsPath, $$"""
                {
                  "Language": "en",
                  "CloudflareApiToken": "{{foreignDpapi}}"
                }
                """);

            var resolver = new Mock<IAppDataPathResolver>();
            resolver.Setup(r => r.GetSettingsFilePath()).Returns(settingsPath);
            resolver.Setup(r => r.IsReadOnlyMode).Returns(false);

            using var sut = new SettingsService(resolver.Object);

            sut.HasUnreadableDpapiTokens.Should().BeTrue();
            sut.Settings.CloudflareApiToken.Should().BeEmpty();

            // Saving another setting must NOT wipe the unreadable dpapi token on disk
            sut.Settings.Theme = "Light";
            sut.Save();

            var savedJson = File.ReadAllText(settingsPath);
            savedJson.Should().Contain(foreignDpapi);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void SpeakerTestService_ZeroEndpoints_ReturnsIsDefaultFalseAndDeviceNameNone()
    {
        var result = SpeakerTestService.ResolveSpeakerInfoWithProbes(
            coreAudioProbe: () => null,
            wmiProbe: () => null,
            waveOutProbe: () => null);

        result.IsDefault.Should().BeFalse();
        result.DeviceName.Should().Be("None");
        result.SampleRate.Should().Be(0);
        result.Channels.Should().Be(0);
    }

    [Fact]
    public async Task UsageMetricsService_InWinPe_SyncsWhenEnabledAndOnline()
    {
        var winPeMock = new Mock<IWinPeEnvironment>();
        winPeMock.Setup(w => w.IsWinPe).Returns(true);

        var settingsMock = new Mock<ISettingsService>();
        settingsMock.Setup(s => s.Settings).Returns(new AppSettings { EnableAnonymousUsageMetrics = true });

        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                """{"success":true,"metrics":{"totalUsers":582,"totalMachinesTested":91,"totalTests":123}}""",
                Encoding.UTF8,
                "application/json")
        });
        using var httpClient = new HttpClient(handler);

        var sut = new UsageMetricsService(settingsMock.Object, winPe: winPeMock.Object, httpClient: httpClient);
        var result = await sut.SyncAsync("free", new[] { "s1" });

        handler.CallCount.Should().Be(1);
        result.Should().NotBeNull();
        result!.TotalUsers.Should().Be(582);
        result.TotalMachinesTested.Should().Be(91);
        result.TotalTests.Should().Be(123);
    }

    [Fact]
    public async Task UsageMetricsService_InWinPe_SkipsWhenOptedOut()
    {
        var winPeMock = new Mock<IWinPeEnvironment>();
        winPeMock.Setup(w => w.IsWinPe).Returns(true);

        var settingsMock = new Mock<ISettingsService>();
        settingsMock.Setup(s => s.Settings).Returns(new AppSettings { EnableAnonymousUsageMetrics = false });

        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        using var httpClient = new HttpClient(handler);

        var sut = new UsageMetricsService(settingsMock.Object, winPe: winPeMock.Object, httpClient: httpClient);
        var result = await sut.SyncAsync("free", new[] { "s1" });

        result.Should().BeNull();
        sut.TrackTestSession("s1");
        handler.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task UsageMetricsService_InWinPe_ReturnsNullSilentlyWhenOffline()
    {
        var winPeMock = new Mock<IWinPeEnvironment>();
        winPeMock.Setup(w => w.IsWinPe).Returns(true);

        var settingsMock = new Mock<ISettingsService>();
        settingsMock.Setup(s => s.Settings).Returns(new AppSettings { EnableAnonymousUsageMetrics = true });

        var handler = new StubHttpMessageHandler(_ => throw new HttpRequestException("Network is unreachable"));
        using var httpClient = new HttpClient(handler);

        var sut = new UsageMetricsService(settingsMock.Object, winPe: winPeMock.Object, httpClient: httpClient);
        var result = await sut.SyncAsync("free", new[] { "s1" });

        handler.CallCount.Should().Be(1);
        result.Should().BeNull();
    }

    [Theory]
    [InlineData("\uE73E", "✓")]
    [InlineData("\uE7BA", "⚠")]
    [InlineData("\uE711", "✕")]
    [InlineData("\uE768", "▶")]
    [InlineData("\uE71A", "■")]
    [InlineData("\uE713", "⚙")]
    [InlineData("\uE83E", "🔋")]
    [InlineData("\uEDA2", "💾")]
    [InlineData("\uE7F4", "🖥")]
    [InlineData("\uE721", "🔍")]
    [InlineData("\uE83D", "📁")]
    [InlineData("\uE72C", "↻")]
    [InlineData("\uE70D", "▾")]
    [InlineData("\uE76B", "◂")]
    [InlineData("\uE76C", "▸")]
    [InlineData("\uE734", "★")]
    [InlineData("\uE946", "ℹ")]
    [InlineData("\uEF12", "•")] // unknown PUA -> universal bullet, never tofu box
    public void SegoeMdl2Fallback_TranslateGlyph_MapsKnownAndUnknownPuaCodepoints(string input, string expected)
    {
        SegoeMdl2Fallback.TranslateGlyph(input).Should().Be(expected);
    }

    [StaFact]
    public void SegoeMdl2Fallback_ApplyFallbackIfNeeded_TranslatesTextBlockAndSwitchesFont()
    {
        var tb = new TextBlock
        {
            FontFamily = new FontFamily("Segoe MDL2 Assets"),
            Text = "\uE73E"
        };

        var applied = SegoeMdl2Fallback.ApplyFallbackIfNeeded(tb, forceFallback: true);

        applied.Should().BeTrue();
        tb.Text.Should().Be("✓");
        tb.FontFamily.Source.Should().Contain("Segoe UI Symbol");

        // Dynamic text changes also translate automatically
        tb.Text = "\uE7BA";
        tb.Text.Should().Be("⚠");
    }

    private sealed class GlyphBindingHost : INotifyPropertyChanged
    {
        private string _glyph = "\uE895";
        private bool _hasHardwareScan;

        public string Glyph
        {
            get => _glyph;
            set
            {
                if (_glyph == value) return;
                _glyph = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Glyph)));
            }
        }

        public bool HasHardwareScan
        {
            get => _hasHardwareScan;
            set
            {
                if (_hasHardwareScan == value) return;
                _hasHardwareScan = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasHardwareScan)));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }

    [StaFact]
    public void SegoeMdl2Fallback_PreservesOneWayBindingUpdates()
    {
        var host = new GlyphBindingHost();
        var tb = new TextBlock
        {
            FontFamily = new FontFamily("Segoe MDL2 Assets"),
            DataContext = host
        };
        tb.SetBinding(TextBlock.TextProperty, new Binding(nameof(GlyphBindingHost.Glyph)) { Mode = BindingMode.OneWay });

        SegoeMdl2Fallback.ApplyFallbackIfNeeded(tb, forceFallback: true).Should().BeTrue();
        tb.Text.Should().Be("↻");

        // Binding must remain live when VM updates property
        host.Glyph = "\uE73E";
        tb.Text.Should().Be("✓");

        host.Glyph = "\uE7BA";
        tb.Text.Should().Be("⚠");
    }

    [StaFact]
    public void SegoeMdl2Fallback_PreservesStyleDataTriggerTransitions()
    {
        var host = new GlyphBindingHost { HasHardwareScan = false };

        var style = new Style(typeof(TextBlock));
        style.Setters.Add(new Setter(TextBlock.TextProperty, "\uE895"));
        var trigger = new DataTrigger
        {
            Binding = new Binding(nameof(GlyphBindingHost.HasHardwareScan)),
            Value = true
        };
        trigger.Setters.Add(new Setter(TextBlock.TextProperty, "\uE73E"));
        style.Triggers.Add(trigger);

        var tb = new TextBlock
        {
            FontFamily = new FontFamily("Segoe MDL2 Assets"),
            DataContext = host,
            Style = style
        };

        SegoeMdl2Fallback.ApplyFallbackIfNeeded(tb, forceFallback: true).Should().BeTrue();
        tb.Text.Should().Be("↻");

        // Trigger flips to true -> must update to checkmark (not stuck on ↻!)
        host.HasHardwareScan = true;
        tb.Text.Should().Be("✓");

        // Trigger flips back to false -> must revert to sync icon
        host.HasHardwareScan = false;
        tb.Text.Should().Be("↻");
    }

    [Theory]
    [InlineData(uint.MaxValue, 0)]
    [InlineData(50000u, 50000)]
    public void BatteryTestService_SanitizeWmiCapacityMWh_RejectsSentinelValues(uint raw, int expected)
    {
        BatteryTestService.SanitizeWmiCapacityMWh(raw).Should().Be(expected);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WinPeEnvironment_IsSymbolFontInstalled_ReflectsProbe(bool installed)
    {
        var probe = new Mock<IWinPeProbe>();
        probe.Setup(p => p.GetSystemRoot()).Returns(@"X:\Windows");
        probe.Setup(p => p.HasMiniNtRegistryKey()).Returns(true);
        probe.Setup(p => p.IsIconFontInstalled()).Returns(true);
        probe.Setup(p => p.IsSymbolFontInstalled()).Returns(installed);

        var sut = new WinPeEnvironment(probe.Object);

        sut.IsSymbolFontInstalled.Should().Be(installed);
    }

    [Theory]
    [InlineData("▶ Bật Camera", "Bật Camera")]
    [InlineData("■ Dừng", "Dừng")]
    [InlineData("⏹ Dừng", "Dừng")]
    [InlineData("⚠ Không thể mở camera.", "[!] Không thể mở camera.")]
    [InlineData("✓", "OK")]
    [InlineData("✓ Đạt", "[OK] Đạt")]
    [InlineData("✕ Lỗi", "[X] Lỗi")]
    [InlineData("📸 Chụp ảnh", "Chụp ảnh")]
    [InlineData("Kiểm tra máy tính 100%", "Kiểm tra máy tính 100%")]
    public void SegoeMdl2Fallback_SanitizeMissingSymbolFontText_RemovesTofuGlyphsCleanly(string input, string expected)
    {
        SegoeMdl2Fallback.SanitizeMissingSymbolFontText(input).Should().Be(expected);
    }

    [StaFact]
    public void SegoeMdl2Fallback_ApplySymbolFallbackIfNeeded_PreservesOneWayBinding()
    {
        var host = new GlyphBindingHost { Glyph = "▶ Bật Camera" };
        var tb = new TextBlock { DataContext = host };
        tb.SetBinding(TextBlock.TextProperty, new Binding(nameof(GlyphBindingHost.Glyph)) { Mode = BindingMode.OneWay });

        SegoeMdl2Fallback.ApplySymbolFallbackIfNeeded(tb, forceFallback: true).Should().BeTrue();
        tb.Text.Should().Be("Bật Camera");

        host.Glyph = "■ Dừng";
        tb.Text.Should().Be("Dừng");
    }

    [Fact]
    public void MainWindow_ComputeEffectiveWorkArea_ClampsAboveVisibleBottomTaskbar()
    {
        var monitor = new MainWindow.PixelRect(0, 0, 1920, 1080);
        var rcWork = new MainWindow.PixelRect(0, 0, 1920, 1042);
        var taskbar = new MainWindow.PixelRect(0, 1020, 1920, 1080);

        var effective = MainWindow.ComputeEffectiveWorkArea(monitor, rcWork, taskbar, isTaskbarAutoHide: false);

        effective.Should().Be(new MainWindow.PixelRect(0, 0, 1920, 1020));
    }

    [Fact]
    public void MainWindow_ComputeEffectiveWorkArea_HandlesTopLeftRightAndAutoHide()
    {
        var monitor = new MainWindow.PixelRect(0, 0, 1920, 1080);
        var rcWork = new MainWindow.PixelRect(0, 0, 1920, 1042);

        MainWindow.ComputeEffectiveWorkArea(
            monitor, rcWork, new MainWindow.PixelRect(0, 0, 1920, 48), isTaskbarAutoHide: false)
            .Should().Be(new MainWindow.PixelRect(0, 48, 1920, 1042));

        MainWindow.ComputeEffectiveWorkArea(
            monitor, rcWork, new MainWindow.PixelRect(0, 0, 72, 1080), isTaskbarAutoHide: false)
            .Should().Be(new MainWindow.PixelRect(72, 0, 1920, 1042));

        MainWindow.ComputeEffectiveWorkArea(
            monitor, rcWork, new MainWindow.PixelRect(1848, 0, 1920, 1080), isTaskbarAutoHide: false)
            .Should().Be(new MainWindow.PixelRect(0, 0, 1848, 1042));

        MainWindow.ComputeEffectiveWorkArea(
            monitor, rcWork, new MainWindow.PixelRect(0, 1078, 1920, 1138), isTaskbarAutoHide: true)
            .Should().Be(rcWork);

        // Even if WinPE shell returns bogus ABS_AUTOHIDE=true, a visibly docked 60px taskbar must still clamp
        MainWindow.ComputeEffectiveWorkArea(
            monitor, rcWork, new MainWindow.PixelRect(0, 1020, 1920, 1080), isTaskbarAutoHide: true)
            .Should().Be(new MainWindow.PixelRect(0, 0, 1920, 1020));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WinPeEnvironment_IsEmojiFontInstalled_ReflectsProbe(bool installed)
    {
        var probe = new Mock<IWinPeProbe>();
        probe.Setup(p => p.GetSystemRoot()).Returns(@"X:\Windows");
        probe.Setup(p => p.HasMiniNtRegistryKey()).Returns(true);
        probe.Setup(p => p.IsIconFontInstalled()).Returns(true);
        probe.Setup(p => p.IsSymbolFontInstalled()).Returns(true);
        probe.Setup(p => p.IsEmojiFontInstalled()).Returns(installed);

        var sut = new WinPeEnvironment(probe.Object);

        sut.IsEmojiFontInstalled.Should().Be(installed);
    }

    [Theory]
    [InlineData("▶ Bật Camera", SvgIconKind.Play, "Bật Camera")]
    [InlineData("⚠ Không thể mở camera.", SvgIconKind.Warning, "Không thể mở camera.")]
    [InlineData("✓ Cả hai loa hoạt động bình thường!", SvgIconKind.Check, "Cả hai loa hoạt động bình thường!")]
    [InlineData("📸 Đã chụp ảnh", SvgIconKind.Camera, "Đã chụp ảnh")]
    [InlineData("🔒 Khó làm giả", SvgIconKind.Lock, "Khó làm giả")]
    [InlineData("🤖 Đang phân tích bằng AI...", SvgIconKind.Bot, "Đang phân tích bằng AI...")]
    public void SvgText_Tokenize_MapsEmojisAndSymbolsToSvgKinds(string input, SvgIconKind expectedKind, string expectedText)
    {
        var segments = SvgText.Tokenize(input);

        segments.Should().ContainSingle(s => s.IconKind == expectedKind);
        segments.Should().ContainSingle(s => s.Text == expectedText);
    }

    [Fact]
    public void SvgText_Tokenize_HandlesMultiColorDotsAndPreservesPlainTypography()
    {
        var dots = SvgText.Tokenize("🟢 Tốt · 🔴 Lỗi");
        dots.Should().Contain(s => s.IconKind == SvgIconKind.DotFilled && s.FixedHexColor == "#22C55E");
        dots.Should().Contain(s => s.IconKind == SvgIconKind.DotFilled && s.FixedHexColor == "#EF4444");

        SvgText.ContainsEmojiOrSymbol("Chống Fake → Ngoại Hình").Should().BeFalse();
        SvgText.ContainsEmojiOrSymbol("Kiểm tra 100% — Hoàn tất").Should().BeFalse();
    }

    [StaFact]
    public void SvgIcon_AllEnumKinds_HaveValidFrozenGeometries()
    {
        foreach (var kind in Enum.GetValues<SvgIconKind>())
        {
            var geo = SvgIcon.GetGeometryForTest(kind);
            geo.Should().NotBeNull($"SvgIconKind.{kind} should parse to a valid Geometry");
            geo.IsFrozen.Should().BeTrue($"SvgIconKind.{kind} geometry should be frozen for performance");
        }
    }

    [StaFact]
    public void SvgText_TryAttachToTextBlock_MigratesOneWayBindingToLiveSvgInlines()
    {
        var host = new GlyphBindingHost { Glyph = "▶ Bật Camera" };
        var tb = new TextBlock { DataContext = host };
        tb.SetBinding(TextBlock.TextProperty, new Binding(nameof(GlyphBindingHost.Glyph)) { Mode = BindingMode.OneWay });

        SvgText.TryAttachToTextBlock(tb).Should().BeTrue();
        tb.Inlines.OfType<InlineUIContainer>().Select(c => c.Child).OfType<SvgIcon>()
            .Should().ContainSingle(i => i.Kind == SvgIconKind.Play);
        string.Concat(tb.Inlines.OfType<Run>().Select(r => r.Text)).Should().Be("Bật Camera");

        host.Glyph = "⏹ Dừng";
        tb.Inlines.OfType<InlineUIContainer>().Select(c => c.Child).OfType<SvgIcon>()
            .Should().ContainSingle(i => i.Kind == SvgIconKind.Stop);
        string.Concat(tb.Inlines.OfType<Run>().Select(r => r.Text)).Should().Be("Dừng");

        host.Glyph = "Hoàn tất";
        tb.Inlines.OfType<InlineUIContainer>().Should().BeEmpty();
        string.Concat(tb.Inlines.OfType<Run>().Select(r => r.Text)).Should().Be("Hoàn tất");
    }

    [Fact]
    public void WhatsNew_505_MentionsGplAnd100Percent()
    {
        var items = WhatsNewDialog.GetHighlightsForVersion("5.0.5");
        items.Should().Contain(s => s.Contains("GPL", StringComparison.OrdinalIgnoreCase));
        items.Should().Contain(s => s.Contains("100%", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void WhatsNew_506_MentionsGplAnd100Percent()
    {
        var items = WhatsNewDialog.GetHighlightsForVersion("5.0.6");
        items.Should().Contain(s => s.Contains("GPL", StringComparison.OrdinalIgnoreCase));
        items.Should().Contain(s => s.Contains("100%", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void FullScreenTestWindow_HasTopmostTrue_AndMainWindowHasBottomSeparator()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "VERSION")))
            dir = dir.Parent;
        dir.Should().NotBeNull();

        var fullScreenXaml = File.ReadAllText(Path.Combine(dir!.FullName, "src", "LaptopTesterPro.UI", "Views", "FullScreenTestWindow.xaml"));
        fullScreenXaml.Should().Contain("Topmost=\"True\"");

        var mainWindowXaml = File.ReadAllText(Path.Combine(dir.FullName, "src", "LaptopTesterPro.UI", "Views", "MainWindow.xaml"));
        mainWindowXaml.Should().Contain("VerticalAlignment=\"Bottom\"");
        mainWindowXaml.Should().Contain("BorderBrush");
    }

    [Fact]
    public void WhatsNew_508_MentionsGplAnd100Percent()
    {
        var items = WhatsNewDialog.GetHighlightsForVersion("5.0.8");
        items.Should().Contain(s => s.Contains("GPL", StringComparison.OrdinalIgnoreCase));
        items.Should().Contain(s => s.Contains("100%", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void WhatsNew_507_MentionsGplAnd100Percent()
    {
        var items = WhatsNewDialog.GetHighlightsForVersion("5.0.7");
        items.Should().Contain(s => s.Contains("GPL", StringComparison.OrdinalIgnoreCase));
        items.Should().Contain(s => s.Contains("100%", StringComparison.OrdinalIgnoreCase));
    }

    [StaFact]
    public void SvgIcon_Users_RendersCleanlyAndReplacesMdl2CommunityGlyphInMainWindow()
    {
        var icon = new SvgIcon { Kind = SvgIconKind.Users, Size = 14 };
        icon.Measure(new Size(20, 20));
        icon.DesiredSize.Width.Should().BeGreaterThan(0);

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "VERSION")))
            dir = dir.Parent;
        dir.Should().NotBeNull();

        var mainWindowXaml = File.ReadAllText(Path.Combine(dir!.FullName, "src", "LaptopTesterPro.UI", "Views", "MainWindow.xaml"));
        mainWindowXaml.Should().NotContain("&#xE716;");
        mainWindowXaml.Should().Contain("Kind=\"Users\"");
    }

    [StaFact]
    public void MainViewModel_ApplyCommunityMetrics_UpdatesSidebarProperties()
    {
        using var vm = new MainViewModel();
        vm.ApplyCommunityMetrics(123, 91);

        vm.HasCommunityMetrics.Should().BeTrue();
        vm.CommunitySidebarText.Should().Contain("123").And.Contain("91");
        vm.CommunityRailText.Should().Be("123");

        vm.ApplyCommunityMetrics(0, 0);
        vm.HasCommunityMetrics.Should().BeFalse();
        vm.CommunitySidebarText.Should().BeEmpty();
        vm.CommunityRailText.Should().BeEmpty();
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public int CallCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            return Task.FromResult(responder(request));
        }
    }
}
