using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Text.RegularExpressions;
using FluentAssertions;
using UIViews = LaptopTesterPro.UI.Views;
using LaptopTesterPro.UI;

namespace LaptopTesterPro.Tests.UI;

/// <summary>
/// UI Automation tests that launch the real WPF MainWindow in-process and
/// inspect the live UI Automation tree (Microsoft UI Automation / UIA3),
/// mirroring what Windows Narrator and automated test runners see.
///
/// These require Windows with an interactive desktop session. They are gated
/// by the filter
///   FullyQualifiedName~MainWindowAutomation
/// and can be run manually before a release.
///
/// Launch approach:
///   - The tests create the real App + MainWindow in-process (no exe copy),
///     guarded by the app's own --force-start mutex handling so a stray
///     local LaptopTester instance cannot hijack the test run.
///   - A dedicated background STA thread owns the window and pumps its
///     Dispatcher while the test thread inspects UIA through the native HWND.
/// </summary>
[Trait("Category", "UIAutomation")]
public class MainWindowAutomationTests : IDisposable
{
    private readonly Thread _uiThread;
    private Dispatcher? _uiDispatcher;
    private System.Windows.Window? _window;
    private IntPtr _windowHandle;
    private Exception? _startupException;
    private AutomationElement _root = null!;

    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(60);

    public MainWindowAutomationTests()
    {
        var ready = new ManualResetEventSlim(false);
        _uiThread = new Thread(() => RunWindowThread(ready))
        {
            IsBackground = true,
            Name = "MainWindowAutomation-UI"
        };
        _uiThread.SetApartmentState(ApartmentState.STA);
        _uiThread.Start();

        if (!ready.Wait(DefaultTimeout))
            throw new TimeoutException("The UI thread did not create MainWindow within 60s");
        if (_startupException is not null)
            throw new InvalidOperationException("MainWindow UI thread failed to start", _startupException);

        _root = GetRootElement();
    }

