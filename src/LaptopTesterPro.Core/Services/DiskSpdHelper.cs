using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Xml;
using System.Xml.Linq;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Optional integration with Microsoft Diskspd (MIT license) for industry-standard storage benchmarks.
/// If diskspd.exe exists in app folder, uses it for storage speed test.
/// Otherwise falls back to self-contained test.
/// 
/// Diskspd: https://github.com/microsoft/diskspd (MIT License)
/// </summary>
public static class DiskSpdHelper
{
    private static readonly string[] SearchPaths = new[]
    {
        Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "diskspd.exe"),
        Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tools", "diskspd.exe"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "diskspd", "diskspd.exe"),
    };

    /// <summary>
    /// Check if diskspd.exe is available.
    /// </summary>
    public static bool IsAvailable() => FindDiskSpd() != null;

    /// <summary>
    /// Run Diskspd storage benchmark on a drive.
    /// Returns structured results comparable with industry benchmarks.
    /// 
    /// Default parameters:
    /// -b4K -t4 -o32 -d10 -r -w30 -Sh -L → 4K block, 4 threads, 32 outstanding,
    /// 10 seconds, random, 30% write, disable software caching, latency stats
    /// </summary>
    public static async Task<DiskSpdResult?> RunBenchmarkAsync(
        string driveLetter,
        int durationSeconds = 10,
        CancellationToken ct = default)
    {
        var diskspdPath = FindDiskSpd();
        if (diskspdPath == null) return null;

        // Never benchmark a fallback volume while labelling the result as the
        // requested drive. If the requested volume is not writable, decline.
        if (!TryCreateTargetWorkDirectory(driveLetter, out var workDir))
            return null;

        var testFile = Path.Combine(workDir, $"LTP_diskspd_{Guid.NewGuid():N}.dat");
        try
        {
            var passSeconds = Math.Max(2, durationSeconds / 2);
            var (seqWriteArgs, seqReadArgs, randWriteArgs, randReadArgs) = BuildCommandArgs(testFile, passSeconds);

            // Separate pure write (-w100) and pure read (-w0) passes so reads/writes don't distort each other
            var seqWrite = await RunDiskSpdCommandAsync(diskspdPath, seqWriteArgs, ct).ConfigureAwait(false);
            var seqRead = await RunDiskSpdCommandAsync(diskspdPath, seqReadArgs, ct).ConfigureAwait(false);
            var randWrite = await RunDiskSpdCommandAsync(diskspdPath, randWriteArgs, ct).ConfigureAwait(false);
            var randRead = await RunDiskSpdCommandAsync(diskspdPath, randReadArgs, ct).ConfigureAwait(false);

            if (seqRead == null && seqWrite == null && randRead == null && randWrite == null)
                return null;

            return new DiskSpdResult(
                DriveLetter: driveLetter,
                SeqReadMBps: seqRead?.ReadMBps ?? 0,
                SeqWriteMBps: seqWrite?.WriteMBps ?? 0,
                RandomReadIOPS: randRead?.ReadIOPS ?? 0,
                RandomWriteIOPS: randWrite?.WriteIOPS ?? 0,
                AvgLatencyMs: randRead?.AvgLatencyMs ?? 0,
                Source: "Diskspd (Microsoft)"
            );
        }
        finally
        {
            try { if (File.Exists(testFile)) File.Delete(testFile); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[DiskSpdHelper] Test file delete failed: {ex.Message}"); }
        }
    }

    internal static (string SeqWriteArgs, string SeqReadArgs, string RandWriteArgs, string RandReadArgs) BuildCommandArgs(
        string testFile, int passDurationSeconds)
    {
        const string fileSizeArg = "-c256M";
        var d = Math.Max(1, passDurationSeconds);
        return (
            SeqWriteArgs: $"{fileSizeArg} -b1M -t2 -o16 -d{d} -w100 -Sh -L -Rxml \"{testFile}\"",
            SeqReadArgs: $"{fileSizeArg} -b1M -t2 -o16 -d{d} -w0 -Sh -L -Rxml \"{testFile}\"",
            RandWriteArgs: $"{fileSizeArg} -b4K -t4 -o32 -d{d} -r -w100 -Sh -L -Rxml \"{testFile}\"",
            RandReadArgs: $"{fileSizeArg} -b4K -t4 -o32 -d{d} -r -w0 -Sh -L -Rxml \"{testFile}\""
        );
    }

    private static async Task<DiskSpdRaw?> RunDiskSpdCommandAsync(string exePath, string args, CancellationToken ct)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = exePath,
                Arguments = args,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = Process.Start(psi);
            if (process == null) return null;

            try
            {
                var stdoutTask = process.StandardOutput.ReadToEndAsync(ct);
                var stderrTask = process.StandardError.ReadToEndAsync(ct);
                await Task.WhenAll(stdoutTask, stderrTask, process.WaitForExitAsync(ct)).ConfigureAwait(false);

                if (process.ExitCode != 0) return null;

                return ParseDiskSpdXml(stdoutTask.Result);
            }
            catch (OperationCanceledException)
            {
                try { process.Kill(entireProcessTree: true); } catch { /* ignore */ }
                throw;
            }
        }
        catch (OperationCanceledException) { throw; }
        catch
        {
            return null;
        }
    }

    private static DiskSpdRaw? ParseDiskSpdXml(string xmlOutput)
    {
        try
        {
            var doc = XDocument.Parse(xmlOutput);
            var results = doc.Root?.Element("TimeSpan")?.Element("Thread");
            if (results == null) return null;

            double totalReadBytes = 0, totalWriteBytes = 0;
            double totalReadIOps = 0, totalWriteIOps = 0;
            double duration = 0;

            var timeSpan = doc.Root?.Element("TimeSpan");
            var testTime = timeSpan?.Element("TestTimeSeconds");
            if (testTime != null)
                duration = XmlConvert.ToDouble(testTime.Value);

            foreach (var thread in timeSpan?.Elements("Thread") ?? Enumerable.Empty<XElement>())
            {
                foreach (var target in thread.Elements("Target"))
                {
                    var readBytes = XmlConvert.ToDouble(target.Element("ReadBytes")?.Value ?? "0");
                    var writeBytes = XmlConvert.ToDouble(target.Element("WriteBytes")?.Value ?? "0");
                    var readCount = XmlConvert.ToDouble(target.Element("ReadCount")?.Value ?? "0");
                    var writeCount = XmlConvert.ToDouble(target.Element("WriteCount")?.Value ?? "0");

                    totalReadBytes += readBytes;
                    totalWriteBytes += writeBytes;
                    totalReadIOps += readCount;
                    totalWriteIOps += writeCount;
                }
            }

            if (duration <= 0) return null;

            return new DiskSpdRaw(
                ReadMBps: totalReadBytes / 1024 / 1024 / duration,
                WriteMBps: totalWriteBytes / 1024 / 1024 / duration,
                ReadIOPS: totalReadIOps / duration,
                WriteIOPS: totalWriteIOps / duration,
                AvgLatencyMs: 0 // Would need latency histogram parsing for detailed latency
            );
        }
        catch
        {
            return null;
        }
    }

    private static string? FindDiskSpd()
    {
        return SearchPaths.FirstOrDefault(p => File.Exists(p) && IsTrustedDiskSpdBinary(p));
    }

    [DllImport("wintrust.dll", ExactSpelling = true, SetLastError = false, CharSet = CharSet.Unicode)]
    private static extern int WinVerifyTrust(IntPtr hwnd, [MarshalAs(UnmanagedType.LPStruct)] Guid pgActionID, IntPtr pWVTData);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WINTRUST_FILE_INFO
    {
        public uint cbStruct;
        public string pcwszFilePath;
        public IntPtr hFile;
        public IntPtr pgKnownSubject;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WINTRUST_DATA
    {
        public uint cbStruct;
        public IntPtr pPolicyCallbackData;
        public IntPtr pSIPClientData;
        public uint dwUIChoice;
        public uint fdwRevocationChecks;
        public uint dwUnionChoice;
        public IntPtr pFile;
        public uint dwStateAction;
        public IntPtr hWVTStateData;
        public IntPtr pwszURLReference;
        public uint dwProvFlags;
        public uint dwUIContext;
        public IntPtr pSignatureSettings;
    }

    private static readonly Guid WINTRUST_ACTION_GENERIC_VERIFY_V2 =
        new("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");

    internal static bool IsTrustedDiskSpdBinary(string path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                return false;

            var fullPath = Path.GetFullPath(path);
            var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            if (!string.IsNullOrWhiteSpace(programFiles))
            {
                var trustedProgramDir = Path.GetFullPath(Path.Combine(programFiles, "diskspd"))
                    .TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                if (fullPath.StartsWith(trustedProgramDir, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            if (!OperatingSystem.IsWindows())
                return false;

            // 1) Verify full PE Authenticode digest + timestamped chain via WinVerifyTrust.
            //    WTD_UI_NONE (2), WTD_REVOKE_NONE (0), WTD_CHOICE_FILE (1),
            //    WTD_STATEACTION_VERIFY (1), WTD_STATEACTION_CLOSE (2),
            //    WTD_LIFETIME_SIGNING_FLAG (0x800) respects Authenticode countersignature timestamps.
            if (!VerifyAuthenticodeWinVerifyTrust(fullPath))
                return false;

            // 2) Confirm signer is Microsoft Corporation.
            using var signed = X509Certificate.CreateFromSignedFile(fullPath);
            using var cert = new X509Certificate2(signed);
            return cert.Subject.Contains("Microsoft Corporation", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private static bool VerifyAuthenticodeWinVerifyTrust(string fullPath)
    {
        var fileInfo = new WINTRUST_FILE_INFO
        {
            cbStruct = (uint)Marshal.SizeOf<WINTRUST_FILE_INFO>(),
            pcwszFilePath = fullPath,
            hFile = IntPtr.Zero,
            pgKnownSubject = IntPtr.Zero
        };

        var pFileInfo = Marshal.AllocHGlobal(Marshal.SizeOf<WINTRUST_FILE_INFO>());
        var pWvtData = Marshal.AllocHGlobal(Marshal.SizeOf<WINTRUST_DATA>());
        try
        {
            Marshal.StructureToPtr(fileInfo, pFileInfo, false);
            var wvtData = new WINTRUST_DATA
            {
                cbStruct = (uint)Marshal.SizeOf<WINTRUST_DATA>(),
                dwUIChoice = 2,             // WTD_UI_NONE
                fdwRevocationChecks = 0,    // WTD_REVOKE_NONE
                dwUnionChoice = 1,          // WTD_CHOICE_FILE
                pFile = pFileInfo,
                dwStateAction = 1,          // WTD_STATEACTION_VERIFY
                dwProvFlags = 0x00000800    // WTD_LIFETIME_SIGNING_FLAG (timestamp-aware)
            };
            Marshal.StructureToPtr(wvtData, pWvtData, false);

            int status = WinVerifyTrust(IntPtr.Zero, WINTRUST_ACTION_GENERIC_VERIFY_V2, pWvtData);

            // Always close WVT state handle
            wvtData.dwStateAction = 2; // WTD_STATEACTION_CLOSE
            Marshal.StructureToPtr(wvtData, pWvtData, false);
            WinVerifyTrust(IntPtr.Zero, WINTRUST_ACTION_GENERIC_VERIFY_V2, pWvtData);

            return status == 0;
        }
        finally
        {
            Marshal.DestroyStructure<WINTRUST_FILE_INFO>(pFileInfo);
            Marshal.FreeHGlobal(pFileInfo);
            Marshal.FreeHGlobal(pWvtData);
        }
    }

    internal static bool TryCreateTargetWorkDirectory(string driveLetter, out string workDir)
    {
        workDir = string.Empty;
        if (string.IsNullOrWhiteSpace(driveLetter)) return false;

        try
        {
            var requestedRoot = Path.GetFullPath(
                driveLetter.TrimEnd('\\', '/') + Path.DirectorySeparatorChar);
            var requestedVolume = Path.GetPathRoot(requestedRoot);
            if (string.IsNullOrWhiteSpace(requestedVolume)) return false;

            var systemTemp = Path.GetFullPath(Path.GetTempPath());
            var candidate = string.Equals(
                Path.GetPathRoot(systemTemp), requestedVolume,
                StringComparison.OrdinalIgnoreCase)
                ? systemTemp
                : Path.Combine(requestedVolume, "Temp");

            Directory.CreateDirectory(candidate);
            if (!string.Equals(
                    Path.GetPathRoot(Path.GetFullPath(candidate)), requestedVolume,
                    StringComparison.OrdinalIgnoreCase))
                return false;

            // Creating a directory is insufficient: ACLs can still reject files.
            var probePath = Path.Combine(candidate, $".ltp_write_probe_{Guid.NewGuid():N}.tmp");
            using (var probe = new FileStream(
                       probePath, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                       1, FileOptions.DeleteOnClose))
            {
                probe.WriteByte(0);
                probe.Flush(flushToDisk: true);
            }

            workDir = candidate;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private record DiskSpdRaw(double ReadMBps, double WriteMBps, double ReadIOPS, double WriteIOPS, double AvgLatencyMs);
}

public record DiskSpdResult(
    string DriveLetter,
    double SeqReadMBps,
    double SeqWriteMBps,
    double RandomReadIOPS,
    double RandomWriteIOPS,
    double AvgLatencyMs,
    string Source
);
