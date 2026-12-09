using System.Diagnostics;
using System.Runtime.InteropServices;
using LaptopTesterPro.Core.Models;

namespace LaptopTesterPro.Core.Services;

internal interface ICameraCaptureSession : IDisposable
{
    bool IsOpen { get; }
    int Width { get; }
    int Height { get; }
    (bool HasFrame, bool FatalError, byte[]? Buffer, int Width, int Height, int Stride) TryReadFrame();
}

/// <summary>
/// Pure Win32 Video for Windows (avicap32.dll + msvfw32.dll) fallback camera capture.
/// Works on Windows PE images (NHV BOOT, Anhdv Boot) where Media Foundation mf.dll/mfreadwrite.dll
/// are stripped out, while usbvideo.sys + avicap32.dll + msvfw32.dll remain intact.
/// </summary>
internal sealed class VfwCameraSession : ICameraCaptureSession
{
    private const uint WS_POPUP = 0x80000000;
    private const uint WM_TIMER = 0x0113;
    private const uint WM_QUIT = 0x0012;
    private const uint WM_CAP_START = 0x0400;
    private const uint WM_CAP_SET_CALLBACK_FRAME = WM_CAP_START + 5;
    private const uint WM_CAP_DRIVER_CONNECT = WM_CAP_START + 10;
    private const uint WM_CAP_DRIVER_DISCONNECT = WM_CAP_START + 11;
    private const uint WM_CAP_GET_VIDEOFORMAT = WM_CAP_START + 44;
    private const uint WM_CAP_SET_VIDEOFORMAT = WM_CAP_START + 45;
    private const uint WM_CAP_SET_PREVIEW = WM_CAP_START + 50;
    private const uint WM_CAP_SET_OVERLAY = WM_CAP_START + 51;
    private const uint WM_CAP_GRAB_FRAME_NOSTOP = WM_CAP_START + 61;

    private const uint BI_RGB = 0;
    private const uint FOURCC_YUY2 = 0x32595559; // 'YUY2'
    private const uint FOURCC_UYVY = 0x59565955; // 'UYVY'
    private const uint FOURCC_NV12 = 0x3231564E; // 'NV12'
    private const uint FOURCC_I420 = 0x30323449; // 'I420'
    private const uint FOURCC_IYUV = 0x56555949; // 'IYUV'
    private const uint FOURCC_MJPG = 0x47504A4D; // 'MJPG'
    private const uint ICTYPE_VIDEO = 0x63646976; // 'vidc'
    private const uint ICMODE_DECOMPRESS = 2;
    private const uint ICM_DECOMPRESS_BEGIN = 0x4000 + 12;
    private const uint ICM_DECOMPRESS_END = 0x4000 + 14;
    private const uint TIMER_ID = 1;
    private const uint GRAB_INTERVAL_MS = 33;

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate IntPtr CapVideoStreamCallback(IntPtr hWnd, ref VIDEOHDR lpVHdr);

    [StructLayout(LayoutKind.Sequential)]
    private struct VIDEOHDR
    {
        public IntPtr lpData;
        public uint dwBufferLength;
        public uint dwBytesUsed;
        public uint dwTimeCaptured;
        public UIntPtr dwUser;
        public uint dwFlags;
        public UIntPtr dwReserved0;
        public UIntPtr dwReserved1;
        public UIntPtr dwReserved2;
        public UIntPtr dwReserved3;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public uint biSize;
        public int biWidth;
        public int biHeight;
        public ushort biPlanes;
        public ushort biBitCount;
        public uint biCompression;
        public uint biSizeImage;
        public int biXPelsPerMeter;
        public int biYPelsPerMeter;
        public uint biClrUsed;
        public uint biClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG
    {
        public IntPtr hwnd;
        public uint message;
        public UIntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public int ptX;
        public int ptY;
    }

    [DllImport("avicap32.dll", CharSet = CharSet.Unicode)]
    private static extern bool capGetDriverDescriptionW(
        ushort wDriverIndex,
        [Out] char[] lpszName,
        int cbName,
        [Out] char[] lpszVer,
        int cbVer);

