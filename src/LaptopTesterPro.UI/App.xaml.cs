using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Runtime.InteropServices;
using Microsoft.Extensions.DependencyInjection;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.UI.Controls;
using LaptopTesterPro.UI.ViewModels;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.Extensions;
using System.Threading;
using Serilog;

namespace LaptopTesterPro.UI;

public partial class App : Application
{
    public App()
    {
        // Ensure WPF pack URIs (e.g. MainWindow.xaml's app-icon.ico) resolve
        // against this assembly even in test hosts where the entry assembly is
        // not the application exe (`dotnet test` scenario). Harmless no-op when
        // the property is already set correctly by the runtime.
        if (Application.ResourceAssembly is null
            || Application.ResourceAssembly != typeof(App).Assembly)
        {
            try { Application.ResourceAssembly = typeof(App).Assembly; }
            catch (InvalidOperationException) { /* already locked — ignore */ }
        }
        InitializeComponent();
        WindowViewportGuard.Register();
    }

    public static IServiceProvider Services { get; private set; } = null!;

    /// <summary>Directory containing the running executable (portable USB deployment).</summary>
    public static string ExeDir { get; } = ResolveExeDirectory();

    private static string ResolveExeDirectory()
    {
        try
        {
            var path = Environment.ProcessPath
                       ?? System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName;
            var dir = System.IO.Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(dir))
                return dir;
        }
        catch { /* fall through */ }
        return AppDomain.CurrentDomain.BaseDirectory.TrimEnd(
            System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar);
    }

    private static Mutex? _mutex;
    private const string MutexName = "LaptopTesterPro_SingleInstance_Mutex";
    private ILocalizationService? _localization;
    private readonly CancellationTokenSource _shutdownCts = new();
    private bool _isWinPeSelfTestMode;
    private bool _isUiE2eChild;
    private string? _selfTestOutDir;
    private readonly List<string> _selfTestDispatcherFaults = new();

    /// <summary>
    /// Release single-instance mutex early (e.g. before update restart) so the new
    /// process is not blocked and does not show "already running" then exit.
    /// </summary>
    public static void ReleaseSingleInstanceMutex()
    {
        try
        {
            _mutex?.ReleaseMutex();
        }
        catch (ApplicationException)
        {
            // Not owned — ignore
        }
        catch (Exception ex)
        {
            Log.Debug(ex, "ReleaseSingleInstanceMutex");
        }
        try { _mutex?.Dispose(); } catch { /* ignore */ }
        _mutex = null;
    }

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    protected override void OnStartup(StartupEventArgs e)
    {
        if (e.Args.Any(a => string.Equals(a, "--winpe-ui-e2e", StringComparison.OrdinalIgnoreCase)))
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var exitCode = 1;
            try
            {
                exitCode = Task.Run(() => WinPeUiE2eOrchestrator.RunAsync(e.Args)).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                try { Console.Error.WriteLine($"[WINPE-UI] Fatal error: {ex.Message}"); } catch { }
                exitCode = 1;
            }
            Environment.ExitCode = exitCode;
            Shutdown(exitCode);
            return;
        }

        // Force software rendering in WinPE or Tier-0 software-only graphics environments
        try
        {
            if (WinPeEnvironment.Current.IsWinPe || (RenderCapability.Tier >> 16) == 0)
            {
                RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
            }
        }
        catch { /* keep default render mode */ }

        // Register GPL-safe Unicode fallback for Segoe MDL2 Assets when segmdl2.ttf is absent (WinPE)
        SegoeMdl2Fallback.Register();

        // Initialize Serilog before anything else, safely handling read-only media
        try
        {
            var logsDir = AppDataPathResolver.Current.GetLogsDirectory();
            var loggerConfig = new LoggerConfiguration().MinimumLevel.Information();
            if (!string.IsNullOrEmpty(logsDir) && AppDataPathResolver.TryCreateDirectory(logsDir))
            {
                loggerConfig = loggerConfig.WriteTo.File(
                    System.IO.Path.Combine(logsDir, "app-.log"),
                    rollingInterval: RollingInterval.Day,
                    retainedFileCountLimit: 7,
                    fileSizeLimitBytes: 10_000_000,
                    outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {Message:lj}{NewLine}{Exception}");
            }
            Log.Logger = loggerConfig.CreateLogger();
        }
        catch
        {
            Log.Logger = new LoggerConfiguration().MinimumLevel.Information().CreateLogger();
        }

        Log.Information("Application starting (pid={Pid}, exe={Exe}, winpe={WinPe}, readOnly={ReadOnly})",
            Environment.ProcessId,
            Environment.ProcessPath ?? "(unknown)",
            WinPeEnvironment.Current.IsWinPe,
            AppDataPathResolver.Current.IsReadOnlyMode);

        // --force-start: recovery when mutex/zombie bricks launches after a failed update
        var forceStart = e.Args.Any(a =>
            string.Equals(a, "--force-start", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(a, "/force", StringComparison.OrdinalIgnoreCase));

        _isUiE2eChild = e.Args.Any(a =>
            string.Equals(a, "--ui-e2e-child", StringComparison.OrdinalIgnoreCase));

        _isWinPeSelfTestMode = e.Args.Any(a =>
            string.Equals(a, "--winpe-selftest", StringComparison.OrdinalIgnoreCase));
        for (int i = 0; i < e.Args.Length; i++)
        {
            if (e.Args[i].StartsWith("--selftest-out=", StringComparison.OrdinalIgnoreCase))
            {
                _selfTestOutDir = e.Args[i]["--selftest-out=".Length..].Trim('"');
            }
            else if (string.Equals(e.Args[i], "--selftest-out", StringComparison.OrdinalIgnoreCase) && i + 1 < e.Args.Length)
            {
                _selfTestOutDir = e.Args[++i].Trim('"');
            }
        }

        if (!AcquireSingleInstanceOrActivateOther(forceStart, _isUiE2eChild))
        {
            // Another live UI instance was activated — exit this process quietly
            Shutdown();
            return;
        }

        DispatcherUnhandledException += (s, args) =>
        {
            Log.Error(args.Exception, "Unhandled dispatcher exception");
            var msg = $"[{DateTime.Now}] DispatcherUnhandledException: {args.Exception.Message}\n{args.Exception.StackTrace}\n";
            if (args.Exception.InnerException != null)
                msg += $"Inner: {args.Exception.InnerException.Message}\n{args.Exception.InnerException.StackTrace}\n";
            msg += "\n";
            // Write crash log to resolved logs/ or writable data dir (never crash on read-only ISO/USB)
            var candidateLogs = new List<string>();
            var resolvedLogsDir = AppDataPathResolver.Current.GetLogsDirectory();
            if (!string.IsNullOrEmpty(resolvedLogsDir))
                candidateLogs.Add(System.IO.Path.Combine(resolvedLogsDir, "crash.log"));
            var resolvedDataDir = AppDataPathResolver.Current.GetWritableDataDirectory();
            if (!string.IsNullOrEmpty(resolvedDataDir))
                candidateLogs.Add(System.IO.Path.Combine(resolvedDataDir, "crash.log"));

            foreach (var p in candidateLogs.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    var dir = System.IO.Path.GetDirectoryName(p);
                    if (!string.IsNullOrEmpty(dir))
                        System.IO.Directory.CreateDirectory(dir);
                    System.IO.File.AppendAllText(p, msg);
                }
                catch (Exception logEx) { System.Diagnostics.Debug.WriteLine($"[App] Crash log write failed ({p}): {logEx.Message}"); }
            }

            // A screen-level fault must not discard the inspection currently in progress.
            // The exception is logged above and a crash log is written for diagnosis.
            args.Handled = true;
            if (_isWinPeSelfTestMode)
            {
                lock (_selfTestDispatcherFaults)
                    _selfTestDispatcherFaults.Add($"{args.Exception.GetType().Name}: {args.Exception.Message}");
                return;
            }
            try
            {
                var title = ResolveLocalizedText("app.unhandledErrorTitle", "LaptopTester");
                var bodyFormat = ResolveLocalizedText("app.unhandledErrorMessage",
                    "Tính năng này gặp lỗi và chưa hoàn tất. Ứng dụng vẫn đang chạy.{0}");
                System.Windows.MessageBox.Show(
                    string.Format(bodyFormat, "\n\n" + args.Exception.Message),
                    title, MessageBoxButton.OK, MessageBoxImage.Error);
            }
            catch { /* ignore */ }
        };

        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Log.Warning(args.Exception, "Unobserved task exception");
            args.SetObserved();
        };

        var services = new ServiceCollection();
        ConfigureServices(services);
        Services = services.BuildServiceProvider();
        
        // Setup WorkflowDefinitions localizer
        WorkflowDefinitions.SetLocalizer(key => 
            Current.Resources[key] as string ?? key);
        
        // Subscribe to language changes to update XAML resources
        var localization = Services.GetRequiredService<ILocalizationService>();
        _localization = localization;
        localization.LanguageChangedWithCode += OnLanguageChanged;
        
        // Set initial language
        var settings = Services.GetRequiredService<ISettingsService>();
        var initialLang = settings.Settings.Language ?? "vi";
        
        // Sync LocalizationService with saved setting (without triggering event)
        localization.SetLanguageWithoutNotify(initialLang);
        // Audit 2026-08: keep framework/date/number formatting in sync
        CultureFallback.ApplyLocale(initialLang);

        // VM banners use LocalizationService — must init after language is set
        VmDetectionService.Initialize(localization);
        
        // Load XAML resources if not Vietnamese (default in App.xaml)
        if (initialLang != "vi")
        {
            LoadLanguageResources(initialLang);
        }

        // Theme (Dark / Light / System) before first paint
        ThemeManager.ApplyFromSettings(settings);

        // Default layout density keys (views use DynamicResource; MainWindow refines by size)
        UiLayoutDensity.EnsureDefaults();

        // Unify C# Get() with XAML Strings.*.xaml (Report.*, Status.*, Guide.*, …)
        LocalizationService.ResourceFallback = key =>
        {
            try
            {
                return Current?.Resources[key] as string;
            }
            catch
            {
                return null;
            }
        };
        
        base.OnStartup(e);

        CreateAndShowMainWindow();
    }

    /// <summary>
    /// Resolve a UI string for early-fault paths: ILocalizationService first (it bridges
    /// Strings.*.xaml keys after startup), then WPF resources, then the Vietnamese
    /// fallback so a message still shows before DI / resources are ready.
    /// </summary>
    private static string ResolveLocalizedText(string key, string viFallback)
    {
        try
        {
            var loc = Services?.GetService<ILocalizationService>();
            if (loc != null)
            {
                var s = loc.Get(key);
                if (!string.IsNullOrEmpty(s) && s != key)
                    return s;
            }
        }
        catch { /* Services not built yet */ }

        try
        {
            if (Current?.TryFindResource(key) is string res)
                return res;
        }
        catch { /* no WPF resources yet */ }

        return viFallback;
    }

    private void CreateAndShowMainWindow()
    {
        try
        {
            var mainWindow = new Views.MainWindow();
            // Explicitly set as Application.MainWindow so WPF tracks it for shutdown
            MainWindow = mainWindow;
            mainWindow.Show();
            mainWindow.Activate();
            
            // Skip automatic update check in WinPE, self-test, or UI E2E child mode
            if (!WinPeEnvironment.Current.IsWinPe && !_isWinPeSelfTestMode && !_isUiE2eChild)
            {
                // Check for updates after window shows (fire-and-forget with error handling)
                _ = CheckForUpdatesAsync(_shutdownCts.Token).ContinueWith(t =>
                {
                    if (t.IsFaulted)
                    {
                        Log.Warning(t.Exception?.InnerException, "Update check failed");
                    }
                }, TaskScheduler.Default);
            }

            if (_isWinPeSelfTestMode)
            {
                Dispatcher.BeginInvoke(async () =>
                {
                    try
                    {
                        await WinPeSelfTestRunner.RunAsync(
                            mainWindow,
                            Services,
                            _selfTestOutDir,
                            () =>
                            {
                                lock (_selfTestDispatcherFaults)
                                    return _selfTestDispatcherFaults.ToList();
                            });
                    }
                    catch (Exception stEx)
                    {
                        Log.Error(stEx, "[WinPeSelfTest] Runner failed");
                        Environment.ExitCode = 1;
                        Shutdown(1);
                    }
                }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                return;
            }

            // What's New after version bump (skip while onboarding is open)
            Dispatcher.BeginInvoke(() =>
            {
                try
                {
                    MaybeShowWhatsNew();
                }
                catch (Exception wnEx)
                {
                    Log.Warning(wnEx, "What's New dialog failed");
                }
            }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);

            // Intentionally no PreWarm of ~18 singleton VMs — first navigation pays once;
            // eager warm competed with Dashboard for CPU/RAM on shop PCs.
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "MainWindow creation failed");
            System.Windows.MessageBox.Show(
                $"Failed to start LaptopTester:\n{ex.Message}",
                "Startup Error", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            _shutdownCts.Cancel();
        }
        catch { /* ignore */ }

        try
        {
            if (_localization != null)
            {
                _localization.LanguageChangedWithCode -= OnLanguageChanged;
                _localization = null;
            }
        }
        catch { /* ignore */ }

        ThemeManager.DetachSystemEvents();

        // Flush any debounced settings before disposing DI services
        try
        {
            Services?.GetService<ISettingsService>()?.Flush();
        }
        catch (Exception ex)
        {
            Log.Debug(ex, "OnExit settings flush failed");
        }

        // Dispose all IDisposable singleton services to release hardware handles,
        // WMI watchers, keyboard hooks, LibreHardwareMonitor connections, etc.
        try
        {
            if (Services is IDisposable disposableProvider)
            {
                disposableProvider.Dispose();
            }
            else if (Services is ServiceProvider sp)
            {
                sp.Dispose();
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "OnExit dispose failed");
        }

        try { _shutdownCts.Dispose(); } catch { /* ignore */ }

        try
        {
            if (_mutex != null)
            {
                try { _mutex.ReleaseMutex(); } catch (ApplicationException) { /* not owned */ }
                _mutex.Dispose();
                _mutex = null;
            }
        }
        catch (Exception ex)
        {
            Log.Debug(ex, "Mutex release on exit");
        }
        Log.Information("Application exiting");
        Log.CloseAndFlush();
        base.OnExit(e);
    }

    /// <summary>
    /// Acquire the single-instance mutex, or activate an existing healthy window.
    /// Never brick startup: zombies / stuck mutex after failed update are cleared.
    /// Returns false when another live UI was activated (caller should Shutdown).
    /// </summary>
    private static bool AcquireSingleInstanceOrActivateOther(bool forceStart, bool isUiE2eChild = false)
    {
        if (isUiE2eChild)
        {
            // Keep parent --winpe-ui-e2e orchestrator alive; child runs under private mutex
            try
            {
                _mutex = new Mutex(true, MutexName + "_UiE2eChild_" + Environment.ProcessId, out _);
            }
            catch { /* run without mutex */ }
            return true;
        }

        if (forceStart)
        {
            Log.Warning("--force-start: killing other LaptopTester processes and ignoring sticky mutex");
            KillOtherLaptopTesterProcesses();
            // Unique mutex so we always start even if Global mutex is wedged
            try
            {
                _mutex = new Mutex(true, MutexName + "_Force_" + Environment.ProcessId, out _);
            }
            catch { /* run without mutex */ }
            return true;
        }

        bool createdNew;
        try
        {
            _mutex = new Mutex(true, MutexName, out createdNew);
        }
        catch (AbandonedMutexException)
        {
            Log.Information("Acquired abandoned mutex from crashed instance");
            return true;
        }

        if (createdNew)
        {
            Log.Information("Single-instance mutex acquired");
            return true;
        }

        Log.Information("Mutex already held — looking for live UI or clearing zombies");

        // 1) If a healthy windowed instance exists, activate it and exit this launch
        var others = FindOtherLaptopTesterProcesses().ToList();
        foreach (var p in others)
        {
            if (TryGetMainWindowHandle(p, timeoutMs: 250, out var hwnd) && hwnd != IntPtr.Zero)
            {
                try
                {
                    Log.Information("Activating existing UI pid={Pid} name={Name}", p.Id, SafeProcessName(p));
                    ShowWindow(hwnd, 9); // SW_RESTORE
                    SetForegroundWindow(hwnd);
                }
                catch (Exception ex)
                {
                    Log.Warning(ex, "Activate window failed for pid={Pid}", p.Id);
                }

                try { _mutex?.Dispose(); } catch { /* ignore */ }
                _mutex = null;
                return false; // second instance — exit
            }
        }

        // 2) No healthy UI: kill every other LaptopTester* (windowless zombies after update)
        if (others.Count > 0)
        {
            Log.Warning("No live UI among {Count} process(es) — terminating zombies", others.Count);
            foreach (var z in others)
            {
                try
                {
                    Log.Warning("Killing zombie pid={Pid} name={Name}", z.Id, SafeProcessName(z));
                    z.Kill(entireProcessTree: true);
                }
                catch (Exception killEx)
                {
                    Log.Warning(killEx, "Failed to kill pid={Pid}", z.Id);
                }
            }
        }
        else
        {
            Log.Warning("Mutex held but no LaptopTester process found — forcing re-acquire");
        }

        try { _mutex?.Dispose(); } catch { /* ignore */ }
        _mutex = null;

        // 3) Re-acquire mutex (previous owner exiting / killed)
        for (var retry = 0; retry < 25; retry++)
        {
            Thread.Sleep(150);
            try
            {
                _mutex = new Mutex(true, MutexName, out createdNew);
                if (createdNew)
                {
                    Log.Information("Mutex re-acquired after zombie cleanup (try {Try})", retry + 1);
                    return true;
                }
                try { _mutex.Dispose(); } catch { /* ignore */ }
                _mutex = null;
            }
            catch (AbandonedMutexException)
            {
                Log.Information("Acquired abandoned mutex after cleanup");
                return true;
            }
        }

        // 4) Last resort: NEVER refuse to start for a shop floor tool.
        //    Sticky mutex without a live UI is always a bug (failed update / crash).
        Log.Warning("Could not take exclusive mutex after cleanup — starting in recovery mode");
        try
        {
            KillOtherLaptopTesterProcesses();
            Thread.Sleep(200);
            _mutex = new Mutex(true, MutexName, out createdNew);
            if (createdNew)
            {
                Log.Information("Mutex acquired on final attempt");
                return true;
            }
        }
        catch (AbandonedMutexException)
        {
            return true;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Final mutex attempt failed");
        }

        // Hold a private mutex so OnExit/Release don't NRE; allow UI to run
        try
        {
            _mutex = new Mutex(true, MutexName + "_Recovery_" + Environment.ProcessId, out _);
        }
        catch { /* ignore */ }

        return true;
    }

    private static void KillOtherLaptopTesterProcesses()
    {
        foreach (var z in FindOtherLaptopTesterProcesses())
        {
            try { z.Kill(entireProcessTree: true); }
            catch { /* ignore */ }
        }
    }

    /// <summary>
    /// Match versioned names: LaptopTester-v3.8.7, LaptopTesterPro, LaptopTester.
    /// Never call MainWindowHandle here (can hang on deadlocked processes).
    /// </summary>
    private static List<System.Diagnostics.Process> FindOtherLaptopTesterProcesses()
    {
        var list = new List<System.Diagnostics.Process>();
        var self = Environment.ProcessId;
        System.Diagnostics.Process[] all;
        try { all = System.Diagnostics.Process.GetProcesses(); }
        catch { return list; }

        foreach (var p in all)
        {
            var kept = false;
            try
            {
                if (p.Id == self) continue;
                var name = p.ProcessName;
                if (name.Equals("LaptopTesterPro", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("LaptopTester", StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith("LaptopTester-v", StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith("LaptopTester v", StringComparison.OrdinalIgnoreCase) ||
                    // PowerShell apply host is not matched; only real app exes
                    name.StartsWith("LaptopTester-", StringComparison.OrdinalIgnoreCase))
                {
                    list.Add(p);
                    kept = true;
                }
            }
            catch
            {
                // process exited mid-enumeration
            }
            finally
            {
                if (!kept)
                {
                    try { p.Dispose(); } catch { /* ignore */ }
                }
            }
        }

        return list;
    }

    private static string SafeProcessName(System.Diagnostics.Process p)
    {
        try { return p.ProcessName; }
        catch { return "?"; }
    }

    /// <summary>
    /// MainWindowHandle can hang forever if the target process is deadlocked.
    /// Read it on a background thread with a hard timeout.
    /// </summary>
    private static bool TryGetMainWindowHandle(System.Diagnostics.Process p, int timeoutMs, out IntPtr hwnd)
    {
        hwnd = IntPtr.Zero;
        IntPtr result = IntPtr.Zero;
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try { result = p.MainWindowHandle; }
            catch (Exception ex) { error = ex; }
        })
        {
            IsBackground = true,
            Name = "MainWindowHandleProbe"
        };

        try
        {
            thread.Start();
            if (!thread.Join(timeoutMs))
            {
                Log.Warning("MainWindowHandle timed out for pid={Pid} (treating as no UI)", p.Id);
                return false;
            }
            if (error != null) return false;
            hwnd = result;
            return hwnd != IntPtr.Zero;
        }
        catch
        {
            return false;
        }
    }

    private void OnLanguageChanged(string langCode)
    {
        var dispatcher = Current?.Dispatcher;
        if (dispatcher == null || dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished)
            return;

        void Apply()
        {
            CultureFallback.ApplyLocale(langCode);
            LoadLanguageResources(langCode);
        }

        if (dispatcher.CheckAccess()) Apply();
        else dispatcher.BeginInvoke(Apply);
    }

    private void LoadLanguageResources(string langCode)
    {
        try
        {
            var resourceFile = langCode == "en" ? "Resources/Strings.en.xaml" : "Resources/Strings.vi.xaml";
            var targetUri = new Uri($"pack://application:,,,/{resourceFile}", UriKind.Absolute);

            var mergedDicts = Current.Resources.MergedDictionaries;
            ResourceDictionary? oldStringsDict = null;
            int oldIndex = -1;

            for (int i = 0; i < mergedDicts.Count; i++)
            {
                var dict = mergedDicts[i];
                if (dict.Source != null && dict.Source.OriginalString.Contains("Strings.", StringComparison.OrdinalIgnoreCase))
                {
                    oldStringsDict = dict;
                    oldIndex = i;
                    break;
                }
            }

            if (oldStringsDict?.Source != null &&
                oldStringsDict.Source.OriginalString.EndsWith(resourceFile, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            // Load and swap the dictionary in MergedDictionaries; WPF propagates DynamicResource updates automatically
            // without copying 2,800+ keys one by one into Current.Resources.
            var newDict = new ResourceDictionary { Source = targetUri };

            if (oldStringsDict != null && oldIndex >= 0)
            {
                mergedDicts.RemoveAt(oldIndex);
                mergedDicts.Insert(oldIndex, newDict);
            }
            else
            {
                mergedDicts.Add(newDict);
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "LoadLanguageResources failed for {LangCode}", langCode);
        }
    }

    private static void MaybeShowWhatsNew()
    {
        var settings = Services.GetService<ISettingsService>();
        if (settings == null) return;
        // Don't interrupt first-run onboarding
        if (settings.Settings.ShowOnboarding) return;

        var current = UpdateService.CurrentVersion;
        Views.WhatsNewDialog.ShowIfNeeded(
            current,
            settings.Settings.LastSeenVersion ?? "",
            onDismissed: () =>
            {
                settings.Settings.LastSeenVersion = current;
                settings.Save();
            });
    }

    private static async Task CheckForUpdatesAsync(CancellationToken ct)
    {
        try
        {
            await Task.Delay(2500, ct); // Let main UI settle before update check
            ct.ThrowIfCancellationRequested();

            var updateService = new UpdateService();
            var result = await updateService.CheckForUpdateAsync();
            if (ct.IsCancellationRequested)
                return;

            Log.Information("Update check: HasUpdate={HasUpdate}, Force={Force}, Error={Error}",
                result.HasUpdate, result.ForceUpdate, result.ErrorMessage ?? "none");

            if (!result.HasUpdate || result.LatestVersion == null)
                return;

            Log.Information("Update available: {Version} ({VersionCode}) — starting auto-apply",
                result.LatestVersion.Version, result.LatestVersion.VersionCode);

            var dispatcher = Current?.Dispatcher;
            if (dispatcher == null || dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished)
                return;

            // Show update confirmation dialog; user confirms before downloading/applying.
            await dispatcher.InvokeAsync(() =>
            {
                if (ct.IsCancellationRequested || dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished)
                    return;

                try
                {
                    var mainWindow = Current?.MainWindow;
                    if (mainWindow is not { IsLoaded: true })
                        return;

                    var dialog = new Views.UpdateDialog(result.LatestVersion, forceUpdate: result.ForceUpdate)
                    {
                        Owner = mainWindow,
                        Topmost = true
                    };
                    dialog.ShowDialog();
                }
                catch (Exception dialogEx)
                {
                    Log.Error(dialogEx, "Auto-update dialog error");
                }
            });
        }
        catch (OperationCanceledException)
        {
            // App exiting while startup update check was pending
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Update check failed");
        }
    }

    private static void ConfigureServices(IServiceCollection services)
    {
        // Registration grouped by domain — see Extensions/ServiceCollectionExtensions.cs
        // Note: Order matters — AppServices (Localization, Settings) must come before Advisor/AI
        services
            .AddAppServices()          // Settings, History, Localization, QuickTestNav
            .AddHardwareServices()     // WMI, Hardware, AntiFake, Temperature, Stress, CPU Throttle
            .AddInputDeviceServices()  // Keyboard, Touchpad
            .AddAudioCameraServices()  // Speaker, Mic, Camera
            .AddDisplayServices()      // Display
            .AddConnectivityServices() // WiFi, Bluetooth, USB
            .AddStoragePowerServices() // Storage, Battery, Charger
            .AddBenchmarkReportServices() // Benchmark, Report (requires Localization)
            .AddLicenseServices()      // LicenseCheck, Evaluation
            .AddAdvisorServices()      // ExpertAdvisor, HardwareRef, AI (requires Settings+Localization)
            .AddWorkflowServices()     // Workflow, GameCompatibility
            .AddViewModels();          // All ViewModels (requires all services above)
    }

// Audit 2026-08: app-locale -> thread culture bridge (fallback "vi").
internal static class CultureFallback
{
    public static void ApplyLocale(string lang)
    {
        var culture = lang == "en"
            ? new System.Globalization.CultureInfo("en-US")
            : new System.Globalization.CultureInfo("vi-VN");
        System.Globalization.CultureInfo.CurrentCulture = culture;
        System.Globalization.CultureInfo.CurrentUICulture = culture;
        System.Threading.Thread.CurrentThread.CurrentCulture = culture;
        System.Threading.Thread.CurrentThread.CurrentUICulture = culture;
    }
}

}
