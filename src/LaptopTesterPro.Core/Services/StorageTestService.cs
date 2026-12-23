using System.Buffers;
using System.Buffers.Binary;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace LaptopTesterPro.Core.Services;

public class StorageTestService : IStorageTestService
{
    private readonly IWinPeEnvironment _winPe;

    public StorageTestService(IWinPeEnvironment? winPe = null)
    {
        _winPe = winPe ?? WinPeEnvironment.Current;
    }

    internal static bool ShouldExcludeDrive(string? driveNameOrLetter, DriveType driveType, IWinPeEnvironment? winPe = null)
    {
        if (driveType == DriveType.Ram)
            return true;

        var env = winPe ?? WinPeEnvironment.Current;
        if (!env.IsWinPe || string.IsNullOrWhiteSpace(driveNameOrLetter))
            return false;

        var normalized = NormalizeDriveKey(driveNameOrLetter);
        if (string.IsNullOrEmpty(normalized))
            return false;

        var sysDrive = NormalizeDriveKey(env.SystemDrive);
        return string.Equals(normalized, "X:", StringComparison.OrdinalIgnoreCase)
               || (!string.IsNullOrEmpty(sysDrive) && string.Equals(normalized, sysDrive, StringComparison.OrdinalIgnoreCase));
    }

