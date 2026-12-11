using System.Buffers.Binary;
using System.Diagnostics;
using System.Runtime.InteropServices;
using LaptopTesterPro.Core.Models;

namespace LaptopTesterPro.Core.Services;

public class CameraTestService : ICameraService, IDisposable
{
    private ICameraCaptureSession? _session;
    private CancellationTokenSource? _previewCts;
    private Task? _previewTask;
    private int _currentCameraIndex = -1;
    private (int Width, int Height) _resolution = (0, 0);
    private ISpeakerTestService? _speakerService;
    private readonly object _lock = new();
    private readonly object _frameLock = new();
    private byte[]? _latestBgraPixels;
    private int _latestWidth;
    private int _latestHeight;
    private int _latestStride;
    private volatile bool _isDisposing;
    private long _previewGeneration;

    // FPS counter
    private readonly Stopwatch _fpsStopwatch = new();
    private int _frameCount;
    private double _currentFps;
    public double CurrentFps => _currentFps;
    public string ActiveBackendName { get; private set; } = "None";
    public string LastOpenDiagnostic { get; private set; } = "";
    public MissingDriverDevice? LastMissingDriver { get; private set; }

    public event EventHandler<byte[]>? FrameCaptured;
    public event EventHandler<CameraRawFrame>? RawFrameCaptured;
    public event EventHandler<string>? PreviewError;
#pragma warning disable CS0067 // Event is kept for obstruction alert subscribers
    public event EventHandler<bool>? ObstructionDetected;
#pragma warning restore CS0067

    public void SetSpeakerService(ISpeakerTestService speakerService)
    {
        _speakerService = speakerService;
    }

    #region Media Foundation P/Invoke & COM VTable Interop

    private const uint MF_VERSION = 0x00020070;
    private const uint MF_SOURCE_READER_FIRST_VIDEO_STREAM = 0xFFFFFFFC;
    private const uint MF_SOURCE_READERF_ERROR = 0x00000001;
    private const uint MF_SOURCE_READERF_ENDOFSTREAM = 0x00000002;
    private const uint MF_SOURCE_READERF_CURRENTMEDIATYPECHANGED = 0x00000020;

    private static readonly Guid MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE =
        new("C60AC5FE-252A-478F-A0EF-BC8FA5F7CAD3");

    private static readonly Guid MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_GUID =
        new("8AC3587A-4AE7-42D8-99E0-0A6013EEF90F");

    private static readonly Guid MF_DEVSOURCE_ATTRIBUTE_FRIENDLY_NAME =
        new("60D0E559-52F8-4FA2-BBCE-ACDB34A8EC01");

    private static readonly Guid MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_SYMBOLIC_LINK =
        new("58F0AAD8-22BF-4F8A-BB3D-D2C4978C6E2F");

    private static readonly Guid MF_SOURCE_READER_ENABLE_VIDEO_PROCESSING =
        new("FB394F3D-CCF1-42EE-BBB3-F9B845D5681D");

    private static readonly Guid MF_MT_MAJOR_TYPE =
        new("48EBA18E-F8C9-4687-BF11-0A74C9F96A8F");

    private static readonly Guid MF_MT_SUBTYPE =
        new("F7E34C9A-42E8-4714-B74B-CB29D72C35E5");

    private static readonly Guid MF_MT_FRAME_SIZE =
        new("1652C33D-D6B2-4012-B834-72030849A37D");

    private static readonly Guid MF_MT_DEFAULT_STRIDE =
        new("644B4E48-1E02-4516-B0EB-C01CA9D49AC6");

    private static readonly Guid MFMediaType_Video =
        new("73646976-0000-0010-8000-00AA00389B71");

    private static readonly Guid MFVideoFormat_RGB32 =
        new("00000016-0000-0010-8000-00AA00389B71");

    private static readonly Guid IID_IMFMediaSource =
        new("279A808D-AEC7-40C8-9C6B-A6B492C78A66");

    private static readonly Guid IID_IMF2DBuffer =
        new("7DC9D5F9-9ED9-44EC-9BBF-0600BB589FBB");

    [DllImport("mfplat.dll", ExactSpelling = true)]
    private static extern int MFStartup(uint version, uint flags);

    [DllImport("mfplat.dll", ExactSpelling = true)]
    private static extern int MFShutdown();

    [DllImport("mfplat.dll", ExactSpelling = true)]
    private static extern int MFCreateAttributes(out IntPtr ppMFAttributes, uint cInitialSize);

    [DllImport("mfplat.dll", ExactSpelling = true)]
    private static extern int MFCreateMediaType(out IntPtr ppMFType);

    [DllImport("mf.dll", ExactSpelling = true)]
    private static extern int MFEnumDeviceSources(IntPtr pAttributes, out IntPtr pppSourceActivate, out uint pcSourceActivate);

    [DllImport("mfreadwrite.dll", ExactSpelling = true)]
    private static extern int MFCreateSourceReaderFromMediaSource(
        IntPtr pMediaSource,
        IntPtr pAttributes,
        out IntPtr ppSourceReader);

    // IMFAttributes (0..2 IUnknown, 3..32 IMFAttributes)
    private delegate int GetUINT32Delegate(IntPtr pThis, ref Guid guidKey, out uint punValue);
    private delegate int GetUINT64Delegate(IntPtr pThis, ref Guid guidKey, out ulong punValue);
    private delegate int GetAllocatedStringDelegate(IntPtr pThis, ref Guid guidKey, out IntPtr ppwszValue, out uint pcchLength);
    private delegate int SetUINT32Delegate(IntPtr pThis, ref Guid guidKey, uint unValue);
    private delegate int SetGUIDDelegate(IntPtr pThis, ref Guid guidKey, ref Guid guidValue);

    // IMFActivate (inherits IMFAttributes: 33 ActivateObject)
    private delegate int ActivateObjectDelegate(IntPtr pThis, ref Guid riid, out IntPtr ppv);

    // IMFMediaSource (0..2 IUnknown, 3..6 IMFMediaEventGenerator, 7..12 IMFMediaSource: 12 Shutdown)
    private delegate int MediaSourceShutdownDelegate(IntPtr pThis);

    // IMFSourceReader (0..2 IUnknown)
    private delegate int GetNativeMediaTypeDelegate(IntPtr pThis, uint dwStreamIndex, uint dwMediaTypeIndex, out IntPtr ppMediaType);
    private delegate int GetCurrentMediaTypeDelegate(IntPtr pThis, uint dwStreamIndex, out IntPtr ppMediaType);
    private delegate int SetCurrentMediaTypeDelegate(IntPtr pThis, uint dwStreamIndex, IntPtr pdwReserved, IntPtr pMediaType);
    private delegate int ReadSampleDelegate(
        IntPtr pThis,
        uint dwStreamIndex,
        uint dwControlFlags,
        out uint pdwActualStreamIndex,
        out uint pdwStreamFlags,
        out long pllTimestamp,
        out IntPtr ppSample);

