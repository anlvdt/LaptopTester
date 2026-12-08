using System.Runtime.InteropServices;
using System.Runtime.Intrinsics.X86;
using System.Text;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Independent hardware truth sources that do NOT go through WMI Win32_* providers
/// or the easily-edited ProcessorNameString registry key.
/// <list type="bullet">
/// <item>CPU brand: CPUID leaves 0x80000002–04 (x86/x64 only)</item>
/// <item>RAM: GetPhysicallyInstalledSystemMemory (kernel32)</item>
/// <item>BIOS/Model/Serial: raw SMBIOS via GetSystemFirmwareTable('RSMB')</item>
/// </list>
/// </summary>
public static class HardwareTruthSource
{
    private const uint RsmbSignature = 0x52534D42; // 'RSMB'

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint GetSystemFirmwareTable(
        uint firmwareTableProviderSignature,
        uint firmwareTableID,
        IntPtr firmwareTableBuffer,
        uint bufferSize);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetPhysicallyInstalledSystemMemory(out long totalMemoryInKilobytes);

    /// <summary>CPU brand string from CPUID instruction, or null when unavailable (e.g. ARM64).</summary>
    public static string? GetCpuBrandFromCpuid()
    {
        try
        {
            if (!X86Base.IsSupported)
                return null;

            // Max extended function
            var (maxExt, _, _, _) = X86Base.CpuId(unchecked((int)0x80000000), 0);
            if ((uint)maxExt < 0x80000004)
                return null;

            var sb = new StringBuilder(48);
            for (int i = 0; i < 3; i++)
            {
                var (eax, ebx, ecx, edx) = X86Base.CpuId(unchecked((int)(0x80000002 + i)), 0);
                AppendRegs(sb, eax, ebx, ecx, edx);
            }

            var brand = CleanCpuidBrand(sb.ToString());
            return string.IsNullOrWhiteSpace(brand) ? null : brand;
        }
        catch
        {
            return null;
        }
    }

    internal static string CleanCpuidBrand(string raw) =>
        raw.Trim('\0', ' ').Trim('\0');

    private static void AppendRegs(StringBuilder sb, int eax, int ebx, int ecx, int edx)
    {
        AppendIntAsChars(sb, eax);
        AppendIntAsChars(sb, ebx);
        AppendIntAsChars(sb, ecx);
        AppendIntAsChars(sb, edx);
    }

    private static void AppendIntAsChars(StringBuilder sb, int value)
    {
        sb.Append((char)(value & 0xFF));
        sb.Append((char)((value >> 8) & 0xFF));
        sb.Append((char)((value >> 16) & 0xFF));
        sb.Append((char)((value >> 24) & 0xFF));
    }

    /// <summary>Installed physical RAM in bytes via kernel32 (not WMI/Registry).</summary>
    public static long? GetInstalledMemoryBytes()
    {
        try
        {
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                return null;
            if (GetPhysicallyInstalledSystemMemory(out var kb) && kb > 0)
                return kb * 1024L;
        }
        catch
        {
            // fall through
        }
        return null;
    }

    /// <summary>Installed physical RAM formatted as "N GB", or null.</summary>
    public static string? GetInstalledMemoryDisplay()
    {
        var bytes = GetInstalledMemoryBytes();
        if (bytes is null or <= 0) return null;
        var gb = bytes.Value / (1024.0 * 1024 * 1024);
        // Round to nearest whole GB (SMBIOS often reports slightly under power-of-two)
        return $"{(int)Math.Round(gb)} GB";
    }

    public record SmbiosIdentity(
        string? BiosVersion,
        string? BiosVendor,
        string? BiosReleaseDate,
        string? SystemManufacturer,
        string? SystemProductName,
        string? SystemSerialNumber,
        string? SystemUuid,
        string? BaseboardProduct,
        /// <summary>SMBIOS Type 4 Processor Version — works on x86 and ARM (no CPUID needed).</summary>
        string? ProcessorVersion = null,
        string? ProcessorManufacturer = null);