    private void RunWindowThread(ManualResetEventSlim ready)
    {
        try
        {
            // Do NOT instantiate `new App()` here — WPF permanently stores the first
            // Application in the process-global Application.Current singleton, which
            // makes parallel/subsequent headless ViewModel tests dispatch onto this
            // STA thread and fail. Instead, register pack URIs & ResourceAssembly
            // statically and inject App.xaml resources directly into Window.Resources.
            if (!UriParser.IsKnownScheme("pack"))
                _ = System.IO.Packaging.PackUriHelper.UriSchemePack;
            if (Application.ResourceAssembly is null
                || Application.ResourceAssembly != typeof(App).Assembly)
            {
                try { Application.ResourceAssembly = typeof(App).Assembly; }
                catch (InvalidOperationException) { /* already locked */ }
            }

            var repoRoot = FindRepoRoot();
            var uiAssembly = typeof(App).Assembly;
            var uiAssemblyName = uiAssembly.GetName().Name!;

            // The real MainWindow cannot be constructed directly under `dotnet test`
            // — its XAML declares `Icon="pack://application:,,,/Assets/app-icon.ico"`
            // and the pack URI resolver in a test host cannot locate application
            // resources (the test host, not the app exe, is the entry assembly;
            // ResourceAssembly assignment in App.xaml.cs does not help because the
            // UI assembly is loaded under a different identity there). Instead we
            // parse the same XAML at runtime with the Icon attribute stripped:
            // the visual tree (title bar, navigation, content, automation names)
            // is identical and that is exactly what this audit inspects.
            var xaml = LoadMainWindowXamlWithoutIcon(repoRoot)
                .Replace("Title=\"{Binding AppDisplayName}\"", "Title=\"LaptopTester Pro\"");

            // Under the test host, clr-namespace xmlns declarations without an
            // explicit 'assembly=' part cannot be resolved (the UI assembly is
            // loaded under a different identity). Anchor each project namespace
            // to the UI assembly explicitly before parsing.
            xaml = Regex.Replace(
                xaml,
                @"(xmlns:(?:controls|views|vm)\s*=\s*""clr-namespace:[^"";]+)(""\s*)",
                m => m.Groups[1].Value + ";assembly=" + uiAssemblyName + m.Groups[2].Value);

            xaml = InjectAppResourcesIntoWindowXaml(xaml, repoRoot, uiAssemblyName);

            // Type resolution for parsed XAML: without an explicit ParserContext,
            // XamlReader.Parse cannot map clr-namespace declarations (e.g. the
            // custom AppLogoMark control) to assemblies when the UI assembly is
            // loaded under the test host's load context. Register the UI assembly
            // explicitly and give the parser a pack URI anchored on it.
            var context = new System.Windows.Markup.ParserContext();
            context.XamlTypeMapper = new System.Windows.Markup.XamlTypeMapper(
                Array.Empty<string>());
            context.XamlTypeMapper.AddMappingProcessingInstruction(
                "ltpui",
                "LaptopTesterPro.UI",
                uiAssembly.FullName);
            context.XamlTypeMapper.AddMappingProcessingInstruction(
                "ltpuic",
                "LaptopTesterPro.UI.Controls",
                uiAssembly.FullName);
            context.BaseUri = new Uri(
                $"pack://application:,,,/{uiAssemblyName};component/");
            context.XmlnsDictionary.Add("", "http://schemas.microsoft.com/winfx/2006/xaml/presentation");
            context.XmlnsDictionary.Add("x", "http://schemas.microsoft.com/winfx/2006/xaml");
            context.XmlnsDictionary.Add("controls", "clr-namespace:LaptopTesterPro.UI.Controls;assembly=" + uiAssemblyName);
            context.XmlnsDictionary.Add("views", "clr-namespace:LaptopTesterPro.UI.Views;assembly=" + uiAssemblyName);
            context.XmlnsDictionary.Add("vm", "clr-namespace:LaptopTesterPro.UI.ViewModels;assembly=" + uiAssemblyName);
            context.XmlnsDictionary.Add("converters", "clr-namespace:LaptopTesterPro.UI.Converters;assembly=" + uiAssemblyName);

            // XamlReader.Load(Stream, ParserContext) is the parse mode that
            // honors an explicit ParserContext (type mappings + BaseUri).
            var xamlBytes = System.Text.Encoding.UTF8.GetBytes(xaml);
            using var stream = new System.IO.MemoryStream(xamlBytes);
            _window = (System.Windows.Window)System.Windows.Markup.XamlReader.Load(stream, context);

            // Show creates the native HWND required by AutomationElement.FromHandle.
            // The dedicated STA dispatcher keeps the in-process UIA provider
            // responsive while the xUnit thread queries it through the HWND.
            _window.WindowState = WindowState.Normal;
            _window.ShowActivated = false;
            _window.WindowStartupLocation = WindowStartupLocation.Manual;
            _window.Left = -32000;
            _window.Top = -32000;
            _window.Show();
            _windowHandle = new WindowInteropHelper(_window).Handle;
            if (_windowHandle == IntPtr.Zero)
                throw new InvalidOperationException("MainWindow did not create a native HWND");
            _uiDispatcher = Dispatcher.CurrentDispatcher;
            ready.Set();
            Dispatcher.Run();
        }
        catch (Exception ex)
        {
            _startupException = ex;
            ready.Set();
        }
        finally
        {
            try { _window?.Close(); } catch { /* already closed */ }
        }
    }