    // IMFSample (inherits IMFAttributes: 41 ConvertToContiguousBuffer)
    private delegate int ConvertToContiguousBufferDelegate(IntPtr pThis, out IntPtr ppBuffer);

    // IMFMediaBuffer (0..2 IUnknown: 3 Lock, 4 Unlock)
    private delegate int MediaBufferLockDelegate(IntPtr pThis, out IntPtr ppbBuffer, out uint pcbMaxLength, out uint pcbCurrentLength);
    private delegate int MediaBufferUnlockDelegate(IntPtr pThis);

    // IMF2DBuffer (0..2 IUnknown: 3 Lock2D, 4 Unlock2D)
    private delegate int Buffer2DLockDelegate(IntPtr pThis, out IntPtr pbScanline0, out int plPitch);
    private delegate int Buffer2DUnlockDelegate(IntPtr pThis);

    private static T GetVtableDelegate<T>(IntPtr pComObj, int vtableIndex) where T : Delegate
    {
        var vtable = Marshal.ReadIntPtr(pComObj);
        var funcPtr = Marshal.ReadIntPtr(vtable, vtableIndex * IntPtr.Size);
        return Marshal.GetDelegateForFunctionPointer<T>(funcPtr);
    }

    private sealed class MfCameraSession : ICameraCaptureSession
    {
        private readonly object _sessionLock = new();
        private IntPtr _sourceReader;
        private IntPtr _mediaSource;
        private bool _mfStarted;
        private bool _disposed;
        private byte[] _readBuffer = Array.Empty<byte>();

        public int Width { get; private set; }
        public int Height { get; private set; }
        public int DefaultStride { get; private set; }

        public MfCameraSession(IntPtr sourceReader, IntPtr mediaSource, int width, int height, int defaultStride, bool mfStarted)
        {
            _sourceReader = sourceReader;
            _mediaSource = mediaSource;
            _mfStarted = mfStarted;
            UpdateFormat(width, height, defaultStride);
        }

        public void MarkMfStarted()
        {
            lock (_sessionLock)
            {
                if (!_disposed)
                    _mfStarted = true;
            }
        }

        public bool IsOpen
        {
            get
            {
                lock (_sessionLock)
                {
                    return !_disposed && _sourceReader != IntPtr.Zero;
                }
            }
        }

        private void UpdateFormat(int width, int height, int defaultStride)
        {
            Width = Math.Max(1, width);
            Height = Math.Max(1, height);
            DefaultStride = defaultStride != 0 ? defaultStride : Width * 4;
            int requiredBytes = checked(Width * Height * 4);
            if (_readBuffer.Length != requiredBytes)
            {
                _readBuffer = new byte[requiredBytes];
            }
        }

        public (bool HasFrame, bool FatalError, byte[]? Buffer, int Width, int Height, int Stride) TryReadFrame()
        {
            lock (_sessionLock)
            {
                if (_disposed || _sourceReader == IntPtr.Zero)
                    return (false, true, null, 0, 0, 0);

                var readSample = GetVtableDelegate<ReadSampleDelegate>(_sourceReader, 9);
                int hr = readSample(
                    _sourceReader,
                    MF_SOURCE_READER_FIRST_VIDEO_STREAM,
                    0,
                    out _,
                    out uint streamFlags,
                    out _,
                    out IntPtr pSample);

                if (hr < 0)
                    return (false, true, null, 0, 0, 0);

                if ((streamFlags & MF_SOURCE_READERF_CURRENTMEDIATYPECHANGED) != 0)
                {
                    if (TryReadCurrentMediaTypeFormat(_sourceReader, out int newW, out int newH, out int newStride))
                    {
                        UpdateFormat(newW, newH, newStride);
                    }
                }

                if ((streamFlags & (MF_SOURCE_READERF_ERROR | MF_SOURCE_READERF_ENDOFSTREAM)) != 0)
                {
                    if (pSample != IntPtr.Zero)
                        Marshal.Release(pSample);
                    return (false, true, null, 0, 0, 0);
                }

                if (pSample == IntPtr.Zero)
                    return (false, false, null, 0, 0, 0);

                try
                {
                    var convert = GetVtableDelegate<ConvertToContiguousBufferDelegate>(pSample, 41);
                    hr = convert(pSample, out IntPtr pBuffer);
                    if (hr < 0 || pBuffer == IntPtr.Zero)
                        return (false, false, null, 0, 0, 0);

                    try
                    {
                        if (TryCopyBufferToBgra(pBuffer, Width, Height, DefaultStride, _readBuffer))
                        {
                            return (true, false, _readBuffer, Width, Height, Width * 4);
                        }

                        return (false, false, null, 0, 0, 0);
                    }
                    finally
                    {
                        Marshal.Release(pBuffer);
                    }
                }
                finally
                {
                    Marshal.Release(pSample);
                }
            }
        }

        public void Dispose()
        {
            lock (_sessionLock)
            {
                if (_disposed) return;
                _disposed = true;

                if (_sourceReader != IntPtr.Zero)
                {
                    try { Marshal.Release(_sourceReader); } catch { }
                    _sourceReader = IntPtr.Zero;
                }

                if (_mediaSource != IntPtr.Zero)
                {
                    try
                    {
                        var shutdown = GetVtableDelegate<MediaSourceShutdownDelegate>(_mediaSource, 12);
                        shutdown(_mediaSource);
                    }
                    catch { }
                    try { Marshal.Release(_mediaSource); } catch { }
                    _mediaSource = IntPtr.Zero;
                }

                if (_mfStarted)
                {
                    try { MFShutdown(); } catch { }
                    _mfStarted = false;
                }
            }
        }
    }

    internal static bool IsValidLock2DPitch(int pitch, int width)
    {
        if (width <= 0 || pitch == 0)
            return false;

        long rowBytes = (long)width * 4;
        return Math.Abs((long)pitch) >= rowBytes;
    }

