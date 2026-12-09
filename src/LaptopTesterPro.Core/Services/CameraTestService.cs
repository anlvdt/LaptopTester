using System.Diagnostics;
using System.Management;
using System.Runtime.InteropServices;
using LaptopTesterPro.Core.Models;

namespace LaptopTesterPro.Core.Services;

public class CameraTestService : ICameraService, IDisposable
{
    private object? _capture; // Use object to avoid loading OpenCvSharp at class init
    private CancellationTokenSource? _previewCts;
    private Task? _previewTask;
    private int _currentCameraIndex = -1;
    private bool _openCvAvailable = true;
    private (int Width, int Height) _resolution = (0, 0);
    private ISpeakerTestService? _speakerService;
    private readonly object _lock = new();
    private volatile bool _isDisposing = false;
    private long _previewGeneration;

    // FPS counter
    private readonly Stopwatch _fpsStopwatch = new();
    private int _frameCount;
    private double _currentFps;
    public double CurrentFps => _currentFps;

    public event EventHandler<byte[]>? FrameCaptured;
#pragma warning disable CS0067 // Event is never used - kept for future obstruction detection feature
    public event EventHandler<bool>? ObstructionDetected;
#pragma warning restore CS0067
    
    public void SetSpeakerService(ISpeakerTestService speakerService)
    {
        _speakerService = speakerService;
    }

    #region MediaFoundation P/Invoke — same API browsers use for getUserMedia
    
    // MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE = {C60AC5FE-252A-478F-A0EF-BC8FA5F7CAD3}
    private static readonly Guid MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE = 
        new("C60AC5FE-252A-478F-A0EF-BC8FA5F7CAD3");
    
    // MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_GUID = {8AC3587A-4AE7-42D8-99E0-0A6013EEF90F}
    private static readonly Guid MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_GUID = 
        new("8AC3587A-4AE7-42D8-99E0-0A6013EEF90F");
    
    // MF_DEVSOURCE_ATTRIBUTE_FRIENDLY_NAME = {60D0E559-52F8-4FA2-BBCE-ACDB34A8EC01}
    private static readonly Guid MF_DEVSOURCE_ATTRIBUTE_FRIENDLY_NAME = 
        new("60D0E559-52F8-4FA2-BBCE-ACDB34A8EC01");
    
    // MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_SYMBOLIC_LINK = {58F0AAD8-22BF-4F8A-BB3D-D2C4978C6E2F}
    private static readonly Guid MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_SYMBOLIC_LINK = 
        new("58F0AAD8-22BF-4F8A-BB3D-D2C4978C6E2F");

    [DllImport("mfplat.dll", ExactSpelling = true)]
    private static extern int MFStartup(uint version, uint flags);

    [DllImport("mfplat.dll", ExactSpelling = true)]
    private static extern int MFShutdown();

    [DllImport("mfplat.dll", ExactSpelling = true)]
    private static extern int MFCreateAttributes(out IntPtr ppMFAttributes, uint cInitialSize);

    [DllImport("mf.dll", ExactSpelling = true)]
    private static extern int MFEnumDeviceSources(IntPtr pAttributes, out IntPtr pppSourceActivate, out uint pcSourceActivate);

    // IMFAttributes GUID for QueryInterface
    private static readonly Guid IID_IMFAttributes = new("2CD2D921-C447-44A7-A13C-4ADABFC247E3");

    // IMFActivate inherits IMFAttributes (IUnknown: 0..2, IMFAttributes: 3..32):
    // IMFAttributes::GetString = vtable index 12 (0-based)
    // IMFAttributes::GetAllocatedString = vtable index 13 (0-based)
    // IMFAttributes::SetGUID = vtable index 24 (0-based)
    
    private delegate int SetGUIDDelegate(IntPtr pThis, ref Guid guidKey, ref Guid guidValue);
    private delegate int GetAllocatedStringDelegate(IntPtr pThis, ref Guid guidKey, out IntPtr ppwszValue, out uint pcchLength);