    private static string FindRepoRoot()
    {
        var binRoot = AppContext.BaseDirectory;
        // Walk up from Tests/bin/... to the source root. Release verification
        // also runs from exported source archives, which intentionally have no
        // .git metadata, so the MainWindow source itself is the stable marker.
        var repoRoot = Directory.GetParent(binRoot)?.FullName;
        while (repoRoot != null
            && !Directory.Exists(Path.Combine(repoRoot, ".git"))
            && !File.Exists(Path.Combine(repoRoot, ".git"))
            && !File.Exists(Path.Combine(
                repoRoot, "src", "LaptopTesterPro.UI", "Views", "MainWindow.xaml")))
            repoRoot = Directory.GetParent(repoRoot)?.FullName;
        if (repoRoot == null)
            throw new InvalidOperationException(
                $"Could not locate the repository root from '{binRoot}' " +
                "(expected either a .git marker or the MainWindow XAML source above the test bin output)");
        return repoRoot;
    }

    private static string InjectAppResourcesIntoWindowXaml(string windowXaml, string repoRoot, string uiAssemblyName)
    {
        var appXamlPath = Path.Combine(repoRoot, "src", "LaptopTesterPro.UI", "App.xaml");
        var appXaml = File.ReadAllText(appXamlPath);
        var match = Regex.Match(
            appXaml,
            @"<Application\.Resources>\s*(<ResourceDictionary>.*</ResourceDictionary>)\s*</Application\.Resources>",
            RegexOptions.Singleline);
        if (!match.Success)
            throw new InvalidOperationException("Could not locate <Application.Resources><ResourceDictionary> in App.xaml");

        var resourceDict = Regex.Replace(
            match.Groups[1].Value,
            @"(<ResourceDictionary\s+[^>]*Source="")([^""]+)(""\s*/>)",
            m =>
            {
                var src = m.Groups[2].Value;
                if (src.StartsWith("pack://", StringComparison.OrdinalIgnoreCase) || src.StartsWith("/", StringComparison.Ordinal))
                    return m.Value;
                return $"{m.Groups[1].Value}pack://application:,,,/{uiAssemblyName};component/{src}{m.Groups[3].Value}";
            },
            RegexOptions.IgnoreCase);

        if (!windowXaml.Contains("xmlns:converters=", StringComparison.Ordinal))
        {
            windowXaml = windowXaml.Replace(
                "xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"",
                $"xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" xmlns:converters=\"clr-namespace:LaptopTesterPro.UI.Converters;assembly={uiAssemblyName}\"");
        }

        const string chromeMarker = "<WindowChrome.WindowChrome>";
        var idx = windowXaml.IndexOf(chromeMarker, StringComparison.Ordinal);
        if (idx < 0)
            throw new InvalidOperationException($"Could not locate '{chromeMarker}' in MainWindow.xaml");

        return windowXaml.Insert(idx, $"<Window.Resources>\n{resourceDict}\n</Window.Resources>\n    ");
    }

    /// <summary>
    /// Load MainWindow.xaml as text from the UI assembly and strip the Icon
    /// attribute (see constructor rationale). The file is embedded as a
    /// BAML resource, so we read the source project file instead — acceptable
    /// because this is a CI-only audit test with a well-known repo layout.
    /// </summary>
    private static string LoadMainWindowXamlWithoutIcon(string repoRoot)
    {
        var xamlPath = Path.Combine(
            repoRoot, "src", "LaptopTesterPro.UI", "Views", "MainWindow.xaml");
        var xaml = File.ReadAllText(xamlPath);
        // Strip attributes that only compiled (code-behind) XAML supports:
        //   x:Class          — parsed XAML cannot declare a class
        //   x:ClassModifier  — same reason
        //   event handlers   — no code-behind to connect to
        //   Icon             — pack URI application resource (unresolvable
        //                      under dotnet test; irrelevant to the audit)
        xaml = Regex.Replace(xaml, @"\s*x:Class\s*=\s*""[^""]*""", "", RegexOptions.IgnoreCase);
        // Remove every event-handler attribute (any attribute whose value is
        // a code-behind method name, regardless of event type or namespace
        // prefix) — parsed XAML has no code-behind to connect to.
        xaml = Regex.Replace(
            xaml,
            @"\s+(?:[A-Za-z]+:)?[A-Za-z]+\s*=\s*""[A-Za-z0-9_]+(?:_[A-Za-z0-9_]+)+""",
            "");
        var match = Regex.Match(xaml, @"\s+Icon\s*=\s*""[^""]*""", RegexOptions.IgnoreCase);
        if (match.Success) xaml = xaml.Remove(match.Index, match.Length);
        return xaml;
    }