    [DllImport("avicap32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr capCreateCaptureWindowW(
        string lpszWindowName,
        uint dwStyle,
        int x,
        int y,
        int nWidth,
        int nHeight,
        IntPtr hWndParent,
        int nID);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessage(IntPtr hWnd, uint msg, UIntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessage(IntPtr hWnd, uint msg, UIntPtr wParam, byte[]? lParam);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern UIntPtr SetTimer(IntPtr hWnd, UIntPtr nIDEvent, uint uElapse, IntPtr lpTimerFunc);

    [DllImport("user32.dll")]
    private static extern bool KillTimer(IntPtr hWnd, UIntPtr uIDEvent);

    [DllImport("user32.dll")]
    private static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref MSG lpMsg);

    [DllImport("user32.dll")]
    private static extern IntPtr DispatchMessage(ref MSG lpMsg);

    [DllImport("user32.dll")]
    private static extern bool PostThreadMessage(uint idThread, uint msg, UIntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("msvfw32.dll")]
    private static extern IntPtr ICOpen(uint fccType, uint fccHandler, uint wMode);

    [DllImport("msvfw32.dll")]
    private static extern int ICClose(IntPtr hic);

    [DllImport("msvfw32.dll")]
    private static extern IntPtr ICSendMessage(IntPtr hic, uint msg, ref BITMAPINFOHEADER dw1, ref BITMAPINFOHEADER dw2);

    [DllImport("msvfw32.dll")]
    private static extern int ICDecompress(
        IntPtr hic,
        uint dwFlags,
        ref BITMAPINFOHEADER lpbiFormat,
        byte[] lpData,
        ref BITMAPINFOHEADER lpbi,
        byte[] lpBits);

    private readonly object _frameLock = new();
    private readonly ManualResetEventSlim _readyEvent = new(false);
    private readonly ManualResetEventSlim _firstFrameEvent = new(false);

    private Thread? _thread;
    private uint _threadId;
    private IntPtr _capHwnd;
    private IntPtr _mjpegHic;
    private BITMAPINFOHEADER _mjpegInHeader;
    private BITMAPINFOHEADER _mjpegOutHeader;
    private byte[] _mjpegSrcBuffer = Array.Empty<byte>();
    private byte[] _mjpegRgb24Buffer = Array.Empty<byte>();

    private CapVideoStreamCallback? _frameCallback;
    private GCHandle _selfPin;

    private BITMAPINFOHEADER _format;
    private byte[]? _latestFrame;
    private byte[]? _decodeScratch;
    private byte[]? _readScratch;
    private bool _hasNewFrame;
    private volatile bool _openSucceeded;
    private volatile bool _fatal;
    private volatile bool _disposed;

    public static string LastOpenDiagnostic { get; private set; } = "";
    public bool IsOpen => !_disposed && _openSucceeded && !_fatal;
    public int Width { get; private set; }
    public int Height { get; private set; }

    private VfwCameraSession() { }

    public static List<CameraInfo> EnumerateCameras()
    {
        var list = new List<CameraInfo>();
        if (!OperatingSystem.IsWindows())
            return list;

        try
        {
            var nameBuf = new char[256];
            var verBuf = new char[256];
            for (ushort i = 0; i < 10; i++)
            {
                Array.Clear(nameBuf);
                Array.Clear(verBuf);
                if (!capGetDriverDescriptionW(i, nameBuf, nameBuf.Length, verBuf, verBuf.Length))
                    continue;

                var name = new string(nameBuf).TrimEnd('\0').Trim();
                var ver = new string(verBuf).TrimEnd('\0').Trim();
                if (string.IsNullOrWhiteSpace(name))
                    name = $"VFW Camera {i}";
                else if (!string.IsNullOrWhiteSpace(ver) &&
                         !name.Contains(ver, StringComparison.OrdinalIgnoreCase) &&
                         name.StartsWith("Microsoft WDM", StringComparison.OrdinalIgnoreCase))
                    name = $"{name} ({ver})";

                list.Add(new CameraInfo(name, $"VFW\\{i}", true));
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[VfwCameraSession] EnumerateCameras failed: {ex.Message}");
        }

        return list;
    }

    public static VfwCameraSession? TryOpen(int preferredIndex)
    {
        if (!OperatingSystem.IsWindows())
        {
            LastOpenDiagnostic = "VFW: skipped (non-Windows)";
            return null;
        }

        LastOpenDiagnostic = "VFW: starting";
        var session = new VfwCameraSession();
        if (session.Start(preferredIndex))
            return session;

        session.Dispose();
        return null;
    }

    private bool Start(int preferredIndex)
    {
        _selfPin = GCHandle.Alloc(this);
        _frameCallback = OnFrameCallback;

        _thread = new Thread(() => CaptureThreadProc(preferredIndex))
        {
            IsBackground = true,
            Name = "LaptopTester-VfwCamera"
        };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();

        if (!_readyEvent.Wait(4000) || !_openSucceeded)
            return false;

        // Wait briefly for the first decoded frame so GetCameras/StartPreview behaves identically to MF
        _firstFrameEvent.Wait(3000);
        return !_disposed && _openSucceeded;
    }

    private void CaptureThreadProc(int preferredIndex)
    {
        _threadId = GetCurrentThreadId();
        IntPtr hwnd = IntPtr.Zero;

        try
        {
            hwnd = capCreateCaptureWindowW("LaptopTesterVfwCap", WS_POPUP, -32000, -32000, 1, 1, IntPtr.Zero, 0);
            if (hwnd == IntPtr.Zero)
            {
                LastOpenDiagnostic = $"VFW: capCreateCaptureWindowW failed (err={Marshal.GetLastWin32Error()})";
                return;
            }

            _capHwnd = hwnd;

            int connectedIdx = -1;
            var candidates = new List<int>();
            if (preferredIndex >= 0 && preferredIndex < 10)
                candidates.Add(preferredIndex);
            for (int i = 0; i < 4; i++)
            {
                if (!candidates.Contains(i))
                    candidates.Add(i);
            }

            foreach (var idx in candidates)
            {
                if (SendMessage(hwnd, WM_CAP_DRIVER_CONNECT, (UIntPtr)(uint)idx, IntPtr.Zero) != IntPtr.Zero)
                {
                    connectedIdx = idx;
                    break;
                }
            }

            if (connectedIdx < 0)
            {
                LastOpenDiagnostic = $"VFW: WM_CAP_DRIVER_CONNECT failed for indices [{string.Join(",", candidates)}]";
                return;
            }

            SendMessage(hwnd, WM_CAP_SET_PREVIEW, UIntPtr.Zero, IntPtr.Zero);
            SendMessage(hwnd, WM_CAP_SET_OVERLAY, UIntPtr.Zero, IntPtr.Zero);

            if (!NegotiateFormat(hwnd))
            {
                LastOpenDiagnostic = $"VFW: NegotiateFormat failed on idx={connectedIdx}";
                return;
            }

            var cbPtr = Marshal.GetFunctionPointerForDelegate(_frameCallback!);
            if (SendMessage(hwnd, WM_CAP_SET_CALLBACK_FRAME, UIntPtr.Zero, cbPtr) == IntPtr.Zero)
            {
                LastOpenDiagnostic = $"VFW: WM_CAP_SET_CALLBACK_FRAME failed on idx={connectedIdx}";
                return;
            }

            SetTimer(hwnd, (UIntPtr)TIMER_ID, GRAB_INTERVAL_MS, IntPtr.Zero);

            Width = Math.Abs(_format.biWidth);
            Height = Math.Abs(_format.biHeight);
            _openSucceeded = Width > 0 && Height > 0;
            LastOpenDiagnostic = _openSucceeded
                ? $"VFW: OK idx={connectedIdx} {Width}x{Height} fourcc=0x{_format.biCompression:X8} bitCount={_format.biBitCount}"
                : $"VFW: invalid dimensions {Width}x{Height}";
            _readyEvent.Set();

            if (!_openSucceeded)
                return;

            // Trigger an immediate initial grab before waiting for the timer tick
            SendMessage(hwnd, WM_CAP_GRAB_FRAME_NOSTOP, UIntPtr.Zero, IntPtr.Zero);

            while (!_disposed && GetMessage(out MSG msg, IntPtr.Zero, 0, 0) > 0)
            {
                if (msg.message == WM_TIMER && !_disposed)
                {
                    SendMessage(hwnd, WM_CAP_GRAB_FRAME_NOSTOP, UIntPtr.Zero, IntPtr.Zero);
                }
                TranslateMessage(ref msg);
                DispatchMessage(ref msg);
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[VfwCameraSession] Thread error: {ex.Message}");
            LastOpenDiagnostic = $"VFW: exception {ex.GetType().Name}: {ex.Message}";
            _fatal = true;
        }
        finally
        {
            _readyEvent.Set();

            if (_mjpegHic != IntPtr.Zero)
            {
                try
                {
                    ICSendMessage(_mjpegHic, ICM_DECOMPRESS_END, ref _mjpegInHeader, ref _mjpegOutHeader);
                    ICClose(_mjpegHic);
                }
                catch { }
                _mjpegHic = IntPtr.Zero;
            }

            if (hwnd != IntPtr.Zero)
            {
                try { KillTimer(hwnd, (UIntPtr)TIMER_ID); } catch { }
                try { SendMessage(hwnd, WM_CAP_SET_CALLBACK_FRAME, UIntPtr.Zero, IntPtr.Zero); } catch { }
                try { SendMessage(hwnd, WM_CAP_DRIVER_DISCONNECT, UIntPtr.Zero, IntPtr.Zero); } catch { }
                try { DestroyWindow(hwnd); } catch { }
                _capHwnd = IntPtr.Zero;
            }
        }
    }

    private bool NegotiateFormat(IntPtr hwnd)
    {
        if (!TryReadVideoFormat(hwnd, out var current))
            return false;

        if (!IsSupportedDirectFormat(current.biCompression, current.biBitCount))
        {
            // Prefer YUY2 640x480 then RGB24 640x480 so no external ICM codec is needed
            if (!TrySetVideoFormat(hwnd, 640, 480, 16, FOURCC_YUY2) &&
                !TrySetVideoFormat(hwnd, 640, 480, 24, BI_RGB))
            {
                // Keep whatever native format (e.g. MJPG) the driver provided
                Debug.WriteLine("[VfwCameraSession] Keeping native compressed video format");
            }

            if (!TryReadVideoFormat(hwnd, out current))
                return false;
        }

        _format = current;
        if (_format.biCompression == FOURCC_MJPG)
        {
            InitMjpegDecompressor(_format);
        }

        return Math.Abs(_format.biWidth) > 0 && Math.Abs(_format.biHeight) > 0;
    }

    private static bool TryReadVideoFormat(IntPtr hwnd, out BITMAPINFOHEADER header)
    {
        header = default;
        int size = (int)SendMessage(hwnd, WM_CAP_GET_VIDEOFORMAT, UIntPtr.Zero, (byte[]?)null);
        int minSize = Marshal.SizeOf<BITMAPINFOHEADER>();
        if (size < minSize)
            return false;

        var buf = new byte[size];
        int copied = (int)SendMessage(hwnd, WM_CAP_GET_VIDEOFORMAT, (UIntPtr)(uint)buf.Length, buf);
        if (copied < minSize)
            return false;

        var handle = GCHandle.Alloc(buf, GCHandleType.Pinned);
        try
        {
            header = Marshal.PtrToStructure<BITMAPINFOHEADER>(handle.AddrOfPinnedObject());
            return true;
        }
        finally
        {
            handle.Free();
        }
    }

    private static bool TrySetVideoFormat(IntPtr hwnd, int width, int height, ushort bitCount, uint compression)
    {
        int size = Marshal.SizeOf<BITMAPINFOHEADER>();
        var hdr = new BITMAPINFOHEADER
        {
            biSize = (uint)size,
            biWidth = width,
            biHeight = height,
            biPlanes = 1,
            biBitCount = bitCount,
            biCompression = compression,
            biSizeImage = (uint)(width * height * bitCount / 8)
        };

        var buf = new byte[size];
        var handle = GCHandle.Alloc(buf, GCHandleType.Pinned);
        try
        {
            Marshal.StructureToPtr(hdr, handle.AddrOfPinnedObject(), false);
        }
        finally
        {
            handle.Free();
        }

        return SendMessage(hwnd, WM_CAP_SET_VIDEOFORMAT, (UIntPtr)(uint)buf.Length, buf) != IntPtr.Zero;
    }

    private void InitMjpegDecompressor(BITMAPINFOHEADER inFmt)
    {
        try
        {
            int w = Math.Abs(inFmt.biWidth);
            int h = Math.Abs(inFmt.biHeight);
            int rgbStride = ((w * 3) + 3) & ~3;

            var outFmt = new BITMAPINFOHEADER
            {
                biSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>(),
                biWidth = w,
                biHeight = h, // bottom-up 24-bit BGR
                biPlanes = 1,
                biBitCount = 24,
                biCompression = BI_RGB,
                biSizeImage = (uint)(rgbStride * h)
            };

            var hic = ICOpen(ICTYPE_VIDEO, FOURCC_MJPG, ICMODE_DECOMPRESS);
            if (hic == IntPtr.Zero)
                return;

            var beginRes = ICSendMessage(hic, ICM_DECOMPRESS_BEGIN, ref inFmt, ref outFmt);
            if (beginRes != IntPtr.Zero)
            {
                ICClose(hic);
                return;
            }

            _mjpegHic = hic;
            _mjpegInHeader = inFmt;
            _mjpegOutHeader = outFmt;
            _mjpegRgb24Buffer = new byte[rgbStride * h];
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[VfwCameraSession] InitMjpegDecompressor failed: {ex.Message}");
        }
    }

    private IntPtr OnFrameCallback(IntPtr hWnd, ref VIDEOHDR lpVHdr)
    {
        if (_disposed || lpVHdr.lpData == IntPtr.Zero || lpVHdr.dwBytesUsed == 0)
            return IntPtr.Zero;

        try
        {
            int w = Math.Abs(_format.biWidth);
            int h = Math.Abs(_format.biHeight);
            if (w <= 0 || h <= 0 || w > 7680 || h > 4320)
                return IntPtr.Zero;

            int len = checked((int)Math.Min(lpVHdr.dwBytesUsed, int.MaxValue));
            int needed = w * h * 4;
            if (_decodeScratch == null || _decodeScratch.Length != needed)
                _decodeScratch = new byte[needed];
            byte[] tempOut = _decodeScratch;

            bool ok = false;
            unsafe
            {
                var srcSpan = new ReadOnlySpan<byte>(lpVHdr.lpData.ToPointer(), len);
                if (_format.biCompression == FOURCC_MJPG && _mjpegHic != IntPtr.Zero)
                {
                    if (_mjpegSrcBuffer.Length < len)
                        _mjpegSrcBuffer = new byte[len];
                    srcSpan.CopyTo(_mjpegSrcBuffer);
                    _mjpegInHeader.biSizeImage = (uint)len;

                    if (ICDecompress(_mjpegHic, 0, ref _mjpegInHeader, _mjpegSrcBuffer, ref _mjpegOutHeader, _mjpegRgb24Buffer) == 0)
                    {
                        ok = ConvertVfwFrameToBgra32(
                            _mjpegRgb24Buffer,
                            _mjpegOutHeader.biWidth,
                            _mjpegOutHeader.biHeight,
                            24,
                            BI_RGB,
                            tempOut);
                    }
                }
                else
                {
                    ok = ConvertVfwFrameToBgra32(
                        srcSpan,
                        _format.biWidth,
                        _format.biHeight,
                        _format.biBitCount,
                        _format.biCompression,
                        tempOut);
                }
            }

            if (ok)
            {
                lock (_frameLock)
                {
                    if (_latestFrame == null || _latestFrame.Length != tempOut.Length)
                        _latestFrame = new byte[tempOut.Length];
                    Buffer.BlockCopy(tempOut, 0, _latestFrame, 0, tempOut.Length);
                    _hasNewFrame = true;
                }
                _firstFrameEvent.Set();
            }
        }
        catch
        {
            // Keep capture loop alive even if an individual frame is malformed
        }

        return (IntPtr)1;
    }

    public (bool HasFrame, bool FatalError, byte[]? Buffer, int Width, int Height, int Stride) TryReadFrame()
    {
        if (_disposed)
            return (false, true, null, 0, 0, 0);
        if (_fatal)
            return (false, true, null, 0, 0, 0);

        lock (_frameLock)
        {
            if (!_hasNewFrame || _latestFrame == null || Width <= 0 || Height <= 0)
                return (false, false, null, Width, Height, Width * 4);

            int size = Width * Height * 4;
            if (_readScratch == null || _readScratch.Length != size)
                _readScratch = new byte[size];

            Buffer.BlockCopy(_latestFrame, 0, _readScratch, 0, size);
            _hasNewFrame = false;
            return (true, false, _readScratch, Width, Height, Width * 4);
        }
    }

    private static bool IsSupportedDirectFormat(uint compression, ushort bitCount)
    {
        if (compression == BI_RGB && (bitCount == 24 || bitCount == 32))
            return true;
        return compression is FOURCC_YUY2 or FOURCC_UYVY or FOURCC_NV12 or FOURCC_I420 or FOURCC_IYUV;
    }

    internal static bool ConvertVfwFrameToBgra32(
        ReadOnlySpan<byte> src,
        int signedWidth,
        int signedHeight,
        int bitCount,
        uint compression,
        byte[] destBgra)
    {
        int width = Math.Abs(signedWidth);
        int height = Math.Abs(signedHeight);
        if (width <= 0 || height <= 0 || destBgra.Length < width * height * 4)
            return false;

        bool topDown = signedHeight < 0;

        if (compression == BI_RGB && bitCount == 24)
        {
            int srcStride = ((width * 3) + 3) & ~3;
            if (src.Length < srcStride * height)
                return false;

            for (int y = 0; y < height; y++)
            {
                int srcY = topDown ? y : (height - 1 - y);
                int srcRow = srcY * srcStride;
                int dstRow = y * width * 4;
                for (int x = 0; x < width; x++)
                {
                    int si = srcRow + x * 3;
                    int di = dstRow + x * 4;
                    destBgra[di] = src[si];
                    destBgra[di + 1] = src[si + 1];
                    destBgra[di + 2] = src[si + 2];
                    destBgra[di + 3] = 0xFF;
                }
            }
            return true;
        }

        if (compression == BI_RGB && bitCount == 32)
        {
            int srcStride = width * 4;
            if (src.Length < srcStride * height)
                return false;

            for (int y = 0; y < height; y++)
            {
                int srcY = topDown ? y : (height - 1 - y);
                int srcRow = srcY * srcStride;
                int dstRow = y * srcStride;
                src.Slice(srcRow, srcStride).CopyTo(destBgra.AsSpan(dstRow, srcStride));
                for (int a = dstRow + 3; a < dstRow + srcStride; a += 4)
                {
                    destBgra[a] = 0xFF;
                }
            }
            return true;
        }

        if (compression == FOURCC_YUY2)
        {
            int needed = width * height * 2;
            if (src.Length < needed)
                return false;

            for (int y = 0; y < height; y++)
            {
                int rowIn = y * width * 2;
                int rowOut = y * width * 4;
                for (int x = 0; x + 1 < width; x += 2)
                {
                    int si = rowIn + x * 2;
                    byte y0 = src[si];
                    byte u = src[si + 1];
                    byte y1 = src[si + 2];
                    byte v = src[si + 3];

                    WriteYuvPixel(destBgra, rowOut + x * 4, y0, u, v);
                    WriteYuvPixel(destBgra, rowOut + (x + 1) * 4, y1, u, v);
                }
            }
            return true;
        }

        if (compression == FOURCC_UYVY)
        {
            int needed = width * height * 2;
            if (src.Length < needed)
                return false;

            for (int y = 0; y < height; y++)
            {
                int rowIn = y * width * 2;
                int rowOut = y * width * 4;
                for (int x = 0; x + 1 < width; x += 2)
                {
                    int si = rowIn + x * 2;
                    byte u = src[si];
                    byte y0 = src[si + 1];
                    byte v = src[si + 2];
                    byte y1 = src[si + 3];

                    WriteYuvPixel(destBgra, rowOut + x * 4, y0, u, v);
                    WriteYuvPixel(destBgra, rowOut + (x + 1) * 4, y1, u, v);
                }
            }
            return true;
        }

        if (compression == FOURCC_NV12)
        {
            int yPlaneSize = width * height;
            int uvPlaneSize = width * (height / 2);
            if (src.Length < yPlaneSize + uvPlaneSize)
                return false;

            for (int y = 0; y < height; y++)
            {
                int yRow = y * width;
                int uvRow = yPlaneSize + (y / 2) * width;
                int dstRow = y * width * 4;
                for (int x = 0; x < width; x++)
                {
                    int uvIdx = uvRow + (x & ~1);
                    byte yVal = src[yRow + x];
                    byte uVal = src[uvIdx];
                    byte vVal = src[uvIdx + 1];
                    WriteYuvPixel(destBgra, dstRow + x * 4, yVal, uVal, vVal);
                }
            }
            return true;
        }

        if (compression is FOURCC_I420 or FOURCC_IYUV)
        {
            int yPlaneSize = width * height;
            int chromaW = width / 2;
            int chromaH = height / 2;
            int chromaSize = chromaW * chromaH;
            if (src.Length < yPlaneSize + chromaSize * 2)
                return false;

            int uBase = yPlaneSize;
            int vBase = yPlaneSize + chromaSize;
            for (int y = 0; y < height; y++)
            {
                int yRow = y * width;
                int cRow = (y / 2) * chromaW;
                int dstRow = y * width * 4;
                for (int x = 0; x < width; x++)
                {
                    int cIdx = cRow + (x / 2);
                    byte yVal = src[yRow + x];
                    byte uVal = src[uBase + cIdx];
                    byte vVal = src[vBase + cIdx];
                    WriteYuvPixel(destBgra, dstRow + x * 4, yVal, uVal, vVal);
                }
            }
            return true;
        }

        return false;
    }

    private static void WriteYuvPixel(byte[] dest, int offset, byte y, byte u, byte v)
    {
        int c = y - 16;
        int d = u - 128;
        int e = v - 128;

        int r = (298 * c + 409 * e + 128) >> 8;
        int g = (298 * c - 100 * d - 208 * e + 128) >> 8;
        int b = (298 * c + 516 * d + 128) >> 8;

        dest[offset] = (byte)Math.Clamp(b, 0, 255);
        dest[offset + 1] = (byte)Math.Clamp(g, 0, 255);
        dest[offset + 2] = (byte)Math.Clamp(r, 0, 255);
        dest[offset + 3] = 0xFF;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (_threadId != 0)
        {
            try { PostThreadMessage(_threadId, WM_QUIT, UIntPtr.Zero, IntPtr.Zero); }
            catch { }
        }

        try
        {
            _thread?.Join(1500);
        }
        catch { }

        _firstFrameEvent.Set();
        _readyEvent.Dispose();
        _firstFrameEvent.Dispose();

        if (_selfPin.IsAllocated)
            _selfPin.Free();
    }
}