    private static List<CameraInfo> EnumerateCamerasViaMediaFoundation()
    {
        var cameras = new List<CameraInfo>();
        
        // MF_VERSION = (MF_SDK_VERSION << 16 | MF_API_VERSION) = (0x0002 << 16 | 0x0070) = 0x00020070
        const uint MF_VERSION = 0x00020070;
        int hr = MFStartup(MF_VERSION, 0);
        if (hr < 0) return cameras;

        try
        {
            hr = MFCreateAttributes(out var pAttributes, 1);
            if (hr < 0) return cameras;

            try
            {
                // Set attribute: we want video capture devices
                var setGuid = GetVtableDelegate<SetGUIDDelegate>(pAttributes, 24);
                var srcTypeKey = MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE;
                var vidCapGuid = MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_GUID;
                hr = setGuid(pAttributes, ref srcTypeKey, ref vidCapGuid);
                if (hr < 0) return cameras;

                hr = MFEnumDeviceSources(pAttributes, out var ppDevices, out var count);
                if (hr < 0 || count == 0) return cameras;

                var activates = new IntPtr[count];
                for (uint i = 0; i < count; i++)
                {
                    activates[i] = Marshal.ReadIntPtr(ppDevices, (int)(i * IntPtr.Size));
                }

                try
                {
                    for (uint i = 0; i < count; i++)
                    {
                        var pActivate = activates[i];
                        if (pActivate == IntPtr.Zero) continue;

                        // Get friendly name via IMFAttributes::GetAllocatedString (vtable index 13)
                        var getName = GetVtableDelegate<GetAllocatedStringDelegate>(pActivate, 13);
                        var nameKey = MF_DEVSOURCE_ATTRIBUTE_FRIENDLY_NAME;
                        string name = "Camera " + i;
                        
                        hr = getName(pActivate, ref nameKey, out var pName, out _);
                        if (hr >= 0 && pName != IntPtr.Zero)
                        {
                            var friendly = Marshal.PtrToStringUni(pName)?.Trim();
                            if (!string.IsNullOrEmpty(friendly))
                                name = friendly;
                            Marshal.FreeCoTaskMem(pName);
                        }

                        // Get symbolic link (device ID)
                        var linkKey = MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_SYMBOLIC_LINK;
                        string deviceId = i.ToString();
                        
                        hr = getName(pActivate, ref linkKey, out var pLink, out _);
                        if (hr >= 0 && pLink != IntPtr.Zero)
                        {
                            deviceId = Marshal.PtrToStringUni(pLink) ?? deviceId;
                            Marshal.FreeCoTaskMem(pLink);
                        }

                        cameras.Add(new CameraInfo(name, deviceId, true));
                    }
                }
                finally
                {
                    for (uint i = 0; i < count; i++)
                    {
                        if (activates[i] != IntPtr.Zero)
                            Marshal.Release(activates[i]);
                    }
                    Marshal.FreeCoTaskMem(ppDevices);
                }
            }
            finally
            {
                Marshal.Release(pAttributes);
            }
        }
        finally
        {
            MFShutdown();
        }

        return cameras;
    }
    
    private static T GetVtableDelegate<T>(IntPtr pComObj, int vtableIndex) where T : Delegate
    {
        var vtable = Marshal.ReadIntPtr(pComObj); // first pointer = vtable
        var funcPtr = Marshal.ReadIntPtr(vtable, vtableIndex * IntPtr.Size);
        return Marshal.GetDelegateForFunctionPointer<T>(funcPtr);
    }
    
    #endregion

    public async Task<List<CameraInfo>> GetCamerasAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var cameras = new List<CameraInfo>();
        var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // === Layer 1: MediaFoundation (same API that browsers use for getUserMedia) ===
        using var mfCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        mfCts.CancelAfter(TimeSpan.FromSeconds(3));
        var mfToken = mfCts.Token;