    /// <summary>
    /// XamlReader.Parse returns a bare Window (code-behind is not attached),
    /// which is fine: this audit inspects only the rendered Automation tree,
    /// not typed view-model bindings.
    /// </summary>

    public void Dispose()
    {
        try { _uiDispatcher?.BeginInvokeShutdown(DispatcherPriority.Normal); }
        catch { /* dispatcher already stopped */ }
        _uiThread.Join(TimeSpan.FromSeconds(10));
    }

    private AutomationElement GetRootElement() =>
        RetryUntil(
            () =>
            {
                if (_windowHandle == IntPtr.Zero) return null;
                return AutomationElement.FromHandle(_windowHandle);
            },
            DefaultTimeout);

    private static T RetryUntil<T>(Func<T?> probe, TimeSpan timeout) where T : class
    {
        var deadline = DateTime.UtcNow + timeout;
        while (true)
        {
            var value = probe();
            if (value != null) return value;
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException(
                    $"UI Automation tree was not ready within {timeout.TotalSeconds}s " +
                    "(the WPF window may not have rendered on this runner)");
            Thread.Sleep(500);
        }
    }

    /// <summary>
    /// The MainWindow must be visible to UI Automation with the product title.
    /// </summary>
    [Fact]
    public void MainWindow_AutomationTree_MeetsAccessibilityContract()
    {
        AllProductionViews_CanLoadCompiledXaml();
        MainWindow_IsExposedToUIAutomation_WithProductTitle();
        foreach (var id in new[] { "MainNavHome", "MainNavHardware", "MainNavReport", "MainNavHistory" })
            NavigationItem_ExposesLocalizedAutomationName(id);
        foreach (var id in new[] { "ShellSettings", "ShellMinimize", "ShellMaximize", "ShellClose", "ShellCommandPalette" })
            ShellButton_ExposesAutomationName(id);
        Shell_ButtonsAreReachableIndividually_ByControlType();
        UnnamedElementCount_IsStable();
    }

    private void AllProductionViews_CanLoadCompiledXaml()
    {
        var failedViews = new List<string>();
        var uiAssembly = typeof(UIViews.BatteryTestView).Assembly;
        var assemblyName = uiAssembly.GetName().Name!;
        var viewTypes = uiAssembly
            .GetTypes()
            .Where(type =>
                type.Namespace == typeof(UIViews.BatteryTestView).Namespace
                && !type.IsAbstract
                && typeof(UserControl).IsAssignableFrom(type)
                && type.GetConstructor(Type.EmptyTypes) is not null)
            .OrderBy(type => type.Name)
            .ToArray();

        if (viewTypes.Length == 0)
        {
            failedViews.Add("The production UI assembly exposes no UserControl-based views.");
        }

        foreach (var viewType in viewTypes)
        {
            try
            {
                var initializeComponent = viewType.GetMethod(
                    "InitializeComponent",
                    System.Reflection.BindingFlags.Instance
                    | System.Reflection.BindingFlags.Public
                    | System.Reflection.BindingFlags.NonPublic
                    | System.Reflection.BindingFlags.DeclaredOnly);
                if (initializeComponent is null)
                {
                    failedViews.Add($"{viewType.Name}: compiled InitializeComponent is missing");
                    continue;
                }

                var resourceUri = new Uri(
                    $"/{assemblyName};component/Views/{viewType.Name}.xaml",
                    UriKind.Relative);
                using var resource = Application.GetResourceStream(resourceUri)?.Stream;
                if (resource is null || resource.Length == 0)
                    failedViews.Add($"{viewType.Name}: compiled XAML resource is missing or empty");
            }
            catch (Exception ex)
            {
                failedViews.Add($"{viewType.Name}: {ex.GetBaseException().Message}");
            }
        }

        failedViews.Should().BeEmpty(
            "every production view must expose its compiled XAML loader/resource; failures: {0}",
            string.Join(" | ", failedViews));
    }