    /// <summary>
    /// Parse Type 0 (BIOS), Type 1 (System), Type 2 (Baseboard) from raw SMBIOS table.
    /// Independent of Win32_BIOS / Registry mirrors.
    /// </summary>
    public static SmbiosIdentity? ReadRawSmbios()
    {
        try
        {
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                return null;

            var size = GetSystemFirmwareTable(RsmbSignature, 0, IntPtr.Zero, 0);
            if (size == 0 || size > int.MaxValue) return null;

            var buffer = Marshal.AllocHGlobal((int)size);
            try
            {
                var written = GetSystemFirmwareTable(RsmbSignature, 0, buffer, size);
                if (written == 0 || written > size) return null;

                var data = new byte[written];
                Marshal.Copy(buffer, data, 0, (int)written);
                return ParseSmbios(data);
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[HardwareTruthSource] SMBIOS: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// Raw SMBIOS buffer layout from GetSystemFirmwareTable(RSMB):
    ///   byte  Used20CallingMethod
    ///   byte  SMBIOSMajorVersion
    ///   byte  SMBIOSMinorVersion
    ///   byte  DmiRevision
    ///   uint  Length
    ///   byte[] SMBIOSTableData
    /// </summary>
    internal static SmbiosIdentity ParseSmbios(byte[] raw)
    {
        if (raw.Length < 8)
            return new SmbiosIdentity(null, null, null, null, null, null, null, null);

        uint tableLen = BitConverter.ToUInt32(raw, 4);
        int offset = 8;
        int end = (int)Math.Min(raw.Length, 8L + tableLen);

        string? biosVersion = null, biosVendor = null, biosDate = null;
        string? sysMfg = null, sysProduct = null, sysSerial = null, sysUuid = null;
        string? boardProduct = null;
        string? procVersion = null, procMfg = null;

        while (offset + 4 <= end)
        {
            byte type = raw[offset];
            byte length = raw[offset + 1];
            if (length < 4) break;
            if (offset + length > end) break;

            // String area starts after formatted section
            int stringStart = offset + length;
            var strings = ReadSmbiosStrings(raw, stringStart, end, out int nextStruct);

            if (type == 0 && length >= 0x12) // BIOS Information
            {
                biosVendor = GetString(strings, raw[offset + 0x04]);
                biosVersion = GetString(strings, raw[offset + 0x05]);
                biosDate = GetString(strings, raw[offset + 0x08]);
            }
            else if (type == 1 && length >= 0x19) // System Information
            {
                sysMfg = GetString(strings, raw[offset + 0x04]);
                sysProduct = GetString(strings, raw[offset + 0x05]);
                // 0x06 version, 0x07 serial
                sysSerial = GetString(strings, raw[offset + 0x07]);
                // UUID at 0x08 (16 bytes) — only if length enough
                if (length >= 0x18)
                {
                    var uuid = new byte[16];
                    Buffer.BlockCopy(raw, offset + 0x08, uuid, 0, 16);
                    if (!uuid.All(b => b == 0 || b == 0xFF))
                        sysUuid = new Guid(uuid).ToString();
                }
            }
            else if (type == 2 && length >= 0x08) // Baseboard
            {
                // 0x04 manufacturer, 0x05 product
                boardProduct = GetString(strings, raw[offset + 0x05]);
            }
            else if (type == 4 && length >= 0x1A && procVersion == null) // Processor (SMBIOS 2.0+ Type 4 >= 0x1A)
            {
                // 0x07 Manufacturer (string), 0x10 Processor Version (string)
                procMfg = GetString(strings, raw[offset + 0x07]);
                if (length > 0x10)
                    procVersion = GetString(strings, raw[offset + 0x10]);
            }
            else if (type == 127) // End of table
            {
                break;
            }

            offset = nextStruct;
            if (offset <= stringStart) break; // safety
        }

        return new SmbiosIdentity(
            BiosVersion: NullIfEmpty(biosVersion),
            BiosVendor: NullIfEmpty(biosVendor),
            BiosReleaseDate: NullIfEmpty(biosDate),
            SystemManufacturer: NullIfEmpty(sysMfg),
            SystemProductName: NullIfEmpty(sysProduct),
            SystemSerialNumber: NullIfEmpty(sysSerial),
            SystemUuid: NullIfEmpty(sysUuid),
            BaseboardProduct: NullIfEmpty(boardProduct),
            ProcessorVersion: NullIfEmpty(procVersion),
            ProcessorManufacturer: NullIfEmpty(procMfg));
    }

    /// <summary>
    /// Best available independent CPU brand: CPUID (x86) then SMBIOS Type 4 (x86+ARM).
    /// </summary>
    public static string? GetCpuBrandIndependent()
    {
        var cpuid = GetCpuBrandFromCpuid();
        if (!string.IsNullOrWhiteSpace(cpuid)) return cpuid;
        try
        {
            var smbios = ReadRawSmbios();
            return smbios?.ProcessorVersion;
        }
        catch { return null; }
    }

    private static List<string> ReadSmbiosStrings(byte[] data, int start, int end, out int nextStruct)
    {
        var list = new List<string>();
        int i = start;
        if (i >= end)
        {
            nextStruct = end;
            return list;
        }

        // Double-null ends string set; single null between strings
        if (i + 1 < end && data[i] == 0 && data[i + 1] == 0)
        {
            nextStruct = i + 2;
            return list;
        }

        var sb = new StringBuilder();
        while (i < end)
        {
            if (data[i] == 0)
            {
                list.Add(sb.ToString());
                sb.Clear();
                i++;
                if (i < end && data[i] == 0)
                {
                    i++; // end of string set
                    break;
                }
                continue;
            }
            sb.Append((char)data[i]);
            i++;
        }
        nextStruct = i;
        return list;
    }

    private static string? GetString(List<string> strings, byte index)
    {
        if (index == 0 || index > strings.Count) return null;
        return strings[index - 1];
    }

    private static string? NullIfEmpty(string? s)
        => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
