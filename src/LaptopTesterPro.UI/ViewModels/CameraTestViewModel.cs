using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace LaptopTesterPro.UI.ViewModels;

public partial class CameraTestViewModel : ObservableObject, IDisposable
{
    private readonly ICameraService? _cameraService;
    private readonly ISpeakerTestService? _speakerService;
    private readonly ILocalizationService? _localization;
    private readonly IQuickTestNavigationService? _quickTestNav;
    private CancellationTokenSource? _cts;
    private readonly SemaphoreSlim _detectLock = new(1, 1);
    private int _frameRenderPending;
    private WriteableBitmap? _previewBitmap;
    private int _isStarting;
    private int _isRunningFullTest;
    private volatile bool _deactivated;
    private bool _disposed;
    private MissingDriverDevice? _missingDriver;
    internal Func<MissingDriverDevice?>? MissingDriverLookup { get; set; }

    private string L(string key) => _localization?.Get(key) ?? key;

    [ObservableProperty]
    private bool _isCameraActive;

    [ObservableProperty]
    private string _cameraName = "";

    [ObservableProperty]
    private string _cameraResolution = "---";

    [ObservableProperty]
    private string _resolutionLabel = "";

    [ObservableProperty]
    private string _cameraFps = "---";

    [ObservableProperty]
    private string _cameraInterface = "---";

    [ObservableProperty]
    private bool _cameraDetected;

    [ObservableProperty]
    private bool _obstructionDetected;

    [ObservableProperty]
    private string _obstructionStatus = "";

    [ObservableProperty]
    private string _obstructionStatusColor = "TextMuted";

    [ObservableProperty]
    private BitmapSource? _previewImage;

    [ObservableProperty]
    private BitmapSource? _capturedImage;

    [ObservableProperty]
    private bool _hasCapturedImage;

    [ObservableProperty]
    private string _statusMessage = "";

    [ObservableProperty]
    private double _brightness;

    [ObservableProperty]
    private CameraInfo? _selectedCamera;

    [ObservableProperty]
    private bool _hasMultipleCameras;

    [ObservableProperty]
    private bool _showTestResult;

    [ObservableProperty]
    private string _cameraButtonText = "";

    [ObservableProperty]
    private bool _obstructionAlertEnabled = true;

    // Frame quality metrics
    [ObservableProperty]
    private double _frameNoise;

    [ObservableProperty]
    private double _frameSharpness;

    public ObservableCollection<CameraInfo> AvailableCameras { get; } = new();
    
    // Quick Test Mode
    public bool IsInQuickTestMode => _quickTestNav?.IsInQuickTestMode == true && _quickTestNav?.CurrentTestType == QuickTestType.Camera;

    public CameraTestViewModel() : this(null, null, null, null) { }

    public CameraTestViewModel(ICameraService? cameraService, ISpeakerTestService? speakerService = null, ILocalizationService? localization = null, IQuickTestNavigationService? quickTestNav = null)
    {
        _cameraService = cameraService;
        _speakerService = speakerService;
        _localization = localization;
        _quickTestNav = quickTestNav;
        
        // Initialize localized strings
        CameraName = L("camera.loading");
        ObstructionStatus = L("camera.notChecked");
        StatusMessage = L("camera.startPrompt");
        CameraButtonText = L("camera.startBtn");
        
        if (_cameraService != null)
        {
            _cameraService.RawFrameCaptured += OnRawFrameCaptured;
            
            // Kết nối speaker service để phát âm thanh cảnh báo
            if (_cameraService is CameraTestService cameraTestService)
            {
                if (_speakerService != null)
                {
                    cameraTestService.SetSpeakerService(_speakerService);
                }
                cameraTestService.ObstructionDetected += OnObstructionDetected;
                cameraTestService.PreviewError += OnPreviewError;
            }
        }
        
        // Auto-detect cameras when ViewModel is created (runs async, won't block)
        _ = InitializeAsync();
        OnPropertyChanged(nameof(IsInQuickTestMode));
    }

    private static void CancelSafe(CancellationTokenSource? cts)
    {
        if (cts == null) return;
        try { cts.Cancel(); }
        catch (ObjectDisposedException) { }
    }