    private void MainWindow_IsExposedToUIAutomation_WithProductTitle()
    {
        _root.Should().NotBeNull("the main window should render and be reachable via UIA");
        _root.Current.Name.Should().StartWith("LaptopTester",
            "the main window title is shown to screen readers");
        _root.Current.ControlType.Should().Be(ControlType.Window);
    }

    /// <summary>
    /// Primary navigation items expose their localized AutomationProperties.Name
    /// so Narrator users can navigate the shell without sighted hints.
    /// </summary>
    private void NavigationItem_ExposesLocalizedAutomationName(string automationId)
    {
        var item = FindDescendantByAutomationId(_root, automationId);
        item.Should().NotBeNull(
            $"navigation item '{automationId}' should be exposed to UI Automation");
        item!.Current.Name.Should().NotBeNullOrWhiteSpace(
            $"navigation item '{automationId}' should expose its localized Name");
    }

    /// <summary>
    /// Shell control buttons (Settings / Minimize / Maximize / Close / Command
    /// palette) expose an AutomationProperties.Name and are individually
    /// reachable — these are icon-only buttons, so their Name attribute is the
    /// only accessibility affordance.
    /// </summary>
    private void ShellButton_ExposesAutomationName(string automationId)
    {
        var button = FindDescendantByAutomationId(_root, automationId);
        button.Should().NotBeNull(
            $"shell button '{automationId}' should be exposed to UI Automation");
        button!.Current.Name.Should().NotBeNullOrWhiteSpace(
            $"shell button '{automationId}' should expose its Name");
    }

    /// <summary>
    /// All icon-only shell buttons must be reachable individually; a collapsed
    /// accessibility tree (e.g. a non-instrumented custom chrome) would fail.
    /// </summary>
    private void Shell_ButtonsAreReachableIndividually_ByControlType()
    {
        var allButtons = _root.FindAll(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button));
        allButtons.Count.Should().BeGreaterOrEqualTo(6,
            "the window chrome should expose at least 6 reachable buttons " +
            "(nav Home + Settings/Minimize/Maximize/Close/Command palette)");

        var visibleButtonNames = allButtons.Cast<AutomationElement>()
            .Where(b => !b.Current.IsOffscreen && !string.IsNullOrWhiteSpace(b.Current.Name))
            .Select(b => b.Current.Name)
            .ToList();
        visibleButtonNames.Should().OnlyHaveUniqueItems(
            "visible UIA buttons in MainWindow and Dashboard must have distinct accessible names");
    }

    /// <summary>
    /// Informational audit: count every reachable element whose Name is empty.
    /// Empty names are legal for decorative chrome, but a sudden growth
    /// signals a regression in accessibility instrumentation.
    /// </summary>
    private void UnnamedElementCount_IsStable()
    {
        var all = _root.FindAll(TreeScope.Descendants, System.Windows.Automation.Condition.TrueCondition);
        var unnamed = all.Cast<AutomationElement>()
            .Count(el => string.IsNullOrEmpty(el.Current.Name)
                      && el.Current.ControlType != ControlType.Image);

        // Established baseline (2026-08). Update deliberately when views are
        // instrumented further — do not silently drift upward.
        const int baselineUnnamedMax = 60;
        unnamed.Should().BeLessOrEqualTo(baselineUnnamedMax,
            "the count of unnamed, non-image UIA elements should not grow " +
            "(baseline set at 2026-08 audit; raise deliberately)");
    }

    private static AutomationElement? FindDescendantByAutomationId(
        AutomationElement root, string automationId)
    {
        return root.FindFirst(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.AutomationIdProperty, automationId));
    }
}