    private static bool TryCopyBufferToBgra(IntPtr pBuffer, int width, int height, int defaultStride, byte[] dest)
    {
        int rowBytes = width * 4;
        if (dest.Length < rowBytes * height)
            return false;

        var iid2D = IID_IMF2DBuffer;
        int qiHr = Marshal.QueryInterface(pBuffer, ref iid2D, out IntPtr p2DBuffer);
        if (qiHr >= 0 && p2DBuffer != IntPtr.Zero)
        {
            try
            {
                var lock2D = GetVtableDelegate<Buffer2DLockDelegate>(p2DBuffer, 3);
                var unlock2D = GetVtableDelegate<Buffer2DUnlockDelegate>(p2DBuffer, 4);

                if (lock2D(p2DBuffer, out IntPtr scanline0, out int pitch) >= 0 && scanline0 != IntPtr.Zero)
                {
                    try
                    {
                        if (!IsValidLock2DPitch(pitch, width))
                            return false;

                        CopyRowsAndFixAlpha(scanline0, pitch, width, height, dest, flipBottomUp: false);
                        return true;
                    }
                    finally
                    {
                        unlock2D(p2DBuffer);
                    }
                }
            }
            finally
            {
                Marshal.Release(p2DBuffer);
            }
        }

        var lockBuf = GetVtableDelegate<MediaBufferLockDelegate>(pBuffer, 3);
        var unlockBuf = GetVtableDelegate<MediaBufferUnlockDelegate>(pBuffer, 4);

        if (lockBuf(pBuffer, out IntPtr pbData, out _, out uint currentLen) < 0 || pbData == IntPtr.Zero)
            return false;

        try
        {
            int absStride = Math.Abs(defaultStride);
            if (absStride < rowBytes) absStride = rowBytes;
            if ((long)absStride * height > currentLen && currentLen < (uint)(rowBytes * height))
                return false;

            bool bottomUp = defaultStride < 0;
            CopyRowsAndFixAlpha(pbData, absStride, width, height, dest, flipBottomUp: bottomUp);
            return true;
        }
        finally
        {
            unlockBuf(pBuffer);
        }
    }

    private static unsafe void CopyRowsAndFixAlpha(IntPtr basePtr, int pitchOrAbsStride, int width, int height, byte[] dest, bool flipBottomUp)
    {
        int rowBytes = width * 4;
        fixed (byte* pDestBase = dest)
        {
            byte* pSrcBase = (byte*)basePtr.ToPointer();
            for (int y = 0; y < height; y++)
            {
                byte* srcRow = flipBottomUp
                    ? pSrcBase + (long)(height - 1 - y) * pitchOrAbsStride
                    : pSrcBase + (long)y * pitchOrAbsStride;
                byte* dstRow = pDestBase + (long)y * rowBytes;

                Buffer.MemoryCopy(srcRow, dstRow, rowBytes, rowBytes);

                // MFVideoFormat_RGB32 leaves byte[3] undefined (often 0); force opaque 0xFF for PixelFormats.Bgra32
                for (int x = 3; x < rowBytes; x += 4)
                {
                    dstRow[x] = 0xFF;
                }
            }
        }
    }

    private static bool TryReadCurrentMediaTypeFormat(IntPtr pReader, out int width, out int height, out int defaultStride)
    {
        width = 640;
        height = 480;
        defaultStride = width * 4;

        var getCurrentType = GetVtableDelegate<GetCurrentMediaTypeDelegate>(pReader, 6);
        int hr = getCurrentType(pReader, MF_SOURCE_READER_FIRST_VIDEO_STREAM, out IntPtr pType);
        if (hr < 0 || pType == IntPtr.Zero)
            return false;

        try
        {
            var getU64 = GetVtableDelegate<GetUINT64Delegate>(pType, 8);
            var frameSizeKey = MF_MT_FRAME_SIZE;
            if (getU64(pType, ref frameSizeKey, out ulong packedSize) >= 0)
            {
                int w = (int)(packedSize >> 32);
                int h = (int)(packedSize & 0xFFFFFFFF);
                if (w > 0 && h > 0)
                {
                    width = w;
                    height = h;
                }
            }

            var getU32 = GetVtableDelegate<GetUINT32Delegate>(pType, 7);
            var strideKey = MF_MT_DEFAULT_STRIDE;
            if (getU32(pType, ref strideKey, out uint strideRaw) >= 0)
            {
                defaultStride = unchecked((int)strideRaw);
            }
            else
            {
                defaultStride = width * 4;
            }

            return true;
        }
        finally
        {
            Marshal.Release(pType);
        }
    }

    private static void TrySelectPreferredNativeResolution(IntPtr pReader)
    {
        var getNative = GetVtableDelegate<GetNativeMediaTypeDelegate>(pReader, 5);
        var setCurrent = GetVtableDelegate<SetCurrentMediaTypeDelegate>(pReader, 7);

        IntPtr bestType = IntPtr.Zero;
        int bestScore = int.MinValue;

        for (uint idx = 0; idx < 32; idx++)
        {
            int hr = getNative(pReader, MF_SOURCE_READER_FIRST_VIDEO_STREAM, idx, out IntPtr pType);
            if (hr < 0 || pType == IntPtr.Zero)
                break;

            var getU64 = GetVtableDelegate<GetUINT64Delegate>(pType, 8);
            var frameSizeKey = MF_MT_FRAME_SIZE;
            if (getU64(pType, ref frameSizeKey, out ulong packed) >= 0)
            {
                int w = (int)(packed >> 32);
                int h = (int)(packed & 0xFFFFFFFF);
                if (w > 0 && h > 0)
                {
                    // Prefer 640x480 or 1280x720 for responsive preview; avoid 4K overhead when smaller mode exists
                    int score = (w == 640 && h == 480) ? 1000
                              : (w == 1280 && h == 720) ? 900
                              : (w <= 1280 && h <= 720 && w >= 640) ? 700 + w / 10
                              : (w > 1280) ? 300 - w / 100
                              : 100 + w / 10;

                    if (score > bestScore)
                    {
                        if (bestType != IntPtr.Zero)
                            Marshal.Release(bestType);
                        bestType = pType;
                        bestScore = score;
                        continue;
                    }
                }
            }

            Marshal.Release(pType);
        }

        if (bestType != IntPtr.Zero)
        {
            try
            {
                setCurrent(pReader, MF_SOURCE_READER_FIRST_VIDEO_STREAM, IntPtr.Zero, bestType);
            }
            catch { }
            finally
            {
                Marshal.Release(bestType);
            }
        }
    }