    internal static bool ShouldExcludeDriveLetter(string? driveLetter, IWinPeEnvironment? winPe = null)
    {
        if (string.IsNullOrWhiteSpace(driveLetter))
            return false;

        var env = winPe ?? WinPeEnvironment.Current;
        var normalized = NormalizeDriveKey(driveLetter);
        if (string.IsNullOrEmpty(normalized))
            return false;

        if (env.IsWinPe)
        {
            var sysDrive = NormalizeDriveKey(env.SystemDrive);
            if (string.Equals(normalized, "X:", StringComparison.OrdinalIgnoreCase)
                || (!string.IsNullOrEmpty(sysDrive) && string.Equals(normalized, sysDrive, StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
        }

        try
        {
            var info = new DriveInfo(normalized + "\\");
            if (info.DriveType == DriveType.Ram)
                return true;
        }
        catch
        {
            // Ignore DriveInfo failures on synthetic letters
        }

        return false;
    }

    private static string NormalizeDriveKey(string? driveNameOrLetter)
    {
        if (string.IsNullOrWhiteSpace(driveNameOrLetter))
            return string.Empty;

        var trimmed = driveNameOrLetter.Trim().TrimEnd('\\', '/');
        if (trimmed.Length == 1 && char.IsLetter(trimmed[0]))
            return char.ToUpperInvariant(trimmed[0]) + ":";
        if (trimmed.Length >= 2 && char.IsLetter(trimmed[0]) && trimmed[1] == ':')
            return char.ToUpperInvariant(trimmed[0]) + ":";
        return trimmed;
    }
    // === Storage IOCTL P/Invoke for direct SMART ===
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    private static extern IntPtr CreateFile(string lpFileName, uint dwDesiredAccess, uint dwShareMode,
        IntPtr lpSecurityAttributes, uint dwCreationDisposition, uint dwFlagsAndAttributes, IntPtr hTemplateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeviceIoControl(IntPtr hDevice, uint dwIoControlCode,
        byte[]? lpInBuffer, int nInBufferSize,
        byte[] lpOutBuffer, int nOutBufferSize, out int lpBytesReturned, IntPtr lpOverlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr hObject);

    private const uint IOCTL_STORAGE_QUERY_PROPERTY = 0x002D1400;
    private const uint IOCTL_STORAGE_GET_DEVICE_NUMBER = 0x002D1080;
    private const uint FILE_SHARE_READ = 0x00000001;
    private const uint FILE_SHARE_WRITE = 0x00000002;
    private const uint OPEN_EXISTING = 3;

    /// <summary>
    /// Map a logical drive letter (e.g. "C:") to its physical disk number using
    /// IOCTL_STORAGE_GET_DEVICE_NUMBER with zero desired access (user-mode safe).
    /// </summary>
    private static int GetDiskNumberForVolume(string driveLetter)
    {
        if (!OperatingSystem.IsWindows() || string.IsNullOrWhiteSpace(driveLetter))
            return -1;

        var letter = driveLetter.Trim().TrimEnd('\\', ':');
        if (letter.Length == 0) return -1;

        var handle = CreateFile($"\\\\.\\{char.ToUpperInvariant(letter[0])}:", 0,
            FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
        if (handle == IntPtr.Zero || handle == new IntPtr(-1))
            return -1;

        try
        {
            var outBuf = new byte[12]; // STORAGE_DEVICE_NUMBER: DeviceType, DeviceNumber, PartitionNumber
            if (DeviceIoControl(handle, IOCTL_STORAGE_GET_DEVICE_NUMBER, null, 0,
                outBuf, outBuf.Length, out int bytesReturned, IntPtr.Zero) && bytesReturned >= 12)
            {
                return BinaryPrimitives.ReadInt32LittleEndian(outBuf.AsSpan(4, 4));
            }
        }
        finally
        {
            CloseHandle(handle);
        }

        return -1;
    }

    /// <summary>
    /// Get disk model and bus type using DeviceIoControl with dwDesiredAccess = 0 (no admin required).
    /// </summary>
    private static (string Model, string BusType) GetDiskInfoDirect(int diskIndex)
    {
        if (!OperatingSystem.IsWindows() || diskIndex < 0)
            return ("", "");

        var handle = CreateFile($"\\\\.\\PhysicalDrive{diskIndex}", 0,
            FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);

        if (handle == IntPtr.Zero || handle == new IntPtr(-1))
            return ("", "");

        try
        {
            var inBuf = new byte[12]; // STORAGE_PROPERTY_QUERY (PropertyId=0, QueryType=0)
            var outBuf = new byte[1024];
            if (DeviceIoControl(handle, IOCTL_STORAGE_QUERY_PROPERTY, inBuf, inBuf.Length,
                outBuf, outBuf.Length, out int bytesReturned, IntPtr.Zero))
            {
                return ParseStorageDeviceDescriptor(outBuf, bytesReturned);
            }
        }
        finally
        {
            CloseHandle(handle);
        }

        return ("", "");
    }

    internal static (string Model, string BusType) ParseStorageDeviceDescriptor(
        ReadOnlySpan<byte> buffer, int bytesReturned)
    {
        int limit = Math.Min(buffer.Length, bytesReturned);
        if (limit < 32)
            return ("", "");

        int vendorOffset = BinaryPrimitives.ReadInt32LittleEndian(buffer.Slice(12, 4));
        int productOffset = BinaryPrimitives.ReadInt32LittleEndian(buffer.Slice(16, 4));
        int busType = BinaryPrimitives.ReadInt32LittleEndian(buffer.Slice(28, 4));

        string model = ReadBoundedAsciiString(buffer, productOffset, limit);
        if (string.IsNullOrEmpty(model))
            model = ReadBoundedAsciiString(buffer, vendorOffset, limit);

        string busName = busType switch
        {
            17 => "NVMe",       // BusTypeNvme
            11 => "SATA",       // BusTypeSata
            7 => "USB",         // BusTypeUsb
            8 => "SCSI",        // BusTypeiScsi
            _ => "Unknown"
        };

        return (model, busName);
    }

    private static string ReadBoundedAsciiString(ReadOnlySpan<byte> buffer, int offset, int limit)
    {
        if (offset <= 0 || offset >= limit)
            return "";

        var slice = buffer[offset..limit];
        int nul = slice.IndexOf((byte)0);
        if (nul >= 0)
            slice = slice[..nul];

        return Encoding.ASCII.GetString(slice).Trim();
    }
    public async Task<List<StorageDriveInfo>> GetDrivesAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // Link to caller token and dispose cleanly
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(TimeSpan.FromSeconds(5));
        
        try
        {
            return await Task.Run(() =>
            {
                var drives = new List<StorageDriveInfo>();
                var diskInfoMap = new Dictionary<string, (string Model, string MediaType, string InterfaceType, int MsftMediaType, uint SpindleSpeed, int BusType, long PhysicalSize)>(StringComparer.OrdinalIgnoreCase);
                var diskByIndex = new Dictionary<int, (string Model, string MediaType, string InterfaceType, int MsftMediaType, uint SpindleSpeed, int BusType, long PhysicalSize)>();

                // === Layer 1: MSFT_PhysicalDisk for reliable SSD/HDD classification ===
                // MSFT_PhysicalDisk.MediaType: 3=HDD, 4=SSD, 5=SCM
                // MSFT_PhysicalDisk.SpindleSpeed: 0=SSD (no spindle)
                var msftDiskMap = new Dictionary<int, (int MediaType, uint SpindleSpeed, string Model, int BusType)>();
                try
                {
                    var msftResults = NativeWmiClient.Query(
                        "SELECT DeviceId, MediaType, SpindleSpeed, FriendlyName, BusType FROM MSFT_PhysicalDisk",
                        @"root\Microsoft\Windows\Storage");
                    foreach (var disk in msftResults)
                    {
                        if (cts.Token.IsCancellationRequested) break;
                        var devId = disk.GetValueOrDefault("DeviceId")?.ToString() ?? "";
                        if (int.TryParse(devId, out int diskNum))
                        {
                            var mt = Convert.ToInt32(disk.GetValueOrDefault("MediaType") ?? 0);
                            var ss = Convert.ToUInt32(disk.GetValueOrDefault("SpindleSpeed") ?? 0);
                            var fn = disk.GetValueOrDefault("FriendlyName")?.ToString() ?? "";
                            var bt = Convert.ToInt32(disk.GetValueOrDefault("BusType") ?? 0);
                            msftDiskMap[diskNum] = (mt, ss, fn, bt);
                        }
                    }
                }
                catch { /* MSFT_PhysicalDisk not available on older systems */ }

                // Bulk volume -> physical disk mapping (single WMI query, zero N+1 ASSOCIATORS loops)
                var volumeToDisk = SmartDataService.GetDriveLetterToDiskIndexMap();

                try
                {
                    // === Layer 2: Win32_DiskDrive for model, physical size, and interface ===
                    var diskResults = NativeWmiClient.Query(
                        "SELECT DeviceID, Model, MediaType, InterfaceType, Index, Size FROM Win32_DiskDrive");

                    foreach (var disk in diskResults)
                    {
                        if (cts.Token.IsCancellationRequested) break;

                        var model = disk.GetValueOrDefault("Model")?.ToString() ?? "";
                        var mediaType = disk.GetValueOrDefault("MediaType")?.ToString() ?? "";
                        var interfaceType = disk.GetValueOrDefault("InterfaceType")?.ToString() ?? "";
                        var diskIndex = Convert.ToInt32(disk.GetValueOrDefault("Index") ?? -1);
                        var physicalSize = Convert.ToInt64(disk.GetValueOrDefault("Size") ?? 0L);

                        // Merge with MSFT_PhysicalDisk data
                        int msftMt = 0;
                        uint msftSs = 0;
                        int busType = 0;
                        if (diskIndex >= 0 && msftDiskMap.TryGetValue(diskIndex, out var msftInfo))
                        {
                            msftMt = msftInfo.MediaType;
                            msftSs = msftInfo.SpindleSpeed;
                            busType = msftInfo.BusType;
                            // Use MSFT model if Win32 model is empty
                            if (string.IsNullOrEmpty(model) && !string.IsNullOrEmpty(msftInfo.Model))
                                model = msftInfo.Model;
                        }

                        var diskEntry = (model, mediaType, interfaceType, msftMt, msftSs, busType, physicalSize);
                        if (diskIndex >= 0)
                        {
                            diskByIndex[diskIndex] = diskEntry;
                            foreach (var kv in volumeToDisk)
                            {
                                if (kv.Value == diskIndex)
                                    diskInfoMap[kv.Key] = diskEntry;
                            }
                        }
                    }
                }
                catch { /* WMI failed, continue with basic detection */ }

                try
                {
                    // Get basic drive info (exclude RAM disks and WinPE X:\ system RAM drive)
                    var driveInfos = DriveInfo.GetDrives()
                        .Where(d => d.IsReady
                                    && d.DriveType == DriveType.Fixed
                                    && !ShouldExcludeDrive(d.Name, d.DriveType, _winPe))
                        .ToList();

                    foreach (var drive in driveInfos)
                    {
                        if (cts.Token.IsCancellationRequested) break;
                        
                        try
                        {
                            var letter = drive.Name.TrimEnd('\\');
                            
                            // Get model and type from WMI map (or exact IOCTL volume->disk mapping)
                            string model = "Local Disk";
                            string driveType = "SATA SSD";
                            long physicalSizeForCheck = 0;
                            
                            if (diskInfoMap.TryGetValue(letter, out var diskInfo))
                            {
                                model = string.IsNullOrEmpty(diskInfo.Model) ? "Local Disk" : diskInfo.Model;
                                driveType = DetectDriveType(diskInfo.Model, diskInfo.MediaType, diskInfo.InterfaceType, 
                                    diskInfo.MsftMediaType, diskInfo.SpindleSpeed, diskInfo.BusType);
                                physicalSizeForCheck = diskInfo.PhysicalSize;
                            }
                            else
                            {
                                // Map THIS volume directly to its exact physical disk number (never default to PhysicalDrive0)
                                var diskNum = GetDiskNumberForVolume(letter);
                                if (diskNum >= 0 && diskByIndex.TryGetValue(diskNum, out var mappedDisk))
                                {
                                    model = string.IsNullOrEmpty(mappedDisk.Model) ? "Local Disk" : mappedDisk.Model;
                                    driveType = DetectDriveType(mappedDisk.Model, mappedDisk.MediaType, mappedDisk.InterfaceType,
                                        mappedDisk.MsftMediaType, mappedDisk.SpindleSpeed, mappedDisk.BusType);
                                    physicalSizeForCheck = mappedDisk.PhysicalSize;
                                }
                                else if (diskNum >= 0)
                                {
                                    var ioctlInfo = GetDiskInfoDirect(diskNum);
                                    if (!string.IsNullOrEmpty(ioctlInfo.Model))
                                    {
                                        model = ioctlInfo.Model;
                                        driveType = ioctlInfo.BusType switch
                                        {
                                            "NVMe" => "NVMe SSD",
                                            "SATA" => "SATA SSD",
                                            _ => "SATA SSD"
                                        };
                                    }
                                }

                                if (model == "Local Disk")
                                    model = string.IsNullOrEmpty(drive.VolumeLabel) ? "Local Disk" : drive.VolumeLabel;
                            }
                            
                            // Only run DetectFakeCapacity against physical disk Win32_DiskDrive.Size (never partition size)
                            var capacityWarning = physicalSizeForCheck > 0
                                ? DetectFakeCapacity(model, physicalSizeForCheck, driveType)
                                : null;
                            
                            drives.Add(new StorageDriveInfo(
                                letter,
                                model,
                                driveType,
                                drive.TotalSize,
                                drive.AvailableFreeSpace,
                                drive.DriveFormat,
                                capacityWarning
                            ));
                        }
                        catch
                        {
                            // Skip drives that can't be read
                        }
                    }
                }
                catch (Exception)
                {
                    // Return empty list on error
                }

                return drives;
            }, cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            if (cancellationToken.IsCancellationRequested)
                throw;
            // Internal 5s timeout - return empty list
            return new List<StorageDriveInfo>();
        }
    }

    public async Task<StorageSpeedResult> RunSpeedTestAsync(string driveLetter, CancellationToken ct = default)
    {
        if (ShouldExcludeDriveLetter(driveLetter, _winPe))
            throw new InvalidOperationException($"Drive '{driveLetter}' is a RAM disk or WinPE system RAM drive and is excluded from storage speed tests.");

        // Prefer Microsoft Diskspd when present (industry-comparable numbers)
        try
        {
            var diskSpd = await DiskSpdHelper.RunBenchmarkAsync(driveLetter, durationSeconds: 8, ct)
                .ConfigureAwait(false);
            if (diskSpd != null && (diskSpd.SeqReadMBps > 0 || diskSpd.SeqWriteMBps > 0))
            {
                return new StorageSpeedResult(
                    DriveLetter: driveLetter,
                    ReadMBps: diskSpd.SeqReadMBps,
                    WriteMBps: diskSpd.SeqWriteMBps,
                    RandomReadIOPS: diskSpd.RandomReadIOPS,
                    RandomWriteIOPS: diskSpd.RandomWriteIOPS);
            }
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[StorageTestService] Diskspd path failed, fallback: {ex.Message}");
        }

        if (!DiskSpdHelper.TryCreateTargetWorkDirectory(driveLetter, out var tempFolder))
            throw new IOException($"Cannot create a benchmark file on target volume {driveLetter}.");

        long availableFreeBytes = GetAvailableFreeSpaceBytes(driveLetter, tempFolder);
        int testSize = ComputeSafeFallbackTestSizeBytes(availableFreeBytes, DefaultFallbackTestSizeBytes);
        if (testSize <= 0)
            throw new IOException($"Insufficient free space on drive {driveLetter} (at least 16 MB free required).");

        return await RunUnbufferedFallbackInDirectoryAsync(tempFolder, driveLetter, testSize, ct)
            .ConfigureAwait(false);
    }

    internal const FileOptions FileFlagNoBuffering = (FileOptions)0x20000000;
    internal const int SectorSizeBytes = 4096;
    internal const int DefaultFallbackTestSizeBytes = 128 * 1024 * 1024;
    internal const long MinAvailableFreeSpaceBytes = 16L * 1024 * 1024;
    internal const long LowSpaceThresholdBytes = 160L * 1024 * 1024;

    internal static int ComputeSafeFallbackTestSizeBytes(
        long availableFreeSpaceBytes,
        int requestedSizeBytes = DefaultFallbackTestSizeBytes)
    {
        const int blockUnit = 1024 * 1024; // 1 MB (multiple of 4 KB sector size)
        if (availableFreeSpaceBytes < MinAvailableFreeSpaceBytes)
            return 0;

        long cap = requestedSizeBytes;
        if (availableFreeSpaceBytes < LowSpaceThresholdBytes)
        {
            cap = Math.Min(cap, availableFreeSpaceBytes / 2);
        }

        long aligned = (cap / blockUnit) * blockUnit;
        return (int)Math.Clamp(aligned, blockUnit, requestedSizeBytes);
    }

    internal static bool IsUnbufferedFallbackRetryableIOException(IOException ex)
    {
        const int ErrorInvalidFunction = unchecked((int)0x80070001);
        const int ErrorNotSupported = unchecked((int)0x80070032);
        const int ErrorInvalidParameter = unchecked((int)0x80070057);

        return ex.HResult is ErrorInvalidParameter or ErrorInvalidFunction or ErrorNotSupported;
    }

    private static long GetAvailableFreeSpaceBytes(string driveLetter, string tempFolder)
    {
        try
        {
            var root = Path.GetPathRoot(Path.GetFullPath(tempFolder));
            if (string.IsNullOrWhiteSpace(root))
                root = driveLetter;

            var di = new DriveInfo(root);
            return di.AvailableFreeSpace;
        }
        catch
        {
            return DefaultFallbackTestSizeBytes * 2L;
        }
    }

    internal static async Task<StorageSpeedResult> RunUnbufferedFallbackInDirectoryAsync(
        string tempFolder, string driveLetter, int testSizeBytes, CancellationToken ct)
    {
        const int bufferSize = 1024 * 1024; // 1 MB (multiple of 4 KB sector size)
        int alignedTestSize = Math.Max(bufferSize, (testSizeBytes / bufferSize) * bufferSize);
        var testPath = Path.Combine(tempFolder, $"LaptopTesterPro_SpeedTest_{Guid.NewGuid():N}.tmp");

        using var seqAligned = new SectorAlignedBuffer(bufferSize, SectorSizeBytes);
        using var randAligned = new SectorAlignedBuffer(SectorSizeBytes, SectorSizeBytes);
        var random = new Random();
        random.NextBytes(seqAligned.Memory.Span);
        random.NextBytes(randAligned.Memory.Span);

        double readSpeed = 0, writeSpeed = 0;
        double randomReadIOPS = 0, randomWriteIOPS = 0;

        try
        {
            bool useNoBuffering = OperatingSystem.IsWindows();
            FileOptions writeOptions = useNoBuffering
                ? (FileFlagNoBuffering | FileOptions.WriteThrough | FileOptions.SequentialScan)
                : (FileOptions.WriteThrough | FileOptions.SequentialScan);

            // ============================================
            // 1) Sequential Write Test (unbuffered + WriteThrough)
            // ============================================
            var sw = Stopwatch.StartNew();
            try
            {
                await using var fs = new FileStream(testPath, FileMode.Create, FileAccess.Write, FileShare.None,
                    SectorSizeBytes, writeOptions);
                for (int i = 0; i < alignedTestSize / bufferSize; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    await fs.WriteAsync(seqAligned.Memory, ct).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) { throw; }
            catch (IOException ex) when (useNoBuffering && IsUnbufferedFallbackRetryableIOException(ex))
            {
                // Some virtual/RAM filesystems reject FILE_FLAG_NO_BUFFERING; fall back cleanly to WriteThrough
                useNoBuffering = false;
                sw.Restart();
                await using var fs = new FileStream(testPath, FileMode.Create, FileAccess.Write, FileShare.None,
                    bufferSize, FileOptions.SequentialScan | FileOptions.WriteThrough);
                for (int i = 0; i < alignedTestSize / bufferSize; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    await fs.WriteAsync(seqAligned.Memory, ct).ConfigureAwait(false);
                }
            }
            sw.Stop();
            ct.ThrowIfCancellationRequested();
            writeSpeed = sw.Elapsed.TotalSeconds > 0
                ? (alignedTestSize / 1024.0 / 1024.0) / sw.Elapsed.TotalSeconds
                : 0;

            // ============================================
            // 2) Sequential Read Test (unbuffered FILE_FLAG_NO_BUFFERING bypasses OS RAM page cache)
            // ============================================
            FileOptions seqReadOptions = useNoBuffering
                ? (FileFlagNoBuffering | FileOptions.SequentialScan)
                : FileOptions.SequentialScan;

            var readSpeeds = new List<double>();
            for (int pass = 0; pass < 3; pass++)
            {
                ct.ThrowIfCancellationRequested();
                sw.Restart();
                await using (var fs = new FileStream(testPath, FileMode.Open, FileAccess.Read, FileShare.None,
                    SectorSizeBytes, seqReadOptions))
                {
                    while (await fs.ReadAsync(seqAligned.Memory, ct).ConfigureAwait(false) > 0)
                    {
                        ct.ThrowIfCancellationRequested();
                    }
                }
                sw.Stop();
                ct.ThrowIfCancellationRequested();
                if (sw.Elapsed.TotalSeconds > 0)
                    readSpeeds.Add((alignedTestSize / 1024.0 / 1024.0) / sw.Elapsed.TotalSeconds);
            }
            readSpeeds.Sort();
            readSpeed = readSpeeds.Count > 0 ? readSpeeds[readSpeeds.Count / 2] : 0;

            // ============================================
            // 3) Random 4K Read Test (4 KB sector-aligned offsets + FILE_FLAG_NO_BUFFERING)
            // ============================================
            var fileSize = new FileInfo(testPath).Length;
            long sectorBlocks = Math.Max(1, fileSize / SectorSizeBytes);
            const int iterations = 1000;

            var readPositions = new long[iterations];
            for (int i = 0; i < iterations; i++)
            {
                readPositions[i] = random.NextInt64(0, sectorBlocks) * SectorSizeBytes;
            }

            FileOptions randReadOptions = useNoBuffering
                ? (FileFlagNoBuffering | FileOptions.RandomAccess)
                : FileOptions.RandomAccess;

            sw.Restart();
            await using (var fs = new FileStream(testPath, FileMode.Open, FileAccess.Read, FileShare.None,
                SectorSizeBytes, randReadOptions))
            {
                for (int i = 0; i < iterations; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    fs.Seek(readPositions[i], SeekOrigin.Begin);
                    await fs.ReadAsync(randAligned.Memory, ct).ConfigureAwait(false);
                }
            }
            sw.Stop();
            ct.ThrowIfCancellationRequested();
            randomReadIOPS = sw.Elapsed.TotalSeconds > 0 ? iterations / sw.Elapsed.TotalSeconds : 0;

            // ============================================
            // 4) Random 4K Write Test (4 KB sector-aligned offsets + WriteThrough + NoBuffering)
            // ============================================
            var writePositions = new long[iterations];
            for (int i = 0; i < iterations; i++)
            {
                writePositions[i] = random.NextInt64(0, sectorBlocks) * SectorSizeBytes;
            }

            FileOptions randWriteOptions = useNoBuffering
                ? (FileFlagNoBuffering | FileOptions.WriteThrough | FileOptions.RandomAccess)
                : (FileOptions.RandomAccess | FileOptions.WriteThrough);

            sw.Restart();
            await using (var fs = new FileStream(testPath, FileMode.Open, FileAccess.Write, FileShare.None,
                SectorSizeBytes, randWriteOptions))
            {
                for (int i = 0; i < iterations; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    fs.Seek(writePositions[i], SeekOrigin.Begin);
                    await fs.WriteAsync(randAligned.Memory, ct).ConfigureAwait(false);
                }
            }
            sw.Stop();
            ct.ThrowIfCancellationRequested();
            randomWriteIOPS = sw.Elapsed.TotalSeconds > 0 ? iterations / sw.Elapsed.TotalSeconds : 0;
        }
        finally
        {
            try { if (File.Exists(testPath)) File.Delete(testPath); }
            catch { /* Intentionally empty - cleanup */ }
        }

        return new StorageSpeedResult(
            driveLetter,
            Math.Round(readSpeed, 1),
            Math.Round(writeSpeed, 1),
            Math.Round(randomReadIOPS, 0),
            Math.Round(randomWriteIOPS, 0)
        );
    }

    private sealed unsafe class SectorAlignedBuffer : MemoryManager<byte>
    {
        private void* _ptr;
        private readonly int _length;

        public SectorAlignedBuffer(int length, int alignment)
        {
            _length = length;
            _ptr = NativeMemory.AlignedAlloc((nuint)length, (nuint)alignment);
        }

        public override Span<byte> GetSpan() =>
            _ptr == null ? throw new ObjectDisposedException(nameof(SectorAlignedBuffer)) : new Span<byte>(_ptr, _length);

        public override MemoryHandle Pin(int elementIndex = 0)
        {
            if (_ptr == null) throw new ObjectDisposedException(nameof(SectorAlignedBuffer));
            return new MemoryHandle((byte*)_ptr + elementIndex);
        }

        public override void Unpin() { }

        protected override void Dispose(bool disposing)
        {
            if (_ptr != null)
            {
                NativeMemory.AlignedFree(_ptr);
                _ptr = null;
            }
        }
    }

    public async Task<StorageHealthInfo> GetHealthInfoAsync(string driveLetter, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // Single health path: SmartDataService (WMI + LHM + Backblaze AFR scoring)
        return await Task.Run(() =>
        {
            try
            {
                var letter = driveLetter?.Trim().TrimEnd('\\', ':');
                if (string.IsNullOrEmpty(letter))
                    return new StorageHealthInfo(driveLetter ?? "?", 0, 0, 0, "Cannot read");

                // Normalize to "C:" form
                var key = letter.Length >= 1 ? char.ToUpperInvariant(letter[0]) + ":" : letter;

                var smart = SmartDataService.GetSmartData(key);
                if (smart != null)
                {
                    return new StorageHealthInfo(
                        key,
                        smart.HealthPercent,
                        smart.Temperature,
                        smart.PowerOnHours,
                        string.IsNullOrWhiteSpace(smart.HealthStatus) ? "Good" : smart.HealthStatus,
                        smart.VerificationConfidence,
                        smart.VerificationSummary,
                        smart.ConflictWarning);
                }

                return new StorageHealthInfo(key, 0, 0, 0, "Cannot read");
            }
            catch
            {
                return new StorageHealthInfo(driveLetter ?? "?", 0, 0, 0, "Cannot read");
            }
        }, cancellationToken).ConfigureAwait(false);
    }

    // Single source of truth for NVMe model-name detection — previously three
    // drifting copies (IsNvmeDrive / DetectDriveType / IsNvmeByModelName) meant
    // models like SN500/KC2500 matched in one path but not another. Overly
    // broad substrings (bare "P1".."P5") were tightened to their real WMI
    // forms (CTxxxxPySSD8-style).
    private static readonly string[] NvmeModelPatterns =
    {
        "NVME", "NVM EXPRESS", "PCIE",
        "KBG", "KXG", "KCD",                                    // KIOXIA
        "MZVL", "MZQL", "PM9", "PM98", "PM8",                   // Samsung OEM
        "SN850", "SN770", "SN750", "SN570", "SN520", "SN500",   // WD
        "PC711", "BC711", "PC801", "BC501", "HFS",              // SK Hynix
        "INTEL SSD 6", "INTEL SSD 7", "INTEL SSDPE",            // Intel
        "FORCE MP", "MP600", "MP510",                           // Corsair
        "ROCKET", "FIRECUDA 5",                                 // Sabrent/Seagate
        "XPG GAMMIX", "XPG SX", "LEGEND",                       // ADATA
        "P5 PLUS", "P5SSD", "P3 PLUS", "P3SSD", "P2SSD", "P1SSD", // Crucial
        "970 EVO", "970 PRO", "980 PRO", "980", "990 PRO",      // Samsung consumer
        "A2000", "NV1", "NV2", "KC3000", "KC2500",              // Kingston
    };

    internal static bool IsNvmeByModelName(string modelUpper)
    {
        if (string.IsNullOrEmpty(modelUpper)) return false;
        if (NvmeModelPatterns.Any(p => modelUpper.Contains(p))) return true;

        // "NV" + digit — common in NVMe model numbers (e.g. KBG6AZNV512G);
        // excludes look-alikes such as NVIDIA/ENVOY/CANVAS.
        if (modelUpper.Contains("NV") && !modelUpper.Contains("NVIDIA") &&
            !modelUpper.Contains("ENVOY") && !modelUpper.Contains("CANVAS"))
        {
            var nvIndex = modelUpper.IndexOf("NV");
            if (nvIndex >= 0 && nvIndex < modelUpper.Length - 2 && char.IsDigit(modelUpper[nvIndex + 2]))
                return true;
        }
        return false;
    }

    private static bool IsNvmeDrive(string model)
    {
        if (string.IsNullOrEmpty(model)) return false;
        return IsNvmeByModelName(model.ToUpperInvariant());
    }

    internal static string DetectDriveType(string model, string mediaType, string interfaceType,
        int msftMediaType = 0, uint spindleSpeed = 0, int busType = 0)
    {
        var detected = DetectDriveTypeCore(model, mediaType, interfaceType, msftMediaType, spindleSpeed, busType);
        // P3-12: a confirmed SATA bus (BusType 11) can never be NVMe, whatever MediaType or the
        // model-name heuristics ("HFS", "PM8", "NV"+digit…) say. Otherwise a SATA drive would be
        // graded against NVMe speed thresholds.
        return busType == 11 && detected == "NVMe SSD" ? "SATA SSD" : detected;
    }

    private static string DetectDriveTypeCore(string model, string mediaType, string interfaceType,
        int msftMediaType = 0, uint spindleSpeed = 0, int busType = 0)
    {
        var modelUpper = model.ToUpperInvariant();
        var mediaUpper = mediaType.ToUpperInvariant();
        var interfaceUpper = interfaceType.ToUpperInvariant();
        var combined = $"{modelUpper} {mediaUpper} {interfaceUpper}";
        
        // 0. BusType from MSFT_PhysicalDisk is the most direct signal
        // BusType 17 = NVMe, 11 = SATA, 7 = USB
        if (busType == 17) return "NVMe SSD";
        if (busType == 7) return "USB";
        
        // 0b. MSFT_PhysicalDisk MediaType: 4 = SSD, 3 = HDD, 5 = SCM
        if (msftMediaType == 4 || msftMediaType == 5)
        {
            if (busType == 11) return "SATA SSD"; // BusType confirms SATA
            
            // Fallback: check interface/model for NVMe
            if (interfaceUpper.Contains("NVME") || interfaceUpper.Contains("NVM") || 
                interfaceUpper.Contains("PCIE") || interfaceUpper.Contains("PCI EXPRESS"))
                return "NVMe SSD";
            if (IsNvmeByModelName(modelUpper))
                return "NVMe SSD";
            
            return "SATA SSD"; // Confirmed SSD, not NVMe → SATA/mSATA
        }
        if (msftMediaType == 3 && spindleSpeed > 0)
            return "HDD"; // Confirmed spinning disk
        
        // SpindleSpeed == 0 means no spindle → SSD (even if MSFT MediaType is 0/unspecified)
        if (spindleSpeed == 0 && msftMediaType > 0)
        {
            if (interfaceUpper.Contains("NVME") || interfaceUpper.Contains("PCIE") || IsNvmeByModelName(modelUpper))
                return "NVMe SSD";
            return "SATA SSD";
        }
        
        // 1. Check interface type (most reliable from Win32_DiskDrive)
        if (interfaceUpper.Contains("NVME") || interfaceUpper.Contains("NVM") || 
            interfaceUpper.Contains("PCIE") || interfaceUpper.Contains("PCI EXPRESS"))
            return "NVMe SSD";
        
        // 2. Check model name for NVMe indicators (shared pattern list)
        if (IsNvmeByModelName(modelUpper))
            return "NVMe SSD";

        // 3. Check for SATA SSD indicators (including mSATA)
        if (combined.Contains("SSD") || combined.Contains("SOLID STATE"))
            return "SATA SSD";
        
        var sataSsdPatterns = new[] {
            "SAMSUNG MZ", "MZ7", "MZ76", // Samsung SATA SSD
            "KINGSTON SA", "SA400", "A400", "UV500", // Kingston SATA
            // Crucial SATA: WMI models are CT<capacity>... — bare "CT" matched
            // unrelated models, so match the capacity-prefixed forms.
            "CRUCIAL", "CT120", "CT250", "CT480", "CT500", "CT960", "CT1000", "CT2000", "CT4000",
            "MX500", "BX500", "MX300",
            "SANDISK", "SDSS", "ULTRA 3D", // SanDisk SATA ("PLUS" alone was too broad)
            "WD BLUE SA", "WD GREEN", "WDS", // WD SATA SSD
            "INTEL SSD 5", "INTEL SSD 3", "INTEL SSD 2", // Intel SATA
            "860 EVO", "870 EVO", "850 EVO", "840 EVO", // Samsung consumer SATA
            "ADATA SU", "SU800", "SU650", // ADATA SATA
            "PATRIOT", "BURST", "FLARE", // Patriot SATA
            "PNY CS", "TEAMGROUP", "TEAM T253", // Other SATA SSDs
            // === mSATA specific patterns ===
            "LITEON", "LITEONIT", "LMT-", "LMH-", "LMS-", "LJT-", // Liteon mSATA
            "TOSHIBA THNS", "THNSN", "THNSFJ", // Toshiba mSATA
            "BIWIN", // Biwin mSATA
            "PHISON", // Phison controller mSATA
            "FORESEE", // Foresee mSATA
            "KINGSPEC", // KingSpec mSATA
            "MSATA", // Generic mSATA identifier
            // Transcend: models start with TS + capacity digits; bare "TS"
            // matched substrings anywhere in other models.
            "TRANSCEND", "TS1", "TS2", "TS3", "TS4", "TS5", "TS6", "TS8", "TS9",
            "DOGFISH", "GOLDENFIR", "ZHEINO", // Budget mSATA brands
            "NETAC", "NT-", // Netac mSATA
        };
        
        if (sataSsdPatterns.Any(p => modelUpper.Contains(p)))
            return "SATA SSD";
        
        // 4. Check media type from WMI
        if (mediaUpper.Contains("SSD") || mediaUpper.Contains("SOLID"))
            return "SATA SSD";
        
        // 5. Check for HDD indicators
        var hddPatterns = new[] {
            "WD10", "WD20", "WD30", "WD40", "WD50", "WD60", "WD80", // WD HDD
            "ST1000", "ST2000", "ST3000", "ST4000", "ST500", // Seagate HDD
            "HGST", "HTS", "HUS", // HGST HDD
            "TOSHIBA MQ", "TOSHIBA DT", "TOSHIBA HD", // Toshiba HDD
            "HITACHI", "HDD", "HARD DISK",
        };
        
        if (hddPatterns.Any(p => modelUpper.Contains(p)))
            return "HDD";
        
        // 6. "Fixed hard disk media" — SATA/mSATA SSDs often report this!
        // Only classify as HDD if we're confident it's not an SSD
        if (mediaUpper.Contains("FIXED") && mediaUpper.Contains("HARD"))
        {
            // If SpindleSpeed is 0 or MSFT says SSD, it's an SSD despite the media type string
            if (spindleSpeed == 0)
                return "SATA SSD";
            
            // If interface is SCSI/IDE (which mSATA/SATA SSDs often report), default to SSD for laptops
            if (interfaceUpper == "IDE" || interfaceUpper == "SCSI")
                return "SATA SSD"; // Modern laptops almost always use SSD
            
            return "HDD";
        }
        
        // Default to SSD (most modern laptops use SSD)
        return "SATA SSD";
    }

    /// <summary>
    /// Detect fake SSD capacity. Common fraud: 128GB flash chip reports as 512GB/1TB.
    /// Data corrupts after real capacity is exceeded. Cross-references model name vs capacity
    /// and checks for standard NAND sizes.
    /// </summary>
    private static string? DetectFakeCapacity(string model, long totalBytes, string driveType)
    {
        if (string.IsNullOrEmpty(model) || totalBytes <= 0) return null;
        if (driveType == "HDD" || driveType == "USB") return null; // Only check SSDs
        
        var capacityGB = totalBytes / (1024.0 * 1024 * 1024);
        var modelUpper = model.ToUpperInvariant();
        
        // Standard NAND capacity sizes (with ~12% formatting + over-provisioning tolerance)
        // Real SSDs come in: 120/128, 240/256, 480/512, 960/1024, 2048 GB
        // Enterprise SSDs may have up to 20% over-provisioning
        var standardSizes = new[] { 111.8, 119.2, 223.6, 238.4, 447.1, 476.8, 894.3, 953.7, 1788.6, 1907.3, 3577.1, 3814.7 };
        
        bool isStandardSize = standardSizes.Any(s => Math.Abs(capacityGB - s) / s < 0.12);
        
        // Extract capacity from model name (e.g., "Samsung 980 PRO 500GB", "KBG6AZNV512G")
        int? modelCapacityGB = ExtractCapacityFromModel(modelUpper);
        
        if (modelCapacityGB.HasValue)
        {
            // Check if reported capacity matches model name
            var modelCapacityBytes = modelCapacityGB.Value * 1024L * 1024 * 1024;
            var ratio = (double)totalBytes / modelCapacityBytes;
            
            // If reported capacity is >1.5x what the model says → likely fake
            if (ratio > 1.5)
                return $"⚠️ Capacity mismatch: model suggests {modelCapacityGB}GB but reports {capacityGB:F0}GB — possible fake SSD";
            // If reported capacity is <0.5x what model says → possible defect or wrong partition
            if (ratio < 0.5)
                return $"ℹ️ Capacity mismatch: model suggests {modelCapacityGB}GB but only {capacityGB:F0}GB available";
        }
        
        // Check for suspicious non-standard sizes for SSDs
        // Only flag truly anomalous gaps — avoid false positives on enterprise drives
        if (!isStandardSize && capacityGB > 50 && !driveType.Contains("HDD"))
        {
            // Narrower suspicious ranges to avoid enterprise over-provisioned SSDs
            if (capacityGB > 150 && capacityGB < 200) // Clear gap between 128 and 240
                return $"ℹ️ Unusual SSD capacity {capacityGB:F0}GB — not a standard NAND size";
            if (capacityGB > 550 && capacityGB < 800) // Clear gap between 512 and 960
                return $"ℹ️ Unusual SSD capacity {capacityGB:F0}GB — not a standard NAND size";
        }
        
        return null;
    }
    
    /// <summary>
    /// Extract capacity in GB from drive model name.
    /// Examples: "KBG6AZNV512G" → 512, "Samsung 980 PRO 1TB" → 1024
    /// </summary>
    private static int? ExtractCapacityFromModel(string modelUpper)
    {
        // Match patterns like 128G, 256G, 512G, 1T, 2T
        var match = System.Text.RegularExpressions.Regex.Match(modelUpper, @"(\d+)(G|GB|TB|T)\b");
        if (match.Success)
        {
            if (int.TryParse(match.Groups[1].Value, out int value))
            {
                var unit = match.Groups[2].Value;
                if (unit.StartsWith("T")) return value * 1024;
                if (value >= 16) return value; // Only accept reasonable sizes
            }
        }
        
        // Also check for sizes embedded in model numbers (e.g., KBG6AZNV512G → NV512G → 512)
        var embeddedMatch = System.Text.RegularExpressions.Regex.Match(modelUpper, @"(?:NV|SD|SS)(\d{3,4})G?");
        if (embeddedMatch.Success)
        {
            if (int.TryParse(embeddedMatch.Groups[1].Value, out int value) && value >= 64)
                return value;
        }
        
        return null;
    }
}

public record DriveEncryptionInfo(
    string DriveLetter,
    bool IsEncrypted,
    string ProtectionStatus,
    string EncryptionMethod,
    string? Warning
);
