using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.Views;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class VfwCameraSessionTests
{
    [Fact]
    public void ConvertVfwFrameToBgra32_BottomUpRgb24_FlipsRowsAndForcesOpaqueAlpha()
    {
        // 2x2 bottom-up 24-bit BGR: row0 in buffer = bottom row (green), row1 = top row (blue)
        // Row stride for 2 pixels * 3 = 6 bytes padded to 4-byte boundary -> 8 bytes per row.
        byte[] src =
        [
            0x00, 0xFF, 0x00,   0x00, 0xFF, 0x00,   0x00, 0x00, // bottom row: Green
            0xFF, 0x00, 0x00,   0xFF, 0x00, 0x00,   0x00, 0x00  // top row: Blue
        ];
        var dst = new byte[2 * 2 * 4];

        bool ok = VfwCameraSession.ConvertVfwFrameToBgra32(src, 2, 2, 24, 0, dst);

        Assert.True(ok);
        // Top-left pixel (y=0) must be Blue with Alpha=255
        Assert.Equal(0xFF, dst[0]);
        Assert.Equal(0x00, dst[1]);
        Assert.Equal(0x00, dst[2]);
        Assert.Equal(0xFF, dst[3]);

        // Bottom-left pixel (y=1) must be Green with Alpha=255
        int row1 = 2 * 4;
        Assert.Equal(0x00, dst[row1]);
        Assert.Equal(0xFF, dst[row1 + 1]);
        Assert.Equal(0x00, dst[row1 + 2]);
        Assert.Equal(0xFF, dst[row1 + 3]);
    }

    [Fact]
    public void ConvertVfwFrameToBgra32_TopDownRgb24_PreservesRowOrder()
    {
        byte[] src =
        [
            0x00, 0x00, 0xFF,   0x00, 0x00, 0xFF,   0x00, 0x00, // top row: Red
            0xFF, 0x00, 0x00,   0xFF, 0x00, 0x00,   0x00, 0x00  // bottom row: Blue
        ];
        var dst = new byte[2 * 2 * 4];

        bool ok = VfwCameraSession.ConvertVfwFrameToBgra32(src, 2, -2, 24, 0, dst);

        Assert.True(ok);
        Assert.Equal((byte)0x00, dst[0]);
        Assert.Equal((byte)0x00, dst[1]);
        Assert.Equal((byte)0xFF, dst[2]);
        Assert.Equal((byte)0xFF, dst[3]);
    }

    [Fact]
    public void ConvertVfwFrameToBgra32_Bgra32_SetsOpaqueAlpha()
    {
        byte[] src =
        [
            10, 20, 30, 0,
            40, 50, 60, 0
        ];
        var dst = new byte[2 * 1 * 4];

        bool ok = VfwCameraSession.ConvertVfwFrameToBgra32(src, 2, -1, 32, 0, dst);

        Assert.True(ok);
        Assert.Equal(new byte[] { 10, 20, 30, 255, 40, 50, 60, 255 }, dst);
    }

    [Theory]
    [InlineData(0x32595559u)] // YUY2
    [InlineData(0x59565955u)] // UYVY
    public void ConvertVfwFrameToBgra32_PackedYuv422_DecodesBrightNeutralGray(uint fourCc)
    {
        // Y=235, U=128, V=128 -> near white across 2x2 image
        byte[] src = fourCc == 0x32595559u
            ? [235, 128, 235, 128, 235, 128, 235, 128]
            : [128, 235, 128, 235, 128, 235, 128, 235];
        var dst = new byte[2 * 2 * 4];

        bool ok = VfwCameraSession.ConvertVfwFrameToBgra32(src, 2, 2, 16, fourCc, dst);

        Assert.True(ok);
        Assert.InRange(dst[0], 245, 255);
        Assert.InRange(dst[1], 245, 255);
        Assert.InRange(dst[2], 245, 255);
        Assert.Equal(255, dst[3]);
    }

    [Theory]
    [InlineData(0x3231564Eu)] // NV12
    [InlineData(0x30323449u)] // I420
    public void ConvertVfwFrameToBgra32_PlanarYuv420_DecodesMidGray(uint fourCc)
    {
        // 2x2 Y plane (4 bytes of Y=128) + 2 bytes of UV (U=128, V=128)
        byte[] src = [128, 128, 128, 128, 128, 128];
        var dst = new byte[2 * 2 * 4];

        bool ok = VfwCameraSession.ConvertVfwFrameToBgra32(src, 2, 2, 12, fourCc, dst);

        Assert.True(ok);
        Assert.InRange(dst[0], 125, 136);
        Assert.InRange(dst[1], 125, 136);
        Assert.InRange(dst[2], 125, 136);
        Assert.Equal(255, dst[3]);
    }

    [Fact]
    public void EnumerateCameras_DoesNotThrow()
    {
        var cameras = VfwCameraSession.EnumerateCameras();
        Assert.NotNull(cameras);
    }

    [Fact]
    public void MainWindow_ComputeMaximizedOverscanMargin_CompensatesOsBorderOverscan()
    {
        Thickness overscan = MainWindow.ComputeMaximizedOverscanMargin(1936, 1066, 1920, 1040);
        Assert.Equal(8.0, overscan.Left);
        Assert.Equal(12.0, overscan.Top); // clamped from 13 to 12
        Assert.Equal(8.0, overscan.Right);
        Assert.Equal(12.0, overscan.Bottom);

        Thickness exact = MainWindow.ComputeMaximizedOverscanMargin(1920, 1040, 1920, 1040);
        Assert.Equal(new Thickness(0), exact);
    }

    [Fact]
    public void WinPeSelfTestRunner_FormatTextReport_ContainsHeaderAndAllStatuses()
    {
        var report = new SelfTestReport(
            AppVersion: "4.0.2",
            StartedUtc: new DateTime(2026, 12, 9, 10, 0, 0, DateTimeKind.Utc),
            FinishedUtc: new DateTime(2026, 12, 9, 10, 0, 5, DateTimeKind.Utc),
            IsWinPe: true,
            IsReadOnlyMode: false,
            OsVersion: "Windows 11 PE",
            WmiCanConnect: true,
            WindowGeometry: "1936x1066 state=Maximized",
            PassedCount: 1,
            WarnCount: 1,
            FailedCount: 0,
            Checks:
            [
                new SelfTestCheckResult("Core.Camera", "PASS", "Backend=Vfw Res=640x480", 420),
                new SelfTestCheckResult("Core.BatteryAndCharger", "WARN", "No battery", 12)
            ]);

        string text = WinPeSelfTestRunner.FormatTextReport(report);

        Assert.Contains("LaptopTester v4.0.2", text);
        Assert.Contains("WinPE=True", text);
        Assert.Contains("[PASS] Core.Camera", text);
        Assert.Contains("[WARN] Core.BatteryAndCharger", text);
        Assert.Contains("PASS=1, WARN=1, FAIL=0", text);
    }

    [Fact]
    public void CameraTestService_DefaultDiagnostics_AreInitialized()
    {
        using var svc = new CameraTestService();
        Assert.Equal("None", svc.ActiveBackendName);
        Assert.Equal(string.Empty, svc.LastOpenDiagnostic);
    }

    [Theory]
    [InlineData("High Definition Audio Device", "MEDIA", false)]
    [InlineData("Realtek(R) Audio", "Media", false)]
    [InlineData("HP HD Camera", "Camera", true)]
    [InlineData("Integrated Webcam", "MEDIA", true)]
    [InlineData("USB2.0 VGA UVC WebCam", "Image", true)]
    public void CameraTestService_IsLikelyCameraPnpDevice_RejectsAudioFalsePositives(
        string name, string pnpClass, bool expected)
    {
        Assert.Equal(expected, CameraTestService.IsLikelyCameraPnpDevice(name, pnpClass));
    }

    [Fact]
    public void WinPeSelfTestRunner_CaptureVisualToPng_WritesValidPng()
    {
        if (!OperatingSystem.IsWindows())
            return;

        var tempFile = Path.Combine(Path.GetTempPath(), $"lt-png-test-{Guid.NewGuid():N}.png");
        Exception? threadEx = null;
        string? capError = null;
        bool captured = false;

        var t = new Thread(() =>
        {
            try
            {
                var border = new Border
                {
                    Width = 320,
                    Height = 180,
                    Background = Brushes.DarkSlateBlue,
                    Child = new TextBlock
                    {
                        Text = "WinPE Screenshot Test",
                        Foreground = Brushes.White
                    }
                };
                border.Measure(new Size(320, 180));
                border.Arrange(new Rect(0, 0, 320, 180));
                border.UpdateLayout();

                captured = WinPeSelfTestRunner.CaptureVisualToPng(border, tempFile, out capError);
            }
            catch (Exception ex)
            {
                threadEx = ex;
            }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();

        try
        {
            Assert.Null(threadEx);
            Assert.True(captured, capError ?? "CaptureVisualToPng returned false");
            Assert.True(File.Exists(tempFile));
            var header = File.ReadAllBytes(tempFile);
            Assert.True(header.Length > 100);
            Assert.Equal((byte)0x89, header[0]);
            Assert.Equal((byte)'P', header[1]);
            Assert.Equal((byte)'N', header[2]);
            Assert.Equal((byte)'G', header[3]);
        }
        finally
        {
            try { if (File.Exists(tempFile)) File.Delete(tempFile); } catch { }
        }
    }
}
