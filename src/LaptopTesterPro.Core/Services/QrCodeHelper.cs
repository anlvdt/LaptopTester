using System.Security.Cryptography;
using System.Text;
using QRCoder;
using LaptopTesterPro.Core.Models;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Helper to generate QR codes for report verification.
/// The QR encodes a compact verification string: LTP|v3|{SN}|{Date}|{PassRate}|{Hash8}
/// Buyers can scan to verify the report hasn't been tampered with.
/// </summary>
public static class QrCodeHelper
{
    /// <summary>
    /// Generate a compact verification string for a report.
    /// Format: LTP|v3|{SerialNumber}|{Date}|{PassRate}%|{Hash8chars}
    /// When <paramref name="maskSensitiveData"/> is true, the serial is masked for sharing.
    /// </summary>
    public static string GenerateVerificationString(FullTestReport report, bool maskSensitiveData = false)
    {
        var testedCount = report.PassedTests + report.FailedTests + report.WarningTests;
        var passRate = testedCount > 0
            ? (double)report.PassedTests / testedCount * 100
            : (report.TotalTests > 0 ? (double)report.PassedTests / report.TotalTests * 100 : 0);

        var sn = report.System.SerialNumber ?? "N/A";
        if (maskSensitiveData)
            sn = ReportPrivacyHelper.MaskSerial(sn);
        var date = report.GeneratedAt.ToString("yyyyMMdd-HHmm");
        var rate = $"{passRate:F0}";

        // Hash = SHA256(SN + date + passRate + totalTests) truncated to 8 chars
        var hashInput = $"{sn}|{date}|{rate}|{report.TotalTests}|{report.PassedTests}|{report.FailedTests}";
        var hash = ComputeHash8(hashInput);

        return $"LTP|v3|{sn}|{date}|{rate}%|{hash}";
    }

    /// <summary>
    /// Generate QR code as PNG byte array.
    /// </summary>
    public static byte[] GenerateQrCodePng(string content, int pixelsPerModule = 4)
    {
        using var qrGenerator = new QRCodeGenerator();
        using var qrCodeData = qrGenerator.CreateQrCode(content, QRCodeGenerator.ECCLevel.M);
        using var qrCode = new PngByteQRCode(qrCodeData);
        return qrCode.GetGraphic(pixelsPerModule);
    }

    /// <summary>
    /// Generate QR code as base64 data URI for embedding in HTML.
    /// </summary>
    public static string GenerateQrCodeBase64DataUri(string content, int pixelsPerModule = 4)
    {
        var pngBytes = GenerateQrCodePng(content, pixelsPerModule);
        var base64 = Convert.ToBase64String(pngBytes);
        return $"data:image/png;base64,{base64}";
    }

    /// <summary>
    /// Generate QR code PNG bytes for a report.
    /// </summary>
    public static byte[] GenerateReportQrCode(FullTestReport report, int pixelsPerModule = 4, bool maskSensitiveData = false)
    {
        var verificationString = GenerateVerificationString(report, maskSensitiveData);
        return GenerateQrCodePng(verificationString, pixelsPerModule);
    }

    private static string ComputeHash8(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        // Take first 4 bytes → 8 hex chars
        return Convert.ToHexString(bytes, 0, 4).ToLowerInvariant();
    }
}
