using System.Diagnostics;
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
        // Pre-create 256MB file on target volume: -c256M
        const string fileSizeArg = "-c256M";

        try
        {
            // Sequential read/write mix: -b1M -t2 -o16 -d{duration} -w50 -Sh -L
            var seqResult = await RunDiskSpdCommandAsync(diskspdPath,
                $"{fileSizeArg} -b1M -t2 -o16 -d{durationSeconds} -w50 -Sh -L -Rxml \"{testFile}\"", ct)
                .ConfigureAwait(false);

            // Random 4K: -b4K -t4 -o32 -d{duration} -r -w30 -Sh -L
            var randResult = await RunDiskSpdCommandAsync(diskspdPath,
                $"{fileSizeArg} -b4K -t4 -o32 -d{durationSeconds} -r -w30 -Sh -L -Rxml \"{testFile}\"", ct)
                .ConfigureAwait(false);

            if (seqResult == null && randResult == null) return null;

            return new DiskSpdResult(
                DriveLetter: driveLetter,
                SeqReadMBps: seqResult?.ReadMBps ?? 0,
                SeqWriteMBps: seqResult?.WriteMBps ?? 0,
                RandomReadIOPS: randResult?.ReadIOPS ?? 0,
                RandomWriteIOPS: randResult?.WriteIOPS ?? 0,
                AvgLatencyMs: randResult?.AvgLatencyMs ?? 0,
                Source: "Diskspd (Microsoft)"
            );
        }
        finally
        {
            try { if (File.Exists(testFile)) File.Delete(testFile); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[DiskSpdHelper] Test file delete failed: {ex.Message}"); }
        }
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

    internal static bool IsTrustedDiskSpdBinary(string path)
    {
        try
        {
            var fullPath = Path.GetFullPath(path);
            var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            if (!string.IsNullOrWhiteSpace(programFiles))
            {
                var trustedProgramDir = Path.GetFullPath(Path.Combine(programFiles, "diskspd"))
                    .TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                if (fullPath.StartsWith(trustedProgramDir, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            // Binaries in portable/writable folders must carry a valid Microsoft Authenticode signature.
            using var signed = X509Certificate.CreateFromSignedFile(fullPath);
            using var cert = new X509Certificate2(signed);
            if (!cert.Verify())
                return false;

            return cert.Subject.Contains("Microsoft Corporation", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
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
