using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Media.Imaging;

namespace LaptopTesterPro.UI.ViewModels;

public partial class CameraTestViewModel : ObservableObject, IDisposable
{
    private readonly ICameraService? _cameraService;
    private readonly ISpeakerTestService? _speakerService;
    private readonly ILocalizationService? _localization;
    private readonly IQuickTestNavigationService? _quickTestNav;
    private CancellationTokenSource? _cts;
    private int _frameRenderPending;
    private bool _disposed;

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
            _cameraService.FrameCaptured += OnFrameCaptured;
            
            // Kết nối speaker service để phát âm thanh cảnh báo
            if (_cameraService is CameraTestService cameraTestService && _speakerService != null)
            {
                cameraTestService.SetSpeakerService(_speakerService);
                cameraTestService.ObstructionDetected += OnObstructionDetected;
            }
        }
        
        // Auto-detect cameras when ViewModel is created (runs async, won't block)
        _ = InitializeAsync();
        OnPropertyChanged(nameof(IsInQuickTestMode));
    }

    private void OnObstructionDetected(object? sender, bool isObstructed)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher == null) return;

        dispatcher.BeginInvoke(() =>
        {
            if (!IsCameraActive) return;
            ObstructionDetected = isObstructed;
            if (isObstructed)
            {
                ObstructionStatus = $"⚠ {L("camera.obstructionFound")}";
                ObstructionStatusColor = "Error";
                Brightness = 0.1;
                StatusMessage = $"⚠ {L("camera.cameraBlocked")}";
                ShowTestResult = true;
            }
        });
    }

    private async Task InitializeAsync()
    {
        await Task.Delay(100); // Small delay to let UI render first
        await DetectCamerasAsync();
    }

    private void OnFrameCaptured(object? sender, byte[] frameData)
    {
        if (_disposed || !IsCameraActive) return;
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher == null) return;
        if (Interlocked.CompareExchange(ref _frameRenderPending, 1, 0) != 0) return;

        try
        {
            dispatcher.BeginInvoke(() =>
            {
                try
                {
                    if (_disposed || !IsCameraActive) return;
                    PreviewImage = BytesToBitmapImage(frameData);

                    // Update live FPS from service
                    if (_cameraService is CameraTestService cts && cts.CurrentFps > 0)
                    {
                        CameraFps = $"{cts.CurrentFps:F0} FPS";
                    }
                    
                    // Auto-detect obstruction every frame
                    if (IsCameraActive && _cameraService != null)
                    {
                        _ = AutoCheckObstructionAsync(frameData);
                    }
                }
                catch (Exception ex) { Serilog.Log.Debug(ex, "[Camera] Frame processing failed"); }
                finally { Interlocked.Exchange(ref _frameRenderPending, 0); }
            });
        }
        catch
        {
            Interlocked.Exchange(ref _frameRenderPending, 0);
        }
    }

    private DateTime _lastObstructionCheck = DateTime.MinValue;
    private bool _hasCheckedObstruction = false;
    
    private async Task AutoCheckObstructionAsync(byte[] frameData)
    {
        // Only check every 2 seconds to avoid spam
        if ((DateTime.Now - _lastObstructionCheck).TotalSeconds < 2) return;
        _lastObstructionCheck = DateTime.Now;
        
        try
        {
            if (_cameraService != null)
            {
                var isObstructed = await _cameraService.AnalyzeFrameForObstructionAsync(frameData);
                
                if (isObstructed != ObstructionDetected || !_hasCheckedObstruction)
                {
                    _hasCheckedObstruction = true;
                    ObstructionDetected = isObstructed;
                    if (isObstructed)
                    {
                        ObstructionStatus = $"⚠ {L("camera.obstructionFound")}";
                        ObstructionStatusColor = "Error";
                        Brightness = 0.1;
                        ShowTestResult = true;
                    }
                    else
                    {
                        ObstructionStatus = $"✓ {L("camera.noObstruction")}";
                        ObstructionStatusColor = "Success";
                        Brightness = 0.7;
                    }
                }
            }
        }
        catch (Exception ex) { Serilog.Log.Debug(ex, "[Camera] Auto obstruction check failed"); }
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
        try
        {
            AvailableCameras.Clear();
            StatusMessage = L("camera.searching");

            if (_cameraService == null)
            {
                CameraDetected = false;
                CameraName = string.Format(L("common.serviceUnavailable"), "Camera");
                StatusMessage = string.Format(L("common.serviceUnavailable"), "Camera");
                return;
            }

            // Run with timeout to prevent hanging
            var detectTask = _cameraService.GetCamerasAsync();
            var completed = await Task.WhenAny(detectTask, Task.Delay(5000));
            
            List<CameraInfo> cameras;
            if (completed == detectTask)
            {
                cameras = await detectTask;
            }
            else
            {
                // Timeout - add default camera
                cameras = new List<CameraInfo> { new CameraInfo(L("common.defaultCamera"), "0", true) };
            }
            
            foreach (var camera in cameras)
            {
                AvailableCameras.Add(camera);
            }

            if (cameras.Count > 0)
            {
                SelectedCamera = cameras[0];
                CameraDetected = true;
                CameraName = cameras[0].DeviceName;
                HasMultipleCameras = cameras.Count > 1;
                StatusMessage = string.Format(L("camera.foundCameras"), cameras.Count);
            }
            else
            {
                CameraDetected = false;
                CameraName = L("camera.noCameraFound");
                StatusMessage = $"⚠ {L("camera.noCameraWarning")}";
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"{L("common.error")}: {ex.Message}";
            CameraDetected = false;
            // Add default camera anyway
            if (AvailableCameras.Count == 0)
            {
                AvailableCameras.Add(new CameraInfo(L("common.defaultCamera"), "0", true));
                SelectedCamera = AvailableCameras[0];
                CameraDetected = true;
                CameraName = L("common.defaultCamera");
            }
        }
    }

    [RelayCommand]
    private async Task StartCameraAsync()
    {
        if (!CameraDetected)
        {
            StatusMessage = $"⚠ {L("camera.noCameraFound")}!";
            return;
        }

        if (_cameraService == null)
        {
            StatusMessage = string.Format(L("common.serviceUnavailable"), "Camera");
            return;
        }

        StatusMessage = L("camera.starting");
        var cts = new CancellationTokenSource();
        var oldCts = Interlocked.Exchange(ref _cts, cts);
        oldCts?.Cancel();
        oldCts?.Dispose();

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
            
            if (success && !cts.IsCancellationRequested)
            {
                IsCameraActive = true;
                CameraButtonText = L("camera.stopBtn");
                
                var resolution = _cameraService.GetResolution();
                CameraResolution = $"{resolution.Width} x {resolution.Height}";
                ResolutionLabel = GetResolutionLabel(resolution.Width, resolution.Height);
                CameraFps = "30 FPS"; // Default webcam FPS
                CameraInterface = DetectCameraInterface(CameraName);
                StatusMessage = L("camera.active");
            }
            else if (!cts.IsCancellationRequested)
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
    }

    [RelayCommand]
    private async Task StopCameraAsync()
    {
        var cts = Interlocked.Exchange(ref _cts, null);
        cts?.Cancel();
        cts?.Dispose();
        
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
        var cts = Interlocked.Exchange(ref _cts, null);
        cts?.Cancel();
        cts?.Dispose();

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

        void ResetUi()
        {
            IsCameraActive = false;
            PreviewImage = null;
            CameraButtonText = L("camera.startBtn");
            StatusMessage = L("camera.stopped");
        }

        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher != null && !dispatcher.CheckAccess())
            await dispatcher.InvokeAsync(ResetUi);
        else
            ResetUi();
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
                Brightness = 0.1;
            }
            else
            {
                ObstructionStatus = $"✓ {L("camera.noObstruction")}";
                ObstructionStatusColor = "Success";
                Brightness = 0.7;
            }

            ShowTestResult = true;
            StatusMessage = ObstructionStatus;
        }
        catch (Exception ex)
        {
            StatusMessage = $"{L("common.error")}: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task RunFullTestAsync()
    {
        if (!CameraDetected)
        {
            StatusMessage = $"⚠ {L("camera.noCameraToTest")}";
            return;
        }

        StatusMessage = L("camera.runningFullTest");

        // Start camera if not active
        if (!IsCameraActive)
        {
            await StartCameraAsync();
            await Task.Delay(500);
        }

        // Check obstruction
        await CheckObstructionAsync();
        await Task.Delay(500);

        // Capture test image
        await CaptureImageAsync();

        // Analyze frame quality
        if (_cameraService is CameraTestService camService)
        {
            try
            {
                var frameData = await _cameraService!.CaptureFrameAsync();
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

        if (ObstructionDetected)
        {
            StatusMessage = $"⚠ {L("camera.hasIssueObstruction")}";
            TestResultsStore.Instance.UpdateResult(TestNames.Camera, TestStatus.Failed, L("camera.obstructionDetected"));
        }
        else if (Brightness < 0.3)
        {
            StatusMessage = $"⚠ {L("camera.hasIssueDark")}";
            TestResultsStore.Instance.UpdateResult(TestNames.Camera, TestStatus.Warning, L("camera.imageTooDark"));
        }
        else
        {
            StatusMessage = $"✓ {L("camera.working")}";
            var qualityInfo = FrameSharpness > 0 ? $" | Sharp: {FrameSharpness:F0}" : "";
            TestResultsStore.Instance.UpdateResult(TestNames.Camera, TestStatus.Passed, 
                $"{CameraResolution} | {CameraFps}{qualityInfo}");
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
        _quickTestNav?.ReportTestResult(new QuickTestResult
        {
            TestType = QuickTestType.Camera,
            Passed = true,
            Message = L("quickTest.cameraGood")
        });
    }
    
    [RelayCommand]
    private void ConfirmFailed()
    {
        _quickTestNav?.ReportTestResult(new QuickTestResult
        {
            TestType = QuickTestType.Camera,
            Passed = false,
            Message = ObstructionDetected ? L("quickTest.cameraBlocked") : L("quickTest.hasIssue")
        });
    }
    
    [RelayCommand]
    private void SkipTest()
    {
        _quickTestNav?.ReportTestResult(new QuickTestResult
        {
            TestType = QuickTestType.Camera,
            Skipped = true,
            Message = L("quickTest.skip")
        });
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        var cts = Interlocked.Exchange(ref _cts, null);
        cts?.Cancel();
        cts?.Dispose();
        
        if (_cameraService != null)
        {
            _cameraService.FrameCaptured -= OnFrameCaptured;
            
            if (_cameraService is CameraTestService cameraTestService)
            {
                cameraTestService.ObstructionDetected -= OnObstructionDetected;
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