        var mfTask = Task.Run(() =>
        {
            try
            {
                mfToken.ThrowIfCancellationRequested();
                return EnumerateCamerasViaMediaFoundation();
            }
            catch (OperationCanceledException)
            {
                return new List<CameraInfo>();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"MediaFoundation enum: {ex.Message}");
                return new List<CameraInfo>();
            }
        }, mfToken);

        try
        {
            var mfCameras = await mfTask.ConfigureAwait(false);
            foreach (var cam in mfCameras)
            {
                if (seenNames.Add(cam.DeviceName))
                    cameras.Add(cam);
            }
        }
        catch (OperationCanceledException)
        {
            // Timed out / cancelled — fall through to WMI
        }

        // === Layer 2: WMI fallback (if MediaFoundation found nothing or only generic "Camera N" names) ===
        bool onlyGenericNames = cameras.Count > 0 && cameras.All(c => c.DeviceName.StartsWith("Camera ", StringComparison.OrdinalIgnoreCase));
        if (cameras.Count == 0 || onlyGenericNames)
        {
            var wmiCameras = new List<CameraInfo>();
            var wmiSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var wmiTask = Task.Run(() =>
            {
                try
                {
                    // Broad PNPClass query + name-based fallback
                    using var searcher = new ManagementObjectSearcher(
                        "SELECT Name, DeviceID, Status, PNPClass FROM Win32_PnPEntity WHERE " +
                        "PNPClass = 'Image' OR PNPClass = 'Camera' OR PNPClass = 'Media' OR PNPClass = 'Sensor'");
                    searcher.Options.Timeout = TimeSpan.FromSeconds(2);

                    foreach (var device in searcher.Get().Cast<ManagementObject>())
                    {
                        var name = device["Name"]?.ToString()?.Trim() ?? "Unknown Camera";
                        var deviceId = device["DeviceID"]?.ToString() ?? "";
                        var status = device["Status"]?.ToString() ?? "";
                        var pnpClass = device["PNPClass"]?.ToString() ?? "";
                        
                        var nameUpper = name.ToUpperInvariant();
                        if ((pnpClass == "Media" || pnpClass == "Sensor") &&
                            !nameUpper.Contains("CAMERA") && !nameUpper.Contains("WEBCAM") && 
                            !nameUpper.Contains("VIDEO") && !nameUpper.Contains("IR") &&
                            !nameUpper.Contains("CAM"))
                        {
                            continue;
                        }
                        
                        if (wmiSeen.Add(name))
                            wmiCameras.Add(new CameraInfo(name, deviceId, status == "OK"));
                    }

                    if (wmiCameras.Count == 0)
                    {
                        using var fallbackSearcher = new ManagementObjectSearcher(
                            "SELECT Name, DeviceID, Status FROM Win32_PnPEntity WHERE " +
                            "(Name LIKE '%Camera%' OR Name LIKE '%Webcam%' OR Name LIKE '%IR Camera%') AND Status = 'OK'");
                        fallbackSearcher.Options.Timeout = TimeSpan.FromSeconds(2);
                        
                        foreach (var device in fallbackSearcher.Get().Cast<ManagementObject>())
                        {
                            var name = device["Name"]?.ToString()?.Trim() ?? "Unknown Camera";
                            var deviceId = device["DeviceID"]?.ToString() ?? "";
                            if (wmiSeen.Add(name))
                                wmiCameras.Add(new CameraInfo(name, deviceId, true));
                        }
                    }
                }
                catch { /* WMI error */ }
            });

            await Task.WhenAny(wmiTask, Task.Delay(3000));
            if (wmiCameras.Count > 0)
            {
                if (onlyGenericNames)
                {
                    cameras.Clear();
                    seenNames.Clear();
                }
                foreach (var cam in wmiCameras)
                {
                    if (seenNames.Add(cam.DeviceName))
                        cameras.Add(cam);
                }
            }
        }
        
        // === Layer 3: OpenCV direct probing (last resort — tries to open camera by index) ===
        if (cameras.Count == 0 && _openCvAvailable)
        {
            try
            {
                await Task.Run(() =>
                {
                    for (int i = 0; i < 3; i++)
                    {
                        try
                        {
                            using var cap = new OpenCvSharp.VideoCapture(i);
                            if (cap.IsOpened())
                            {
                                cameras.Add(new CameraInfo($"Camera {i}", i.ToString(), true));
                            }
                            else break; // No more cameras
                        }
                        catch { break; }
                    }
                });
            }
            catch { /* OpenCV not available */ }
        }

        // Always provide at least one entry so user can attempt to test
        if (cameras.Count == 0)
        {
            cameras.Add(new CameraInfo("Camera 0 (Default)", "0", true));
        }

        return cameras;
    }

    public async Task<bool> StartPreviewAsync(int cameraIndex, CancellationToken ct = default)
    {
        await StopPreviewAsync();

        long sessionGen;
        lock (_lock)
        {
            if (!_openCvAvailable || _isDisposing || ct.IsCancellationRequested)
                return false;
            sessionGen = ++_previewGeneration;
        }

        // Run camera initialization with timeout
        var initTask = Task.Run(() => InitializeCameraInternal(cameraIndex, sessionGen), ct);
        
        try
        {
            var completed = await Task.WhenAny(initTask, Task.Delay(8000, ct));
            
            if (completed != initTask)
            {
                // Timeout - invalidate session so late init releases any opened VideoCapture
                // Do NOT permanently set _openCvAvailable = false on a transient driver timeout!
                lock (_lock)
                {
                    if (_previewGeneration == sessionGen)
                        _previewGeneration++;
                }
                _ = initTask.ContinueWith(
                    t => _ = t.Exception,
                    CancellationToken.None,
                    TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
                return false;
            }

            var success = await initTask;
            if (!success)
                return false;

            CancellationTokenSource? previewCts;
            lock (_lock)
            {
                if (_isDisposing || _previewGeneration != sessionGen || ct.IsCancellationRequested)
                {
                    if (_capture is OpenCvSharp.VideoCapture stale)
                    {
                        try { stale.Release(); } catch { }
                        try { stale.Dispose(); } catch { }
                        _capture = null;
                    }
                    return false;
                }

                _currentCameraIndex = cameraIndex;
                previewCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                var token = previewCts.Token;
                var oldCts = Interlocked.Exchange(ref _previewCts, previewCts);
                try { oldCts?.Cancel(); oldCts?.Dispose(); } catch { }
                _previewTask = Task.Run(() => PreviewLoopInternal(token));
            }
            
            return true;
        }
        catch
        {
            lock (_lock)
            {
                if (_previewGeneration == sessionGen)
                    _previewGeneration++;
            }
            _ = initTask.ContinueWith(
                t => _ = t.Exception,
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
            return false;
        }
    }

    private bool InitializeCameraInternal(int cameraIndex, long sessionGen)
    {
        OpenCvSharp.VideoCapture? capture = null;
        try
        {
            // Prefer DirectShow (DSHOW) first on Windows — avoids Windows 11 CAP_MSMF 5-10s hangs
            // and open failures on UVC laptop webcams (e.g. HP HD Camera VID_05C8&PID_0383),
            // then fall back to MSMF and ANY.
            var backends = new[]
            {
                OpenCvSharp.VideoCaptureAPIs.DSHOW,
                OpenCvSharp.VideoCaptureAPIs.MSMF,
                OpenCvSharp.VideoCaptureAPIs.ANY
            };

            var indices = new List<int> { cameraIndex };
            for (int i = 0; i <= 2; i++)
            {
                if (!indices.Contains(i))
                    indices.Add(i);
            }

            foreach (var backend in backends)
            {
                foreach (var idx in indices)
                {
                    lock (_lock)
                    {
                        if (_isDisposing || _previewGeneration != sessionGen)
                            return false;
                    }

                    OpenCvSharp.VideoCapture? candidate = null;
                    try
                    {
                        candidate = new OpenCvSharp.VideoCapture(idx, backend);
                        if (!candidate.IsOpened())
                        {
                            candidate.Dispose();
                            continue;
                        }

                        // Request a standard 640x480 preview (camera may choose nearest supported mode)
                        candidate.Set(OpenCvSharp.VideoCaptureProperties.FrameWidth, 640);
                        candidate.Set(OpenCvSharp.VideoCaptureProperties.FrameHeight, 480);

                        // Verify we can actually read a non-empty frame (some backends report IsOpened=true but fail Read)
                        using var warmup = new OpenCvSharp.Mat();
                        bool gotFrame = false;
                        for (int attempt = 0; attempt < 5; attempt++)
                        {
                            if (candidate.Read(warmup) && !warmup.Empty())
                            {
                                gotFrame = true;
                                break;
                            }
                            Thread.Sleep(50);
                        }

                        if (!gotFrame)
                        {
                            candidate.Release();
                            candidate.Dispose();
                            continue;
                        }

                        capture = candidate;
                        candidate = null;
                        break;
                    }
                    catch (DllNotFoundException) { throw; }
                    catch (BadImageFormatException) { throw; }
                    catch (TypeInitializationException) { throw; }
                    catch
                    {
                        try { candidate?.Release(); } catch { }
                        try { candidate?.Dispose(); } catch { }
                    }
                }

                if (capture != null)
                    break;
            }

            if (capture == null || !capture.IsOpened())
            {
                capture?.Dispose();
                lock (_lock)
                {
                    if (_previewGeneration == sessionGen)
                        _capture = null;
                }
                return false;
            }

            var width = (int)capture.Get(OpenCvSharp.VideoCaptureProperties.FrameWidth);
            var height = (int)capture.Get(OpenCvSharp.VideoCaptureProperties.FrameHeight);
            if (width <= 0 || height <= 0)
            {
                width = 640;
                height = 480;
            }
            var resolution = (width, height);

            lock (_lock)
            {
                if (_isDisposing || _previewGeneration != sessionGen)
                {
                    capture.Release();
                    capture.Dispose();
                    return false;
                }
                _resolution = resolution;
                _capture = capture;
                capture = null;
            }
            return true;
        }
        catch (Exception ex) when (ex is DllNotFoundException or BadImageFormatException or TypeInitializationException)
        {
            capture?.Dispose();
            _openCvAvailable = false;
            return false;
        }
        catch
        {
            try { capture?.Release(); } catch { }
            capture?.Dispose();
            return false;
        }
    }

    private async Task PreviewLoopInternal(CancellationToken ct)
    {
        OpenCvSharp.VideoCapture? capture;
        lock (_lock)
        {
            capture = _capture as OpenCvSharp.VideoCapture;
        }
        
        if (capture == null) return;
        
        using var frame = new OpenCvSharp.Mat();
        _fpsStopwatch.Restart();
        _frameCount = 0;

        while (!ct.IsCancellationRequested && !_isDisposing)
        {
            try
            {
                byte[]? jpegBytes = null;
                lock (_lock)
                {
                    if (_isDisposing || ct.IsCancellationRequested)
                        break;

                    capture = _capture as OpenCvSharp.VideoCapture;
                    if (capture == null || !capture.IsOpened())
                        break;

                    // Perform capture.Read inside _lock so Dispose() cannot release/dispose
                    // the native VideoCapture while a native frame read is in flight.
                    if (capture.Read(frame) && !frame.Empty())
                    {
                        jpegBytes = frame.ToBytes(".jpg");
                    }
                }

                if (jpegBytes != null)
                {
                    // FPS calculation
                    _frameCount++;
                    var elapsed = _fpsStopwatch.Elapsed.TotalSeconds;
                    if (elapsed >= 1.0)
                    {
                        _currentFps = Math.Round(_frameCount / elapsed, 1);
                        _frameCount = 0;
                        _fpsStopwatch.Restart();
                    }

                    FrameCaptured?.Invoke(this, jpegBytes);
                }
                await Task.Delay(33, ct);
            }
            catch (OperationCanceledException) { break; }
            catch { await Task.Delay(100, ct); }
        }
    }

    public async Task StopPreviewAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_lock)
        {
            _previewGeneration++;
        }

        // Cancel preview loop first
        var cts = Interlocked.Exchange(ref _previewCts, null);
        if (cts != null)
        {
            try
            {
                cts.Cancel();
            }
            catch (ObjectDisposedException) { /* Already disposed */ }
        }

        // Wait for preview loop to finish (with timeout)
        var task = Interlocked.Exchange(ref _previewTask, null);
        if (task != null)
        {
            try
            {
                await Task.WhenAny(task, Task.Delay(2000));
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[CameraTestService] StopPreview wait error: {ex.Message}");
            }
        }

        // Now safe to release camera
        lock (_lock)
        {
            if (_capture is OpenCvSharp.VideoCapture capture)
            {
                try
                {
                    capture.Release();
                    capture.Dispose();
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[CameraTestService] StopPreview release error: {ex.Message}");
                }
            }
            
            _capture = null;
        }
        
        _currentCameraIndex = -1;
        _resolution = (0, 0);
        
        try { cts?.Dispose(); }
        catch (ObjectDisposedException) { /* Already disposed */ }
    }

    public async Task<byte[]?> CaptureFrameAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        OpenCvSharp.VideoCapture? capture;
        lock (_lock)
        {
            capture = _capture as OpenCvSharp.VideoCapture;
        }
        
        if (capture == null || !capture.IsOpened()) 
            return null;

        return await Task.Run(() =>
        {
            try
            {
                using var frame = new OpenCvSharp.Mat();
                lock (_lock)
                {
                    capture = _capture as OpenCvSharp.VideoCapture;
                    if (capture == null || !capture.IsOpened()) return null;
                    if (capture.Read(frame) && !frame.Empty())
                        return frame.ToBytes(".jpg");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[CameraTestService] CaptureFrame error: {ex.Message}");
            }
            return null;
        });
    }

    public async Task<CameraTestResult> TestCameraAsync(string deviceId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // Try to capture a real frame and analyze it instead of returning hardcoded values
        try
        {
            var frame = await CaptureFrameAsync(cancellationToken);
            if (frame != null && frame.Length > 0)
            {
                var (noise, sharpness, brightness) = await AnalyzeFrameQualityAsync(frame, cancellationToken);
                var isObstructed = await AnalyzeFrameForObstructionAsync(frame, cancellationToken);
                var normalizedBrightness = Math.Min(1.0, brightness / 255.0);
                var status = isObstructed ? CameraStatus.Blocked 
                    : brightness < 1 ? CameraStatus.Error 
                    : CameraStatus.Working;
                return new CameraTestResult(
                    new CameraInfo("Camera", deviceId, true),
                    status, isObstructed, normalizedBrightness, null, DateTime.Now);
            }
            
            // Camera open but no frame captured
            return new CameraTestResult(
                new CameraInfo("Camera", deviceId, true),
                CameraStatus.Error, false, 0, "No frame captured", DateTime.Now);
        }
        catch (Exception ex)
        {
            return new CameraTestResult(
                new CameraInfo("Camera", deviceId, false),
                CameraStatus.Error, false, 0, ex.Message, DateTime.Now);
        }
    }

    public async Task<bool> DetectObstructionAsync(string deviceId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var frame = await CaptureFrameAsync(cancellationToken).ConfigureAwait(false);
            if (frame == null || frame.Length == 0)
                return false;
            return await AnalyzeFrameForObstructionAsync(frame, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Camera] DetectObstructionAsync: {ex.Message}");
            return false;
        }
    }

    public Task<bool> AnalyzeFrameForObstructionAsync(byte[] frameData, CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (frameData == null || frameData.Length == 0) return false;
                
                // Decode JPEG and analyze brightness
                using var mat = OpenCvSharp.Cv2.ImDecode(frameData, OpenCvSharp.ImreadModes.Grayscale);
                if (mat.Empty()) return false;
                
                // Calculate average brightness (0-255 scale)
                var mean = OpenCvSharp.Cv2.Mean(mat);
                var avgBrightness = mean.Val0;
                
                // Calculate standard deviation (variance) to detect uniform black/covered camera
                var stdDev = new OpenCvSharp.Mat();
                var meanMat = new OpenCvSharp.Mat();
                OpenCvSharp.Cv2.MeanStdDev(mat, meanMat, stdDev);
                var variance = stdDev.At<double>(0, 0);
                
                stdDev.Dispose();
                meanMat.Dispose();
                
                // Camera is obstructed ONLY if:
                // 1. Extremely dark (avg < 8) AND very uniform (variance < 5) - camera bị che kín hoàn toàn
                // 2. Or pitch black (avg < 3) - không có ánh sáng nào
                // 
                // Ngưỡng cũ (avgBrightness < 15 && variance < 10) quá nhạy, 
                // gây false positive trong môi trường ánh sáng yếu bình thường
                bool isObstructed = (avgBrightness < 8 && variance < 5) || avgBrightness < 3;
                
                System.Diagnostics.Debug.WriteLine($"[Camera] Brightness: {avgBrightness:F1}, Variance: {variance:F1}, Obstructed: {isObstructed}");
                
                return isObstructed;
            }
            catch
            {
                return false;
            }
        });
    }
    /// <summary>
    /// Analyzes a captured frame for image quality metrics.
    /// Returns noise level (0-100, lower is better), sharpness score (0-100, higher is better), and brightness (0-255).
    /// </summary>
    public Task<(double Noise, double Sharpness, double Brightness)> AnalyzeFrameQualityAsync(
        byte[] frameData, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.Run(() =>
        {
            try
            {
                if (frameData == null || frameData.Length == 0) return (0.0, 0.0, 0.0);

                using var mat = OpenCvSharp.Cv2.ImDecode(frameData, OpenCvSharp.ImreadModes.Grayscale);
                if (mat.Empty()) return (0.0, 0.0, 0.0);

                // Brightness: average pixel value
                var mean = OpenCvSharp.Cv2.Mean(mat);
                var brightness = mean.Val0;

                // Noise: standard deviation of pixel values (high stddev in flat areas = noise)
                var stdDevMat = new OpenCvSharp.Mat();
                var meanMat = new OpenCvSharp.Mat();
                OpenCvSharp.Cv2.MeanStdDev(mat, meanMat, stdDevMat);
                var noise = stdDevMat.At<double>(0, 0);
                stdDevMat.Dispose();
                meanMat.Dispose();

                // Sharpness: Laplacian variance (higher = sharper edges)
                using var laplacian = new OpenCvSharp.Mat();
                OpenCvSharp.Cv2.Laplacian(mat, laplacian, OpenCvSharp.MatType.CV_64F);
                var lapMean = new OpenCvSharp.Mat();
                var lapStdDev = new OpenCvSharp.Mat();
                OpenCvSharp.Cv2.MeanStdDev(laplacian, lapMean, lapStdDev);
                var sharpnessRaw = lapStdDev.At<double>(0, 0);
                lapMean.Dispose();
                lapStdDev.Dispose();

                // Normalize: noise 0-100 (lower better), sharpness 0-100 (higher better)
                var noiseScore = Math.Min(100, noise * 100 / 80); // 80 stddev = max noise
                var sharpnessScore = Math.Min(100, sharpnessRaw * 100 / 50); // 50 laplacian var = max sharp

                return (Math.Round(noiseScore, 1), Math.Round(sharpnessScore, 1), Math.Round(brightness, 1));
            }
            catch
            {
                return (0.0, 0.0, 0.0);
            }
        }, cancellationToken);
    }
    
    /// <summary>
    /// Detect if the camera's claimed resolution is actually interpolated (upscaled).
    /// Common fraud: 720p sensor reports as 1080p via driver-level upscaling.
    /// 
    /// Method: Compare Laplacian sharpness (edge detail) at full resolution vs 2x downscaled.
    /// A real higher-res sensor captures MORE detail at native resolution — the Laplacian variance
    /// at full-res should be significantly higher than at half-res. If they're nearly identical,
    /// the extra pixels contain no additional detail → interpolated.
    /// 
    /// Returns: (IsInterpolated, Confidence 0-100, Warning message or null)
    /// </summary>
    public Task<(bool IsInterpolated, double Confidence, string? Warning)> DetectInterpolatedResolutionAsync(
        byte[] frameData, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.Run(() =>
        {
            try
            {
                if (frameData == null || frameData.Length == 0) 
                    return (false, 0.0, (string?)null);

                using var mat = OpenCvSharp.Cv2.ImDecode(frameData, OpenCvSharp.ImreadModes.Grayscale);
                if (mat.Empty() || mat.Width < 1280 || mat.Height < 720) 
                    return (false, 0.0, (string?)null); // Too low res to test

                // Step 1: Calculate sharpness at full resolution
                var fullSharpness = CalculateLaplacianVariance(mat);

                // Step 2: Downscale to half resolution
                using var halfRes = new OpenCvSharp.Mat();
                OpenCvSharp.Cv2.Resize(mat, halfRes, 
                    new OpenCvSharp.Size(mat.Width / 2, mat.Height / 2), 
                    interpolation: OpenCvSharp.InterpolationFlags.Area); // Area = best for downscale

                // Step 3: Calculate sharpness at half resolution
                var halfSharpness = CalculateLaplacianVariance(halfRes);

                // Step 4: Calculate detail ratio
                // For a real higher-res sensor, fullSharpness >> halfSharpness (ratio < 0.7)
                // For an interpolated image, fullSharpness ≈ halfSharpness (ratio > 0.85)
                double ratio = fullSharpness > 0 ? halfSharpness / fullSharpness : 0;
                
                // Also check edge density — real high-res has more distinct edges
                using var edges = new OpenCvSharp.Mat();
                OpenCvSharp.Cv2.Canny(mat, edges, 50, 150);
                var fullEdgeDensity = OpenCvSharp.Cv2.CountNonZero(edges) / (double)(mat.Width * mat.Height);
                
                using var halfEdges = new OpenCvSharp.Mat();
                OpenCvSharp.Cv2.Canny(halfRes, halfEdges, 50, 150);
                var halfEdgeDensity = OpenCvSharp.Cv2.CountNonZero(halfEdges) / (double)(halfRes.Width * halfRes.Height);
                
                double edgeRatio = halfEdgeDensity > 0 ? fullEdgeDensity / halfEdgeDensity : 1.0;
                
                // Combined analysis:
                // High sharpness similarity (ratio > 0.85) + low edge density gain (edgeRatio < 1.3) = interpolated
                bool isInterpolated = ratio > 0.85 && edgeRatio < 1.3;
                double confidence = 0;
                
                if (isInterpolated)
                {
                    // Higher ratio = more confident it's fake
                    confidence = Math.Min(95, (ratio - 0.85) * 500 + (1.3 - edgeRatio) * 100);
                }
                
                string? warning = null;
                if (isInterpolated && confidence > 30)
                {
                    var claimed = $"{mat.Width}x{mat.Height}";
                    var likely = $"{mat.Width / 2}x{mat.Height / 2}";
                    warning = $"⚠️ Camera claims {claimed} but detail analysis ({confidence:F0}% confidence) suggests native resolution is ~{likely} — likely interpolated";
                }
                
                System.Diagnostics.Debug.WriteLine(
                    $"[Camera] Interpolation check: full={fullSharpness:F2}, half={halfSharpness:F2}, " +
                    $"ratio={ratio:F3}, edgeRatio={edgeRatio:F3}, interpolated={isInterpolated}, conf={confidence:F0}%");
                
                return (isInterpolated, Math.Round(confidence, 1), warning);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Camera] Interpolation check error: {ex.Message}");
                return (false, 0.0, (string?)null);
            }
        }, cancellationToken);
    }
    
    private static double CalculateLaplacianVariance(OpenCvSharp.Mat grayscale)
    {
        using var laplacian = new OpenCvSharp.Mat();
        OpenCvSharp.Cv2.Laplacian(grayscale, laplacian, OpenCvSharp.MatType.CV_64F);
        var meanMat = new OpenCvSharp.Mat();
        var stdDevMat = new OpenCvSharp.Mat();
        OpenCvSharp.Cv2.MeanStdDev(laplacian, meanMat, stdDevMat);
        var variance = stdDevMat.At<double>(0, 0);
        meanMat.Dispose();
        stdDevMat.Dispose();
        return variance * variance; // Return variance (stddev²) for better discrimination
    }

    public (int Width, int Height) GetResolution() => _resolution;

    public void Dispose()
    {
        lock (_lock)
        {
            if (_isDisposing) return;
            _isDisposing = true;
            _previewGeneration++;
        }
        
        var cts = Interlocked.Exchange(ref _previewCts, null);
        try { cts?.Cancel(); }
        catch (ObjectDisposedException) { /* Already disposed */ }

        var task = Interlocked.Exchange(ref _previewTask, null);
        if (task != null)
        {
            try { task.Wait(500); } catch { /* Best-effort drain before native release */ }
        }
        
        lock (_lock)
        {
            if (_capture is OpenCvSharp.VideoCapture capture)
            {
                try
                {
                    capture.Release();
                    capture.Dispose();
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[CameraTestService] Dispose release error: {ex.Message}");
                }
            }
            _capture = null;
        }
        
        try { cts?.Dispose(); }
        catch (ObjectDisposedException) { /* Already disposed */ }
        
        GC.SuppressFinalize(this);
    }
}

public record CameraTestResult(
    CameraInfo Camera, CameraStatus Status, bool HasObstruction,
    double Brightness, string? ErrorMessage, DateTime TestedAt);