    private Task RunOnUiAsync(Action action)
    {
        if (_disposed) return Task.CompletedTask;
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher != null &&
            !dispatcher.HasShutdownStarted &&
            !dispatcher.HasShutdownFinished &&
            !dispatcher.CheckAccess())
        {
            return dispatcher.InvokeAsync(() =>
            {
                if (!_disposed) action();
            }).Task;
        }

        if (dispatcher == null || dispatcher.CheckAccess())
            action();
        return Task.CompletedTask;
    }

    private void OnObstructionDetected(object? sender, bool isObstructed)
    {
        if (_disposed || !IsCameraActive) return;

        void Apply()
        {
            if (_disposed || !IsCameraActive) return;
            ObstructionDetected = isObstructed;
            if (isObstructed)
            {
                ObstructionStatus = $"⚠ {L("camera.obstructionFound")}";
                ObstructionStatusColor = "Error";
                Brightness = 25.0;
                StatusMessage = $"⚠ {L("camera.cameraBlocked")}";
                ShowTestResult = true;
            }
        }

        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher != null &&
            !dispatcher.HasShutdownStarted &&
            !dispatcher.HasShutdownFinished &&
            !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(Apply);
        }
        else if (dispatcher == null || dispatcher.CheckAccess())
        {
            Apply();
        }
    }

    private async Task InitializeAsync()
    {
        await Task.Delay(100); // Small delay to let UI render first
        if (_disposed) return;
        await DetectCamerasAsync();
    }

    private void OnRawFrameCaptured(object? sender, CameraRawFrame frame)
    {
        if (_disposed || !IsCameraActive) return;
        if (frame.BgraPixels == null || frame.Width <= 0 || frame.Height <= 0 || frame.Stride < frame.Width * 4)
            return;

        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher == null || dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished) return;
        if (Interlocked.CompareExchange(ref _frameRenderPending, 1, 0) != 0) return;

        try
        {
            dispatcher.BeginInvoke(() =>
            {
                try
                {
                    if (_disposed || !IsCameraActive) return;

                    if (_previewBitmap == null ||
                        _previewBitmap.PixelWidth != frame.Width ||
                        _previewBitmap.PixelHeight != frame.Height)
                    {
                        _previewBitmap = new WriteableBitmap(
                            frame.Width, frame.Height, 96, 96, PixelFormats.Bgra32, null);
                        PreviewImage = _previewBitmap;
                    }
                    else if (!ReferenceEquals(PreviewImage, _previewBitmap))
                    {
                        PreviewImage = _previewBitmap;
                    }

                    _previewBitmap.WritePixels(
                        new Int32Rect(0, 0, frame.Width, frame.Height),
                        frame.BgraPixels,
                        frame.Stride,
                        0);

                    if (_cameraService is CameraTestService cts && cts.CurrentFps > 0)
                    {
                        CameraFps = $"{cts.CurrentFps:F0} FPS";
                    }

                    if (IsCameraActive && _cameraService is CameraTestService svc)
                    {
                        AutoCheckRawObstruction(svc, frame);
                    }
                }
                catch (Exception ex) { Serilog.Log.Debug(ex, "[Camera] Raw frame render failed"); }
                finally { Interlocked.Exchange(ref _frameRenderPending, 0); }
            });
        }
        catch
        {
            Interlocked.Exchange(ref _frameRenderPending, 0);
        }
    }

    private void OnPreviewError(object? sender, string errorMessage)
    {
        if (_disposed) return;

        void Apply()
        {
            if (_disposed) return;
            IsCameraActive = false;
            PreviewImage = null;
            _previewBitmap = null;
            CameraButtonText = L("camera.startBtn");
            StatusMessage = $"⚠ {L("camera.cannotOpen")}";
        }

        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher != null &&
            !dispatcher.HasShutdownStarted &&
            !dispatcher.HasShutdownFinished &&
            !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(Apply);
        }
        else if (dispatcher == null || dispatcher.CheckAccess())
        {
            Apply();
        }
    }

    private DateTime _lastObstructionCheck = DateTime.MinValue;
    private bool _hasCheckedObstruction = false;

    private void AutoCheckRawObstruction(CameraTestService svc, CameraRawFrame frame)
    {
        if (_disposed || !IsCameraActive) return;
        if ((DateTime.Now - _lastObstructionCheck).TotalSeconds < 2) return;
        _lastObstructionCheck = DateTime.Now;

        try
        {
            var isObstructed = svc.AnalyzeFrameForObstruction(frame);
            ApplyObstructionState(isObstructed);
        }
        catch (Exception ex) { Serilog.Log.Debug(ex, "[Camera] Auto raw obstruction check failed"); }
    }

    private void ApplyObstructionState(bool isObstructed)
    {
        if (isObstructed != ObstructionDetected || !_hasCheckedObstruction)
        {
            _hasCheckedObstruction = true;
            ObstructionDetected = isObstructed;
            if (isObstructed)
            {
                ObstructionStatus = $"⚠ {L("camera.obstructionFound")}";
                ObstructionStatusColor = "Error";
                Brightness = 25.0;
                ShowTestResult = true;
            }
            else
            {
                ObstructionStatus = $"✓ {L("camera.noObstruction")}";
                ObstructionStatusColor = "Success";
                Brightness = 180.0;
            }
        }
    }

    private static BitmapImage? BytesToBitmapImage(byte[] bytes)
    {
        if (bytes == null || bytes.Length == 0) return null;

        var image = new BitmapImage();
        using var ms = new MemoryStream(bytes);
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = ms;
        image.EndInit();
        image.Freeze();
        return image;
    }

    private async Task DetectCamerasAsync()
    {
        if (_disposed) return;
        try { await _detectLock.WaitAsync(); }
        catch (ObjectDisposedException) { return; }

        try
        {
            if (_disposed) return;
            await RunOnUiAsync(() =>
            {
                AvailableCameras.Clear();
                StatusMessage = L("camera.searching");
            });

            if (_cameraService == null)
            {
                CameraDetected = false;
                CameraName = string.Format(L("common.serviceUnavailable"), "Camera");
                StatusMessage = string.Format(L("common.serviceUnavailable"), "Camera");
                return;
            }

            // Run with timeout to prevent hanging
            using var timeoutCts = new CancellationTokenSource();
            var detectTask = _cameraService.GetCamerasAsync(timeoutCts.Token);
            var completed = await Task.WhenAny(detectTask, Task.Delay(5000));
            
            List<CameraInfo> cameras;
            if (completed == detectTask)
            {
                cameras = await detectTask;
            }
            else
            {
                timeoutCts.Cancel();
                _ = detectTask.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
                cameras = new List<CameraInfo>();
            }

            if (_disposed) return;

            MissingDriverDevice? missingDriver = cameras.Count == 0
                ? (MissingDriverLookup?.Invoke() ?? (_cameraService as CameraTestService)?.LastMissingDriver)
                : null;

            await RunOnUiAsync(() =>
            {
                AvailableCameras.Clear();
                foreach (var camera in cameras)
                {
                    AvailableCameras.Add(camera);
                }

                if (cameras.Count > 0)
                {
                    _missingDriver = null;
                    SelectedCamera = cameras[0];
                    CameraDetected = true;
                    CameraName = cameras[0].DeviceName;
                    HasMultipleCameras = cameras.Count > 1;
                    StatusMessage = string.Format(L("camera.foundCameras"), cameras.Count);
                }
                else
                {
                    _missingDriver = missingDriver;
                    SelectedCamera = null;
                    CameraDetected = false;
                    HasMultipleCameras = false;
                    if (missingDriver != null)
                    {
                        CameraName = $"{missingDriver.DeviceName} ({L("common.noDriver")})";
                        CameraInterface = L("common.noDriver");
                        ObstructionStatus = $"⚠ {L("camera.noDriverShort")}";
                        ObstructionStatusColor = "Warning";
                        StatusMessage = $"⚠ {string.Format(L("camera.noDriverWarning"), missingDriver.DeviceName, missingDriver.ErrorCode)}";
                    }
                    else
                    {
                        CameraName = L("camera.noCameraFound");
                        StatusMessage = $"⚠ {L("camera.noCameraWarning")}";
                    }
                }
            });
        }
        catch (Exception ex)
        {
            await RunOnUiAsync(() =>
            {
                StatusMessage = $"{L("common.error")}: {ex.Message}";
                SelectedCamera = null;
                CameraDetected = false;
                HasMultipleCameras = false;
                CameraName = L("camera.noCameraFound");
            });
        }
        finally
        {
            try { _detectLock.Release(); } catch (ObjectDisposedException) { }
        }
    }

    [RelayCommand]
    private async Task StartCameraAsync()
    {
        if (_disposed) return;
        if (!CameraDetected)
        {
            StatusMessage = _missingDriver != null
                ? $"⚠ {string.Format(L("camera.noDriverWarning"), _missingDriver.DeviceName, _missingDriver.ErrorCode)}"
                : $"⚠ {L("camera.noCameraFound")}!";
            return;
        }

        if (_cameraService == null)
        {
            StatusMessage = string.Format(L("common.serviceUnavailable"), "Camera");
            return;
        }

        if (IsCameraActive || Interlocked.CompareExchange(ref _isStarting, 1, 0) != 0)
            return;

        _deactivated = false;
        StatusMessage = L("camera.starting");
        var cts = new CancellationTokenSource();
        var oldCts = Interlocked.Exchange(ref _cts, cts);
        CancelSafe(oldCts);

        try
        {
            // Get camera index from selected camera
            var cameraIndex = AvailableCameras.IndexOf(SelectedCamera!);
            if (cameraIndex < 0) cameraIndex = 0;

            // Run with timeout
            var startTask = _cameraService.StartPreviewAsync(cameraIndex, cts.Token);
            var completed = await Task.WhenAny(startTask, Task.Delay(8000, cts.Token));
            
            bool success = false;
            if (completed == startTask)
            {
                success = await startTask;
            }
            else
            {
                cts.Cancel();
                _ = startTask.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
                try { await _cameraService.StopPreviewAsync(); } catch { }
            }
            
            if (success && !cts.IsCancellationRequested && !_deactivated && !_disposed)
            {
                _lastObstructionCheck = DateTime.MinValue;
                _hasCheckedObstruction = false;
                IsCameraActive = true;
                CameraButtonText = L("camera.stopBtn");
                
                var resolution = _cameraService.GetResolution();
                CameraResolution = $"{resolution.Width} x {resolution.Height}";
                ResolutionLabel = GetResolutionLabel(resolution.Width, resolution.Height);
                CameraFps = "30 FPS"; // Default webcam FPS
                CameraInterface = DetectCameraInterface(CameraName);
                StatusMessage = L("camera.active");
            }
            else if (!cts.IsCancellationRequested && !_deactivated && !_disposed)
            {
                StatusMessage = $"⚠ {L("camera.cannotOpen")}";
            }
        }
        catch (OperationCanceledException)
        {
            StatusMessage = L("camera.cancelled");
        }
        catch (Exception ex)
        {
            StatusMessage = $"{L("common.error")}: {ex.Message}";
        }
        finally
        {
            Interlocked.Exchange(ref _isStarting, 0);
            Interlocked.CompareExchange(ref _cts, null, cts);
            cts.Dispose();
        }
    }

    [RelayCommand]
    private async Task StopCameraAsync()
    {
        var cts = Interlocked.Exchange(ref _cts, null);
        CancelSafe(cts);
        
        if (_cameraService != null)
        {
            try
            {
                await _cameraService.StopPreviewAsync();
            }
            catch (Exception ex)
            {
                Serilog.Log.Debug(ex, "[Camera] StopPreview failed");
            }
        }

        IsCameraActive = false;
        CameraButtonText = L("camera.startBtn");
        PreviewImage = null;
        _previewBitmap = null;
        CapturedImage = null;
        HasCapturedImage = false;
        StatusMessage = L("camera.stopped");
    }

    /// <summary>
    /// Stops active camera preview and resets preview UI when leaving the view or modal,
    /// preserving event subscriptions for Singleton reuse.
    /// </summary>
    public async Task DeactivateAsync()
    {
        _deactivated = true;
        var cts = Interlocked.Exchange(ref _cts, null);
        CancelSafe(cts);

        if (_cameraService != null)
        {
            try
            {
                await _cameraService.StopPreviewAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Serilog.Log.Debug(ex, "[Camera] Deactivate StopPreview failed");
            }
        }

        await RunOnUiAsync(() =>
        {
            IsCameraActive = false;
            PreviewImage = null;
            _previewBitmap = null;
            CameraButtonText = L("camera.startBtn");
            StatusMessage = L("camera.stopped");
        });
    }

    [RelayCommand]
    private async Task CaptureImageAsync()
    {
        if (!IsCameraActive) return;

        StatusMessage = L("camera.capturing");

        try
        {
            if (_cameraService == null)
            {
                StatusMessage = string.Format(L("common.serviceUnavailable"), "Camera");
                return;
            }

            var frameData = await _cameraService.CaptureFrameAsync();
            if (frameData != null)
            {
                CapturedImage = BytesToBitmapImage(frameData);
                HasCapturedImage = true;
                StatusMessage = $"📸 {L("camera.captureSuccess")}";
            }
            else
            {
                StatusMessage = $"⚠ {L("camera.captureFailed")}";
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"{L("common.error")}: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task CheckObstructionAsync()
    {
        // Phải bật camera trước khi kiểm tra vật cản
        if (!IsCameraActive)
        {
            StatusMessage = $"⚠ {L("camera.turnOnFirst")}";
            return;
        }

        StatusMessage = L("camera.checkingObstruction");

        try
        {
            if (_cameraService == null)
            {
                StatusMessage = string.Format(L("common.serviceUnavailable"), "Camera");
                return;
            }

            // Chụp frame hiện tại để phân tích
            var frameData = await _cameraService.CaptureFrameAsync();
            if (frameData != null && frameData.Length > 0)
            {
                ObstructionDetected = await _cameraService.AnalyzeFrameForObstructionAsync(frameData);
            }
            else
            {
                StatusMessage = $"⚠ {L("camera.cannotCapture")}";
                return;
            }

            if (ObstructionDetected)
            {
                ObstructionStatus = $"⚠ {L("camera.obstructionFound")}";
                ObstructionStatusColor = "Error";
                Brightness = 25.0;
            }
            else
            {
                ObstructionStatus = $"✓ {L("camera.noObstruction")}";
                ObstructionStatusColor = "Success";
                Brightness = 180.0;
            }

            ShowTestResult = true;
            StatusMessage = ObstructionStatus;
        }
        catch (Exception ex)
        {
            StatusMessage = $"{L("common.error")}: {ex.Message}";
        }
    }

    private CrossVerificationResult BuildAndRecordCameraResult(
        TestStatus status,
        string details,
        bool frameCaptured,
        bool? privacyBlockedOverride = null)
    {
        var privacyBlocked = privacyBlockedOverride ?? WindowsPrivacyProbe.IsCameraPrivacyBlocked();
        TestResultsStore.Instance.UpdateContext(ctx => ctx.CameraPrivacyBlocked = privacyBlocked);
        var missing = _missingDriver ?? MissingDriverLookup?.Invoke() ?? (_cameraService as CameraTestService)?.LastMissingDriver;
        var camVer = PerTestCrossVerifier.VerifyCamera(
            cameraDetected: CameraDetected,
            privacyBlocked: privacyBlocked,
            missingDriver: missing,
            frameCaptured: frameCaptured);
        TestResultsStore.Instance.UpdateResult(TestNames.Camera, status, details, TestSource.Manual, camVer);
        return camVer;
    }

    [RelayCommand]
    private async Task RunFullTestAsync()
    {
        if (_disposed) return;

        if (!CameraDetected)
        {
            var privacyBlocked = WindowsPrivacyProbe.IsCameraPrivacyBlocked();
            var missing = _missingDriver ?? MissingDriverLookup?.Invoke() ?? (_cameraService as CameraTestService)?.LastMissingDriver;
            if (privacyBlocked)
            {
                StatusMessage = $"⚠ {L("crossCheck.ct04.rootCause.title")}";
                BuildAndRecordCameraResult(TestStatus.Warning, L("crossCheck.ct04.rootCause.title"), frameCaptured: false, privacyBlocked);
            }
            else if (missing != null)
            {
                StatusMessage = $"⚠ {string.Format(L("camera.noDriverWarning"), missing.DeviceName, missing.ErrorCode)}";
                BuildAndRecordCameraResult(TestStatus.Warning, $"{missing.DeviceName} (Code {missing.ErrorCode})", frameCaptured: false, privacyBlocked);
            }
            else
            {
                StatusMessage = $"⚠ {L("camera.noCameraToTest")}";
                BuildAndRecordCameraResult(TestStatus.Failed, L("camera.noCameraFound"), frameCaptured: false, privacyBlocked);
            }
            return;
        }

        if (Interlocked.CompareExchange(ref _isRunningFullTest, 1, 0) != 0)
            return;

        _deactivated = false;

        try
        {
            StatusMessage = L("camera.runningFullTest");

            // Start camera if not active
            if (!IsCameraActive)
            {
                await StartCameraAsync();
                if (_deactivated || _disposed) return;
                if (!IsCameraActive)
                {
                    var privacyBlocked = WindowsPrivacyProbe.IsCameraPrivacyBlocked();
                    var failStatus = privacyBlocked ? TestStatus.Warning : TestStatus.Failed;
                    var failDetails = privacyBlocked ? L("crossCheck.ct04.rootCause.title") : L("camera.cannotOpen");
                    BuildAndRecordCameraResult(failStatus, failDetails, frameCaptured: false, privacyBlocked);
                    return;
                }
                await Task.Delay(500);
            }

            if (_deactivated || _disposed || !IsCameraActive) return;

            // Check obstruction
            await CheckObstructionAsync();
            if (_deactivated || _disposed || !IsCameraActive) return;
            await Task.Delay(500);

            if (_deactivated || _disposed || !IsCameraActive) return;

            // Capture test image
            await CaptureImageAsync();
            if (_deactivated || _disposed || !IsCameraActive) return;

            // Analyze frame quality
            if (_cameraService is CameraTestService camService)
            {
                try
                {
                    var frameData = await _cameraService!.CaptureFrameAsync();
                    if (_deactivated || _disposed) return;
                    if (frameData != null)
                    {
                        var (noise, sharpness, brightness) = await camService.AnalyzeFrameQualityAsync(frameData);
                        FrameNoise = noise;
                        FrameSharpness = sharpness;
                        Brightness = brightness;
                    }
                }
                catch (Exception ex) { Serilog.Log.Debug(ex, "[Camera] Quality analysis failed"); }
            }

            if (_deactivated || _disposed) return;

            var privacy = WindowsPrivacyProbe.IsCameraPrivacyBlocked();
            var hasFrame = PreviewImage != null || CapturedImage != null;

            if (privacy)
            {
                StatusMessage = $"⚠ {L("crossCheck.ct04.rootCause.title")}";
                BuildAndRecordCameraResult(TestStatus.Warning, L("camera.obstructionDetected"), hasFrame, privacy);
            }
            else if (ObstructionDetected)
            {
                StatusMessage = $"⚠ {L("camera.hasIssueObstruction")}";
                BuildAndRecordCameraResult(TestStatus.Failed, L("camera.obstructionDetected"), hasFrame, privacy);
            }
            else if (Brightness < 15.0)
            {
                StatusMessage = $"⚠ {L("camera.hasIssueDark")}";
                BuildAndRecordCameraResult(TestStatus.Warning, L("camera.imageTooDark"), hasFrame, privacy);
            }
            else
            {
                StatusMessage = $"✓ {L("camera.working")}";
                var qualityInfo = FrameSharpness > 0 ? $" | Sharp: {FrameSharpness:F0}" : "";
                BuildAndRecordCameraResult(TestStatus.Passed,
                    $"{CameraResolution} | {CameraFps}{qualityInfo}", hasFrame, privacy);
            }
        }
        finally
        {
            Interlocked.Exchange(ref _isRunningFullTest, 0);
        }
    }

    [RelayCommand]
    private async Task ToggleCameraAsync()
    {
        if (IsCameraActive)
            await StopCameraAsync();
        else
            await StartCameraAsync();
    }

    [RelayCommand]
    private async Task SelectCameraAsync(CameraInfo camera)
    {
        if (IsCameraActive)
        {
            await StopCameraAsync();
        }

        SelectedCamera = camera;
        CameraName = camera.DeviceName;
        StatusMessage = string.Format(L("camera.selected"), camera.DeviceName);
    }

    [RelayCommand]
    private async Task RefreshCamerasAsync()
    {
        if (IsCameraActive)
        {
            await StopCameraAsync();
        }

        // Reset all state
        CapturedImage = null;
        HasCapturedImage = false;
        PreviewImage = null;
        _previewBitmap = null;
        ObstructionDetected = false;
        _hasCheckedObstruction = false;
        ObstructionStatus = L("camera.notChecked");
        ObstructionStatusColor = "TextMuted";
        ShowTestResult = false;
        Brightness = 0;

        StatusMessage = L("camera.searching");
        await DetectCamerasAsync();
    }
    
    [RelayCommand]
    private void ConfirmPassed()
    {
        var msg = L("quickTest.cameraGood");
        BuildAndRecordCameraResult(TestStatus.Passed, msg, frameCaptured: PreviewImage != null || CapturedImage != null);
        _quickTestNav?.ReportTestResult(new QuickTestResult
        {
            TestType = QuickTestType.Camera,
            Passed = true,
            Message = msg
        });
    }
    
    [RelayCommand]
    private void ConfirmFailed()
    {
        var msg = ObstructionDetected ? L("quickTest.cameraBlocked") : L("quickTest.hasIssue");
        var privacyBlocked = WindowsPrivacyProbe.IsCameraPrivacyBlocked();
        BuildAndRecordCameraResult(
            privacyBlocked ? TestStatus.Warning : TestStatus.Failed,
            msg,
            frameCaptured: PreviewImage != null || CapturedImage != null,
            privacyBlocked);
        _quickTestNav?.ReportTestResult(new QuickTestResult
        {
            TestType = QuickTestType.Camera,
            Passed = false,
            Message = msg
        });
    }
    
    [RelayCommand]
    private void SkipTest()
    {
        var msg = L("quickTest.skip");
        BuildAndRecordCameraResult(TestStatus.Skipped, msg, frameCaptured: PreviewImage != null || CapturedImage != null);
        _quickTestNav?.ReportTestResult(new QuickTestResult
        {
            TestType = QuickTestType.Camera,
            Skipped = true,
            Message = msg
        });
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _deactivated = true;

        var cts = Interlocked.Exchange(ref _cts, null);
        CancelSafe(cts);
        _detectLock.Dispose();
        
        if (_cameraService != null)
        {
            _cameraService.RawFrameCaptured -= OnRawFrameCaptured;
            
            if (_cameraService is CameraTestService cameraTestService)
            {
                cameraTestService.ObstructionDetected -= OnObstructionDetected;
                cameraTestService.PreviewError -= OnPreviewError;
            }
            
            // Don't await - just fire and forget to avoid deadlock
            _ = _cameraService.StopPreviewAsync();
        }
        
        GC.SuppressFinalize(this);
    }

    private static string GetResolutionLabel(int width, int height)
    {
        var pixels = width * height;
        return pixels switch
        {
            >= 8294400 => "4K UHD",      // 3840x2160+
            >= 3686400 => "QHD+",        // 2560x1440+
            >= 2073600 => "FHD",         // 1920x1080
            >= 921600 => "HD",           // 1280x720
            >= 307200 => "VGA",          // 640x480
            _ => "QVGA"
        };
    }

    private static string DetectCameraInterface(string cameraName)
    {
        var name = cameraName.ToUpperInvariant();
        if (name.Contains("USB3") || name.Contains("USB 3")) return "USB 3.0";
        if (name.Contains("USB2") || name.Contains("USB 2")) return "USB 2.0";
        if (name.Contains("INTEGRATED") || name.Contains("BUILT-IN")) return "Integrated";
        if (name.Contains("IR") || name.Contains("INFRARED")) return "IR Camera";
        return "USB 2.0"; // Default for most webcams
    }
}