    private static List<CameraInfo> EnumerateCamerasViaMediaFoundation()
    {
        var cameras = new List<CameraInfo>();

        int hr = MFStartup(MF_VERSION, 0);
        if (hr < 0) return cameras;

        try
        {
            hr = MFCreateAttributes(out var pAttributes, 1);
            if (hr < 0) return cameras;

            try
            {
                var setGuid = GetVtableDelegate<SetGUIDDelegate>(pAttributes, 24);
                var srcTypeKey = MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE;
                var vidCapGuid = MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_GUID;
                hr = setGuid(pAttributes, ref srcTypeKey, ref vidCapGuid);
                if (hr < 0) return cameras;

                hr = MFEnumDeviceSources(pAttributes, out var ppDevices, out var count);
                if (hr < 0 || count == 0 || ppDevices == IntPtr.Zero) return cameras;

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

    private MfCameraSession? OpenMediaFoundationSession(int cameraIndex, long sessionGen)
    {
        int hr = MFStartup(MF_VERSION, 0);
        if (hr < 0) return null;

        bool ownershipTransferred = false;
        try
        {
            hr = MFCreateAttributes(out IntPtr pEnumAttrs, 1);
            if (hr < 0 || pEnumAttrs == IntPtr.Zero) return null;

            IntPtr ppDevices = IntPtr.Zero;
            uint count = 0;
            IntPtr[]? activates = null;

            try
            {
                var setGuid = GetVtableDelegate<SetGUIDDelegate>(pEnumAttrs, 24);
                var srcTypeKey = MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE;
                var vidCapGuid = MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_GUID;
                hr = setGuid(pEnumAttrs, ref srcTypeKey, ref vidCapGuid);
                if (hr < 0) return null;

                hr = MFEnumDeviceSources(pEnumAttrs, out ppDevices, out count);
                if (hr < 0 || count == 0 || ppDevices == IntPtr.Zero) return null;

                activates = new IntPtr[count];
                for (uint i = 0; i < count; i++)
                {
                    activates[i] = Marshal.ReadIntPtr(ppDevices, (int)(i * IntPtr.Size));
                }

                var candidateIndices = new List<int>((int)count);
                if (cameraIndex >= 0 && cameraIndex < count)
                    candidateIndices.Add(cameraIndex);
                for (int i = 0; i < count; i++)
                {
                    if (!candidateIndices.Contains(i))
                        candidateIndices.Add(i);
                }

                foreach (int idx in candidateIndices)
                {
                    lock (_lock)
                    {
                        if (_isDisposing || _previewGeneration != sessionGen)
                            return null;
                    }

                    IntPtr pActivate = activates[idx];
                    if (pActivate == IntPtr.Zero) continue;

                    var session = TryActivateAndConfigureReader(pActivate, sessionGen);
                    if (session != null)
                    {
                        session.MarkMfStarted();
                        ownershipTransferred = true;
                        return session;
                    }
                }
            }
            finally
            {
                if (activates != null)
                {
                    for (uint i = 0; i < count; i++)
                    {
                        if (activates[i] != IntPtr.Zero)
                            Marshal.Release(activates[i]);
                    }
                }
                if (ppDevices != IntPtr.Zero)
                    Marshal.FreeCoTaskMem(ppDevices);
                Marshal.Release(pEnumAttrs);
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[CameraTestService] MF session open failed: {ex.Message}");
        }
        finally
        {
            if (!ownershipTransferred)
            {
                try { MFShutdown(); } catch { }
            }
        }

        return null;
    }

    private MfCameraSession? TryActivateAndConfigureReader(IntPtr pActivate, long sessionGen)
    {
        IntPtr pMediaSource = IntPtr.Zero;
        IntPtr pReaderAttrs = IntPtr.Zero;
        IntPtr pReader = IntPtr.Zero;
        IntPtr pOutputType = IntPtr.Zero;

        try
        {
            var activateObj = GetVtableDelegate<ActivateObjectDelegate>(pActivate, 33);
            var iidSource = IID_IMFMediaSource;
            int hr = activateObj(pActivate, ref iidSource, out pMediaSource);
            if (hr < 0 || pMediaSource == IntPtr.Zero)
                return null;

            hr = MFCreateAttributes(out pReaderAttrs, 1);
            if (hr >= 0 && pReaderAttrs != IntPtr.Zero)
            {
                var setU32 = GetVtableDelegate<SetUINT32Delegate>(pReaderAttrs, 21);
                var enableProcKey = MF_SOURCE_READER_ENABLE_VIDEO_PROCESSING;
                setU32(pReaderAttrs, ref enableProcKey, 1);
            }

            hr = MFCreateSourceReaderFromMediaSource(pMediaSource, pReaderAttrs, out pReader);
            if (hr < 0 || pReader == IntPtr.Zero)
                return null;

            TrySelectPreferredNativeResolution(pReader);

            hr = MFCreateMediaType(out pOutputType);
            if (hr < 0 || pOutputType == IntPtr.Zero)
                return null;

            var setTypeGuid = GetVtableDelegate<SetGUIDDelegate>(pOutputType, 24);
            var majorKey = MF_MT_MAJOR_TYPE;
            var majorVideo = MFMediaType_Video;
            hr = setTypeGuid(pOutputType, ref majorKey, ref majorVideo);
            if (hr < 0) return null;

            var subKey = MF_MT_SUBTYPE;
            var subRgb32 = MFVideoFormat_RGB32;
            hr = setTypeGuid(pOutputType, ref subKey, ref subRgb32);
            if (hr < 0) return null;

            var setCurrentType = GetVtableDelegate<SetCurrentMediaTypeDelegate>(pReader, 7);
            hr = setCurrentType(pReader, MF_SOURCE_READER_FIRST_VIDEO_STREAM, IntPtr.Zero, pOutputType);
            if (hr < 0) return null;

            TryReadCurrentMediaTypeFormat(pReader, out int width, out int height, out int stride);

            // Keep mfStarted: false until warmup succeeds and OpenMediaFoundationSession transfers MFStartup ownership.
            var session = new MfCameraSession(pReader, pMediaSource, width, height, stride, mfStarted: false);
            pReader = IntPtr.Zero;
            pMediaSource = IntPtr.Zero;

            // Warmup read (some UVC drivers emit 1-3 empty stream-tick samples initially)
            bool gotFrame = false;
            for (int attempt = 0; attempt < 15; attempt++)
            {
                lock (_lock)
                {
                    if (_isDisposing || _previewGeneration != sessionGen)
                    {
                        session.Dispose();
                        return null;
                    }
                }

                var frameResult = session.TryReadFrame();
                if (frameResult.HasFrame && frameResult.Buffer != null)
                {
                    StoreLatestFrame(frameResult.Buffer, frameResult.Width, frameResult.Height, frameResult.Stride);
                    gotFrame = true;
                    break;
                }
                if (frameResult.FatalError)
                    break;

                Thread.Sleep(30);
            }

            if (!gotFrame)
            {
                session.Dispose();
                return null;
            }

            return session;
        }
        catch
        {
            return null;
        }
        finally
        {
            if (pOutputType != IntPtr.Zero) Marshal.Release(pOutputType);
            if (pReaderAttrs != IntPtr.Zero) Marshal.Release(pReaderAttrs);
            if (pReader != IntPtr.Zero) Marshal.Release(pReader);
            if (pMediaSource != IntPtr.Zero)
            {
                try
                {
                    var shutdown = GetVtableDelegate<MediaSourceShutdownDelegate>(pMediaSource, 12);
                    shutdown(pMediaSource);
                }
                catch { }
                Marshal.Release(pMediaSource);
            }
        }
    }

    #endregion

    private void StoreLatestFrame(byte[] bgra, int width, int height, int stride)
    {
        lock (_frameLock)
        {
            int size = width * height * 4;
            if (_latestBgraPixels == null || _latestBgraPixels.Length != size)
                _latestBgraPixels = new byte[size];

            if (stride == width * 4)
            {
                Buffer.BlockCopy(bgra, 0, _latestBgraPixels, 0, size);
            }
            else
            {
                int rowBytes = width * 4;
                for (int y = 0; y < height; y++)
                {
                    Buffer.BlockCopy(bgra, y * stride, _latestBgraPixels, y * rowBytes, rowBytes);
                }
            }

            _latestWidth = width;
            _latestHeight = height;
            _latestStride = width * 4;
        }
    }

    public async Task<List<CameraInfo>> GetCamerasAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        LastMissingDriver = null;
        var cameras = new List<CameraInfo>();
        var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // === Layer 1: Windows Media Foundation ===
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
                Debug.WriteLine($"MediaFoundation enum: {ex.Message}");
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
            cancellationToken.ThrowIfCancellationRequested();
        }

        // === Layer 1.5: Win32 Video for Windows (avicap32.dll) for WinPE where MF is missing ===
        if (cameras.Count == 0)
        {
            foreach (var cam in VfwCameraSession.EnumerateCameras())
            {
                if (seenNames.Add(cam.DeviceName))
                    cameras.Add(cam);
            }
        }

        // === Layer 2: WMI fallback (only if MF/VFW found nothing or only generic names) ===
        bool onlyGenericNames = cameras.Count > 0 && cameras.All(c =>
            c.DeviceName.StartsWith("Camera ", StringComparison.OrdinalIgnoreCase) ||
            c.DeviceName.StartsWith("Microsoft WDM", StringComparison.OrdinalIgnoreCase) ||
            c.DeviceName.StartsWith("VFW Camera", StringComparison.OrdinalIgnoreCase));
        if (cameras.Count == 0 || onlyGenericNames)
        {
            var wmiCameras = new List<CameraInfo>();
            var wmiSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var wmiTask = Task.Run(() =>
            {
                try
                {
                    var results = NativeWmiClient.Query(
                        "SELECT Name, DeviceID, Status, PNPClass FROM Win32_PnPEntity WHERE " +
                        "PNPClass = 'Image' OR PNPClass = 'Camera' OR PNPClass = 'Media' OR PNPClass = 'Sensor'",
                        timeoutMs: 2000);

                    foreach (var device in results)
                    {
                        var name = device.GetValueOrDefault("Name")?.ToString()?.Trim() ?? "Unknown Camera";
                        var deviceId = device.GetValueOrDefault("DeviceID")?.ToString() ?? "";
                        var status = device.GetValueOrDefault("Status")?.ToString() ?? "";
                        var pnpClass = device.GetValueOrDefault("PNPClass")?.ToString() ?? "";

                        if (!IsLikelyCameraPnpDevice(name, pnpClass))
                            continue;

                        if (wmiSeen.Add(name))
                            wmiCameras.Add(new CameraInfo(name, deviceId, status == "OK"));
                    }

                    if (wmiCameras.Count == 0)
                    {
                        var fallbackResults = NativeWmiClient.Query(
                            "SELECT Name, DeviceID, Status FROM Win32_PnPEntity WHERE " +
                            "(Name LIKE '%Camera%' OR Name LIKE '%Webcam%' OR Name LIKE '%IR Camera%') AND Status = 'OK'",
                            timeoutMs: 2000);

                        foreach (var device in fallbackResults)
                        {
                            var name = device.GetValueOrDefault("Name")?.ToString()?.Trim() ?? "Unknown Camera";
                            var deviceId = device.GetValueOrDefault("DeviceID")?.ToString() ?? "";
                            if (wmiSeen.Add(name))
                                wmiCameras.Add(new CameraInfo(name, deviceId, true));
                        }
                    }
                }
                catch { /* WMI unavailable */ }
            });

            await Task.WhenAny(wmiTask, Task.Delay(3000, cancellationToken)).ConfigureAwait(false);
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

        if (cameras.Count == 0)
        {
            LastMissingDriver = await Task.Run(
                () => PnpDriverProbe.FindMissingDriver(PnpDeviceCategory.Camera),
                cancellationToken).ConfigureAwait(false);
        }

        // Never fabricate a fake camera when 0 capture devices exist
        return cameras;
    }

    internal static bool IsLikelyCameraPnpDevice(string name, string pnpClass)
    {
        if (string.IsNullOrWhiteSpace(name))
            return false;

        var nameUpper = name.ToUpperInvariant();
        if (nameUpper.Contains("AUDIO") ||
            nameUpper.Contains("MICROPHONE") ||
            nameUpper.Contains("SPEAKER") ||
            nameUpper.Contains("SOUND") ||
            nameUpper.Contains("TEE/SINK") ||
            nameUpper.Contains("CLOCK PROXY"))
        {
            return false;
        }

        if (pnpClass.Equals("Media", StringComparison.OrdinalIgnoreCase) ||
            pnpClass.Equals("Sensor", StringComparison.OrdinalIgnoreCase))
        {
            return nameUpper.Contains("CAMERA") ||
                   nameUpper.Contains("WEBCAM") ||
                   nameUpper.Contains("VIDEO") ||
                   nameUpper.Contains("IR") ||
                   nameUpper.Contains("CAM");
        }

        return true;
    }

    public async Task<bool> StartPreviewAsync(int cameraIndex, CancellationToken ct = default)
    {
        await StopPreviewAsync();

        long sessionGen;
        lock (_lock)
        {
            if (_isDisposing || ct.IsCancellationRequested)
                return false;
            sessionGen = ++_previewGeneration;
        }

        var initTask = Task.Run(() => InitializeCameraInternal(cameraIndex, sessionGen), ct);

        try
        {
            var completed = await Task.WhenAny(initTask, Task.Delay(8000, ct));

            if (completed != initTask)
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

            var success = await initTask;
            if (!success)
                return false;

            CancellationTokenSource? previewCts;
            lock (_lock)
            {
                if (_isDisposing || _previewGeneration != sessionGen || ct.IsCancellationRequested)
                {
                    _session?.Dispose();
                    _session = null;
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
        ICameraCaptureSession? session = null;
        string mfDiag;
        try
        {
            try
            {
                var mfSession = OpenMediaFoundationSession(cameraIndex, sessionGen);
                if (mfSession != null && mfSession.IsOpen)
                {
                    session = mfSession;
                    ActiveBackendName = "MediaFoundation";
                    mfDiag = $"MF: OK {mfSession.Width}x{mfSession.Height}";
                }
                else
                {
                    mfDiag = "MF: unavailable or no sample";
                }
            }
            catch (Exception mfEx)
            {
                mfDiag = $"MF: {mfEx.GetType().Name}: {mfEx.Message}";
            }

            if (session == null)
            {
                var vfwSession = VfwCameraSession.TryOpen(cameraIndex);
                if (vfwSession != null && vfwSession.IsOpen)
                {
                    session = vfwSession;
                    ActiveBackendName = "Vfw";
                }
                else
                {
                    ActiveBackendName = "None";
                }
                LastOpenDiagnostic = $"{mfDiag} | {VfwCameraSession.LastOpenDiagnostic}";
            }
            else
            {
                LastOpenDiagnostic = mfDiag;
            }

            if (session == null || !session.IsOpen)
            {
                session?.Dispose();
                lock (_lock)
                {
                    if (_previewGeneration == sessionGen)
                        _session = null;
                }
                return false;
            }

            var resolution = (session.Width, session.Height);

            lock (_lock)
            {
                if (_isDisposing || _previewGeneration != sessionGen)
                {
                    session.Dispose();
                    return false;
                }
                _resolution = resolution;
                _session = session;
                session = null;
            }
            return true;
        }
        catch (Exception ex)
        {
            ActiveBackendName = "None";
            LastOpenDiagnostic = $"{ex.GetType().Name}: {ex.Message}";
            session?.Dispose();
            return false;
        }
    }

    private async Task PreviewLoopInternal(CancellationToken ct)
    {
        ICameraCaptureSession? session;
        lock (_lock)
        {
            session = _session;
        }

        if (session == null) return;

        _fpsStopwatch.Restart();
        _frameCount = 0;

        while (!ct.IsCancellationRequested && !_isDisposing)
        {
            try
            {
                bool hasFrame = false;
                bool fatal = false;
                byte[]? buffer = null;
                int w = 0, h = 0, stride = 0;

                lock (_lock)
                {
                    if (_isDisposing || ct.IsCancellationRequested)
                        break;

                    session = _session;
                    if (session == null || !session.IsOpen)
                        break;

                    (hasFrame, fatal, buffer, w, h, stride) = session.TryReadFrame();
                    if (hasFrame && (w != _resolution.Width || h != _resolution.Height))
                        _resolution = (w, h);
                }

                if (fatal)
                {
                    lock (_lock)
                    {
                        try { _session?.Dispose(); } catch { }
                        _session = null;
                        _currentCameraIndex = -1;
                        _resolution = (0, 0);
                    }

                    if (!_isDisposing && !ct.IsCancellationRequested)
                    {
                        PreviewError?.Invoke(this, "Camera stream disconnected or encountered a fatal error.");
                    }
                    break;
                }

                if (hasFrame && buffer != null)
                {
                    StoreLatestFrame(buffer, w, h, stride);

                    _frameCount++;
                    var elapsed = _fpsStopwatch.Elapsed.TotalSeconds;
                    if (elapsed >= 1.0)
                    {
                        _currentFps = Math.Round(_frameCount / elapsed, 1);
                        _frameCount = 0;
                        _fpsStopwatch.Restart();
                    }

                    var rawSubscribers = RawFrameCaptured;
                    if (rawSubscribers != null)
                    {
                        int frameBytes = w * h * 4;
                        var frameCopy = GC.AllocateUninitializedArray<byte>(frameBytes);
                        Buffer.BlockCopy(buffer, 0, frameCopy, 0, frameBytes);
                        rawSubscribers.Invoke(this, new CameraRawFrame(frameCopy, w, h, w * 4));
                    }

                    var legacySubscribers = FrameCaptured;
                    if (legacySubscribers != null)
                    {
                        var bmpBytes = EncodeBgraToBmp(buffer, w, h, stride);
                        legacySubscribers.Invoke(this, bmpBytes);
                    }
                }

                await Task.Delay(hasFrame ? 16 : 25, ct);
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

        var cts = Interlocked.Exchange(ref _previewCts, null);
        if (cts != null)
        {
            try { cts.Cancel(); }
            catch (ObjectDisposedException) { }
        }

        var task = Interlocked.Exchange(ref _previewTask, null);
        if (task != null)
        {
            try { await Task.WhenAny(task, Task.Delay(2000)); }
            catch (Exception ex) { Debug.WriteLine($"[CameraTestService] StopPreview wait error: {ex.Message}"); }
        }

        lock (_lock)
        {
            try { _session?.Dispose(); }
            catch (Exception ex) { Debug.WriteLine($"[CameraTestService] StopPreview release error: {ex.Message}"); }
            _session = null;
        }

        lock (_frameLock)
        {
            _latestBgraPixels = null;
            _latestWidth = 0;
            _latestHeight = 0;
            _latestStride = 0;
        }

        _currentCameraIndex = -1;
        _resolution = (0, 0);

        try { cts?.Dispose(); }
        catch (ObjectDisposedException) { }
    }

    public async Task<byte[]?> CaptureFrameAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        ICameraCaptureSession? session;
        lock (_lock)
        {
            session = _session;
        }

        if (session == null || !session.IsOpen)
            return null;

        return await Task.Run(() =>
        {
            try
            {
                lock (_lock)
                {
                    session = _session;
                    if (session == null || !session.IsOpen)
                        return null;

                    var (hasFrame, _, buffer, w, h, stride) = session.TryReadFrame();
                    if (hasFrame && buffer != null)
                    {
                        StoreLatestFrame(buffer, w, h, stride);
                        return EncodeBgraToBmp(buffer, w, h, stride);
                    }
                }

                lock (_frameLock)
                {
                    if (_latestBgraPixels != null && _latestWidth > 0 && _latestHeight > 0)
                        return EncodeBgraToBmp(_latestBgraPixels, _latestWidth, _latestHeight, _latestStride);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[CameraTestService] CaptureFrame error: {ex.Message}");
            }
            return null;
        }, cancellationToken);
    }

    public async Task<CameraTestResult> TestCameraAsync(string deviceId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var frame = await CaptureFrameAsync(cancellationToken);
            if (frame != null && frame.Length > 0)
            {
                var (_, _, brightness) = await AnalyzeFrameQualityAsync(frame, cancellationToken);
                var isObstructed = await AnalyzeFrameForObstructionAsync(frame, cancellationToken);
                var normalizedBrightness = Math.Min(1.0, brightness / 255.0);
                var status = isObstructed ? CameraStatus.Blocked
                    : brightness < 1 ? CameraStatus.Error
                    : CameraStatus.Working;
                return new CameraTestResult(
                    new CameraInfo("Camera", deviceId, true),
                    status, isObstructed, normalizedBrightness, null, DateTime.Now);
            }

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
            Debug.WriteLine($"[Camera] DetectObstructionAsync: {ex.Message}");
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
                if (!TryDecodeBmpToBgra(frameData, out var bgra, out int width, out int height))
                    return false;

                return AnalyzeFrameForObstruction(new CameraRawFrame(bgra, width, height, width * 4));
            }
            catch
            {
                return false;
            }
        }, cancellationToken);
    }

    public bool AnalyzeFrameForObstruction(CameraRawFrame frame)
    {
        if (frame.BgraPixels == null || frame.Width <= 0 || frame.Height <= 0 || frame.Stride < frame.Width * 4)
            return false;

        double avgBrightness = CalculateBrightness(frame.BgraPixels, frame.Width, frame.Height, frame.Stride);
        double stdDev = CalculateContrastStdDev(frame.BgraPixels, frame.Width, frame.Height, frame.Stride, avgBrightness);

        // Obstructed ONLY if:
        // 1. Extremely dark (avg < 8) AND very uniform (stdDev < 5)
        // 2. Or pitch black (avg < 3)
        bool isObstructed = (avgBrightness < 8.0 && stdDev < 5.0) || avgBrightness < 3.0;
        Debug.WriteLine($"[Camera] Brightness: {avgBrightness:F1}, StdDev: {stdDev:F1}, Obstructed: {isObstructed}");
        return isObstructed;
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
                if (!TryDecodeBmpToBgra(frameData, out var bgra, out int width, out int height))
                    return (0.0, 0.0, 0.0);

                return AnalyzeFrameQuality(new CameraRawFrame(bgra, width, height, width * 4));
            }
            catch
            {
                return (0.0, 0.0, 0.0);
            }
        }, cancellationToken);
    }

    public (double Noise, double Sharpness, double Brightness) AnalyzeFrameQuality(CameraRawFrame frame)
    {
        if (frame.BgraPixels == null || frame.Width <= 0 || frame.Height <= 0 || frame.Stride < frame.Width * 4)
            return (0.0, 0.0, 0.0);

        var gray = ToGrayscale(frame.BgraPixels, frame.Width, frame.Height, frame.Stride);
        double brightness = CalculateGrayscaleMean(gray);
        double noiseStdDev = CalculateGrayscaleStdDev(gray, brightness);
        double laplacianVar = CalculateLaplacianVariance(gray, frame.Width, frame.Height);
        double sharpnessRaw = Math.Sqrt(laplacianVar);

        double noiseScore = Math.Min(100.0, noiseStdDev * 100.0 / 80.0);
        double sharpnessScore = Math.Min(100.0, sharpnessRaw * 100.0 / 50.0);

        return (Math.Round(noiseScore, 1), Math.Round(sharpnessScore, 1), Math.Round(brightness, 1));
    }

    /// <summary>
    /// Detect if the camera's claimed resolution is actually interpolated (upscaled).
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
                if (!TryDecodeBmpToBgra(frameData, out var bgra, out int width, out int height))
                    return (false, 0.0, (string?)null);

                return DetectInterpolatedResolution(new CameraRawFrame(bgra, width, height, width * 4));
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[Camera] Interpolation check error: {ex.Message}");
                return (false, 0.0, (string?)null);
            }
        }, cancellationToken);
    }

    public (bool IsInterpolated, double Confidence, string? Warning) DetectInterpolatedResolution(CameraRawFrame frame)
    {
        if (frame.BgraPixels == null || frame.Width < 1280 || frame.Height < 720 || frame.Stride < frame.Width * 4)
            return (false, 0.0, null);

        var fullGray = ToGrayscale(frame.BgraPixels, frame.Width, frame.Height, frame.Stride);
        double fullSharpness = CalculateLaplacianVariance(fullGray, frame.Width, frame.Height);

        int halfW = frame.Width / 2;
        int halfH = frame.Height / 2;
        var halfGray = Downscale2xArea(fullGray, frame.Width, frame.Height, halfW, halfH);
        double halfSharpness = CalculateLaplacianVariance(halfGray, halfW, halfH);

        double ratio = fullSharpness > 0 ? halfSharpness / fullSharpness : 0;

        double fullEdgeDensity = CalculateEdgeDensity(fullGray, frame.Width, frame.Height, 60);
        double halfEdgeDensity = CalculateEdgeDensity(halfGray, halfW, halfH, 60);
        double edgeRatio = halfEdgeDensity > 0 ? fullEdgeDensity / halfEdgeDensity : 1.0;

        bool isInterpolated = ratio > 0.85 && edgeRatio < 1.3;
        double confidence = 0;

        if (isInterpolated)
        {
            confidence = Math.Min(95, (ratio - 0.85) * 500 + (1.3 - edgeRatio) * 100);
        }

        string? warning = null;
        if (isInterpolated && confidence > 30)
        {
            var claimed = $"{frame.Width}x{frame.Height}";
            var likely = $"{halfW}x{halfH}";
            warning = $"⚠️ Camera claims {claimed} but detail analysis ({confidence:F0}% confidence) suggests native resolution is ~{likely} — likely interpolated";
        }

        return (isInterpolated, Math.Round(confidence, 1), warning);
    }

    #region Pure-C# BGRA Image Math & BMP Codec

    public static double CalculateBrightness(ReadOnlySpan<byte> bgraPixels, int width, int height, int stride)
    {
        if (width <= 0 || height <= 0 || stride < width * 4 || bgraPixels.Length < (height - 1) * stride + width * 4)
            return 0.0;

        long sum = 0;
        long count = (long)width * height;

        for (int y = 0; y < height; y++)
        {
            int rowStart = y * stride;
            for (int x = 0; x < width; x++)
            {
                int i = rowStart + x * 4;
                int luma = (29 * bgraPixels[i] + 150 * bgraPixels[i + 1] + 77 * bgraPixels[i + 2] + 128) >> 8;
                sum += luma;
            }
        }

        return (double)sum / count;
    }

    public static double CalculateContrastStdDev(ReadOnlySpan<byte> bgraPixels, int width, int height, int stride, double meanBrightness)
    {
        if (width <= 0 || height <= 0 || stride < width * 4 || bgraPixels.Length < (height - 1) * stride + width * 4)
            return 0.0;

        double sumSq = 0;
        long count = (long)width * height;

        for (int y = 0; y < height; y++)
        {
            int rowStart = y * stride;
            for (int x = 0; x < width; x++)
            {
                int i = rowStart + x * 4;
                int luma = (29 * bgraPixels[i] + 150 * bgraPixels[i + 1] + 77 * bgraPixels[i + 2] + 128) >> 8;
                double diff = luma - meanBrightness;
                sumSq += diff * diff;
            }
        }

        return Math.Sqrt(sumSq / count);
    }

    public static double CalculateLaplacianVariance(ReadOnlySpan<byte> bgraPixels, int width, int height, int stride)
    {
        if (width < 3 || height < 3 || stride < width * 4 || bgraPixels.Length < (height - 1) * stride + width * 4)
            return 0.0;

        var gray = ToGrayscale(bgraPixels, width, height, stride);
        return CalculateLaplacianVariance(gray, width, height);
    }

    private static byte[] ToGrayscale(ReadOnlySpan<byte> bgraPixels, int width, int height, int stride)
    {
        var gray = new byte[width * height];
        for (int y = 0; y < height; y++)
        {
            int srcRow = y * stride;
            int dstRow = y * width;
            for (int x = 0; x < width; x++)
            {
                int i = srcRow + x * 4;
                gray[dstRow + x] = (byte)((29 * bgraPixels[i] + 150 * bgraPixels[i + 1] + 77 * bgraPixels[i + 2] + 128) >> 8);
            }
        }
        return gray;
    }

    private static double CalculateGrayscaleMean(ReadOnlySpan<byte> gray)
    {
        if (gray.Length == 0) return 0.0;
        long sum = 0;
        for (int i = 0; i < gray.Length; i++)
            sum += gray[i];
        return (double)sum / gray.Length;
    }

    private static double CalculateGrayscaleStdDev(ReadOnlySpan<byte> gray, double mean)
    {
        if (gray.Length == 0) return 0.0;
        double sumSq = 0;
        for (int i = 0; i < gray.Length; i++)
        {
            double d = gray[i] - mean;
            sumSq += d * d;
        }
        return Math.Sqrt(sumSq / gray.Length);
    }

    private static double CalculateLaplacianVariance(ReadOnlySpan<byte> gray, int width, int height)
    {
        if (width < 3 || height < 3 || gray.Length < width * height)
            return 0.0;

        long interiorCount = (long)(width - 2) * (height - 2);
        double sum = 0;
        double sumSq = 0;

        for (int y = 1; y < height - 1; y++)
        {
            int row = y * width;
            int up = row - width;
            int down = row + width;
            for (int x = 1; x < width - 1; x++)
            {
                int lap = gray[up + x] + gray[down + x] + gray[row + x - 1] + gray[row + x + 1] - 4 * gray[row + x];
                sum += lap;
                sumSq += (double)lap * lap;
            }
        }

        double mean = sum / interiorCount;
        double variance = (sumSq / interiorCount) - (mean * mean);
        return Math.Max(0.0, variance);
    }

    private static byte[] Downscale2xArea(ReadOnlySpan<byte> gray, int srcW, int srcH, int dstW, int dstH)
    {
        var dst = new byte[dstW * dstH];
        for (int y = 0; y < dstH; y++)
        {
            int sy = y * 2;
            int row0 = sy * srcW;
            int row1 = Math.Min(sy + 1, srcH - 1) * srcW;
            int dstRow = y * dstW;
            for (int x = 0; x < dstW; x++)
            {
                int sx = x * 2;
                int sx1 = Math.Min(sx + 1, srcW - 1);
                int avg = (gray[row0 + sx] + gray[row0 + sx1] + gray[row1 + sx] + gray[row1 + sx1] + 2) >> 2;
                dst[dstRow + x] = (byte)avg;
            }
        }
        return dst;
    }

    private static double CalculateEdgeDensity(ReadOnlySpan<byte> gray, int width, int height, int gradientThreshold)
    {
        if (width < 3 || height < 3 || gray.Length < width * height)
            return 0.0;

        int edgeCount = 0;
        for (int y = 1; y < height - 1; y++)
        {
            int row = y * width;
            int up = row - width;
            int down = row + width;
            for (int x = 1; x < width - 1; x++)
            {
                int gx = Math.Abs(gray[row + x + 1] - gray[row + x - 1]);
                int gy = Math.Abs(gray[down + x] - gray[up + x]);
                if (gx + gy >= gradientThreshold)
                    edgeCount++;
            }
        }

        return (double)edgeCount / (width * height);
    }

    public static byte[] EncodeBgraToBmp(ReadOnlySpan<byte> bgraPixels, int width, int height, int stride)
    {
        if (width <= 0 || height <= 0 || stride < width * 4)
            return Array.Empty<byte>();

        const int headerSize = 54;
        int rowBytes = width * 4;
        int imageBytes = rowBytes * height;
        var bmp = new byte[headerSize + imageBytes];

        // BITMAPFILEHEADER (14 bytes)
        bmp[0] = (byte)'B';
        bmp[1] = (byte)'M';
        BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(2, 4), bmp.Length);
        BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(10, 4), headerSize);

        // BITMAPINFOHEADER (40 bytes) — positive height = standard bottom-up DIB
        BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(14, 4), 40);
        BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(18, 4), width);
        BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(22, 4), height);
        BinaryPrimitives.WriteInt16LittleEndian(bmp.AsSpan(26, 2), 1);
        BinaryPrimitives.WriteInt16LittleEndian(bmp.AsSpan(28, 2), 32);
        BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(30, 4), 0); // BI_RGB
        BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(34, 4), imageBytes);

        for (int y = 0; y < height; y++)
        {
            var srcRow = bgraPixels.Slice((height - 1 - y) * stride, rowBytes);
            srcRow.CopyTo(bmp.AsSpan(headerSize + y * rowBytes, rowBytes));
        }

        return bmp;
    }

    internal static bool TryDecodeBmpToBgra(byte[]? data, out byte[] bgraPixels, out int width, out int height)
    {
        bgraPixels = Array.Empty<byte>();
        width = 0;
        height = 0;

        if (data == null || data.Length < 54 || data[0] != (byte)'B' || data[1] != (byte)'M')
            return false;

        int pixelOffset = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(10, 4));
        int infoSize = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(14, 4));
        if (infoSize < 40 || pixelOffset < 54 || pixelOffset >= data.Length)
            return false;

        int rawWidth = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(18, 4));
        int rawHeight = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(22, 4));
        short bpp = BinaryPrimitives.ReadInt16LittleEndian(data.AsSpan(28, 2));
        int compression = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(30, 4));

        if (rawWidth <= 0 || rawHeight == 0 || (bpp != 24 && bpp != 32) || compression != 0)
            return false;

        bool topDown = rawHeight < 0;
        width = rawWidth;
        height = Math.Abs(rawHeight);

        int srcStride = ((width * bpp + 31) / 32) * 4;
        if ((long)pixelOffset + (long)srcStride * height > data.Length)
            return false;

        int dstStride = width * 4;
        bgraPixels = new byte[dstStride * height];

        for (int y = 0; y < height; y++)
        {
            int srcY = topDown ? y : (height - 1 - y);
            int srcRow = pixelOffset + srcY * srcStride;
            int dstRow = y * dstStride;

            if (bpp == 32)
            {
                Buffer.BlockCopy(data, srcRow, bgraPixels, dstRow, dstStride);
                for (int x = 3; x < dstStride; x += 4)
                    bgraPixels[dstRow + x] = 0xFF;
            }
            else
            {
                for (int x = 0; x < width; x++)
                {
                    int s = srcRow + x * 3;
                    int d = dstRow + x * 4;
                    bgraPixels[d] = data[s];
                    bgraPixels[d + 1] = data[s + 1];
                    bgraPixels[d + 2] = data[s + 2];
                    bgraPixels[d + 3] = 0xFF;
                }
            }
        }

        return true;
    }

    #endregion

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
        catch (ObjectDisposedException) { }

        var task = Interlocked.Exchange(ref _previewTask, null);
        if (task != null)
        {
            try { task.Wait(500); } catch { }
        }

        lock (_lock)
        {
            try { _session?.Dispose(); }
            catch (Exception ex) { Debug.WriteLine($"[CameraTestService] Dispose release error: {ex.Message}"); }
            _session = null;
        }

        lock (_frameLock)
        {
            _latestBgraPixels = null;
        }

        try { cts?.Dispose(); }
        catch (ObjectDisposedException) { }

        GC.SuppressFinalize(this);
    }
}

public record CameraTestResult(
    CameraInfo Camera, CameraStatus Status, bool HasObstruction,
    double Brightness, string? ErrorMessage, DateTime TestedAt);
