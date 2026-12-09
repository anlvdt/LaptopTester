using System.Runtime.InteropServices;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Pure native COM WMI client calling <c>wbemprox.dll</c> / <c>ole32.dll</c> directly
/// (<c>IWbemLocator</c> / <c>IWbemServices</c> / <c>IWbemClassObject</c>).
/// Eliminates <c>System.Management</c>'s hard dependency on .NET Framework 4.0's
/// <c>wminet_utils.dll</c>, which is absent on Windows PE images such as NHV BOOT.
/// </summary>
public static class NativeWmiClient
{
    private const uint CLSCTX_INPROC_SERVER = 0x1;
    private const uint RPC_C_AUTHN_WINNT = 10;
    private const uint RPC_C_AUTHZ_NONE = 0;
    private const uint RPC_C_AUTHN_LEVEL_CALL = 3;
    private const uint RPC_C_IMP_LEVEL_IMPERSONATE = 3;
    private const uint EOAC_NONE = 0;

    private const int WBEM_FLAG_RETURN_IMMEDIATELY = 0x10;
    private const int WBEM_FLAG_FORWARD_ONLY = 0x20;
    private const int WBEM_FLAG_NONSYSTEM_ONLY = 0x40;
    private const int WBEM_S_NO_ERROR = 0;

    private const int CIM_FLAG_ARRAY = 0x2000;
    private const int CIM_UINT8 = 17;
    private const int CIM_UINT16 = 18;
    private const int CIM_UINT32 = 19;
    private const int CIM_SINT64 = 20;
    private const int CIM_UINT64 = 21;
    private const int CIM_STRING = 8;
    private const int CIM_CHAR16 = 103;

    private static readonly Guid ClsidWbemLocator = new("4590F811-1D3A-11D0-891F-00AA004B2E24");
    private static readonly Guid IidIWbemLocator = new("DC12A687-737F-11CF-884D-00AA004B2E24");

    /// <summary>
    /// Normalize scope strings such as <c>"root\CIMV2"</c>, <c>"\\.\root\WMI"</c>, or <c>null</c>
    /// into the form expected by <c>IWbemLocator.ConnectServer</c>.
    /// </summary>
    internal static string NormalizeScope(string? scope)
    {
        if (string.IsNullOrWhiteSpace(scope))
            return @"root\CIMV2";

        var trimmed = scope.Trim();
        if (trimmed.StartsWith(@"\\.\", StringComparison.Ordinal))
            trimmed = trimmed.Substring(4);
        return string.IsNullOrWhiteSpace(trimmed) ? @"root\CIMV2" : trimmed;
    }

    /// <summary>
    /// Returns true if native COM WMI (<c>IWbemLocator.ConnectServer</c>) succeeds on this OS.
    /// </summary>
    public static bool CanConnect(string scope = @"root\CIMV2")
    {
        if (!OperatingSystem.IsWindows())
            return false;

        return RunOnMta(() =>
        {
            IWbemLocator? locator = null;
            IWbemServices? services = null;
            try
            {
                locator = CreateLocator();
                if (locator == null)
                    return false;

                int hr = locator.ConnectServer(
                    NormalizeScope(scope), null, null, null, 0, null, IntPtr.Zero, out services);
                return hr >= 0 && services != null;
            }
            catch
            {
                return false;
            }
            finally
            {
                ReleaseCom(services);
                ReleaseCom(locator);
            }
        });
    }

    /// <summary>
    /// Executes a WQL query against <paramref name="scope"/> and returns projected rows as
    /// case-insensitive dictionaries. Never throws for WMI/WinPE unavailability; returns an
    /// empty list on failure.
    /// </summary>
    public static List<Dictionary<string, object?>> Query(
        string query,
        string scope = @"root\CIMV2",
        int timeoutMs = 12000)
    {
        if (!OperatingSystem.IsWindows() || string.IsNullOrWhiteSpace(query))
            return new List<Dictionary<string, object?>>();

        return RunOnMta(() => QueryCore(query, NormalizeScope(scope), timeoutMs <= 0 ? 12000 : timeoutMs));
    }

    private static T RunOnMta<T>(Func<T> action)
    {
        if (Thread.CurrentThread.GetApartmentState() == ApartmentState.MTA)
            return action();

        return Task.Run(action).GetAwaiter().GetResult();
    }

    private static List<Dictionary<string, object?>> QueryCore(string query, string scope, int timeoutMs)
    {
        var results = new List<Dictionary<string, object?>>();
        IWbemLocator? locator = null;
        IWbemServices? services = null;
        IEnumWbemClassObject? enumerator = null;

        try
        {
            locator = CreateLocator();
            if (locator == null)
                return results;

            int hr = locator.ConnectServer(scope, null, null, null, 0, null, IntPtr.Zero, out services);
            if (hr < 0 || services == null)
                return results;

            ApplyProxyBlanket(services, typeof(IWbemServices));

            hr = services.ExecQuery(
                "WQL",
                query,
                WBEM_FLAG_FORWARD_ONLY | WBEM_FLAG_RETURN_IMMEDIATELY,
                IntPtr.Zero,
                out enumerator);
            if (hr < 0 || enumerator == null)
                return results;

            ApplyProxyBlanket(enumerator, typeof(IEnumWbemClassObject));

            while (true)
            {
                IWbemClassObject? obj = null;
                try
                {
                    int nextHr = enumerator.Next(timeoutMs, 1, out obj, out uint returned);
                    if (nextHr != WBEM_S_NO_ERROR || returned == 0 || obj == null)
                        break;

                    var row = ReadProperties(obj);
                    results.Add(row);
                }
                finally
                {
                    ReleaseCom(obj);
                }
            }
        }
        catch
        {
            // Fail-soft across stripped WinPE / disabled WMI environments
        }
        finally
        {
            ReleaseCom(enumerator);
            ReleaseCom(services);
            ReleaseCom(locator);
        }

        return results;
    }

    private static Dictionary<string, object?> ReadProperties(IWbemClassObject obj)
    {
        var dict = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

        if (obj.BeginEnumeration(WBEM_FLAG_NONSYSTEM_ONLY) < 0)
            return dict;

        try
        {
            while (true)
            {
                int hr = obj.Next(0, out string? name, out object? rawVal, out int cimType, out _);
                if (hr != WBEM_S_NO_ERROR)
                    break;

                if (string.IsNullOrEmpty(name))
                    continue;

                dict[name] = NormalizeCimValue(rawVal, cimType);
            }
        }
        finally
        {
            try { obj.EndEnumeration(); } catch { /* best-effort cleanup */ }
        }

        return dict;
    }

    /// <summary>
    /// Converts COM VARIANT / CIM types returned by <c>IWbemClassObject.Next</c> into the
    /// standard CLR types callers expect from WMI (matching <c>System.Management</c> conventions).
    /// </summary>
    internal static object? NormalizeCimValue(object? raw, int cimType)
    {
        if (raw is null || raw == DBNull.Value)
            return null;

        bool isArray = (cimType & CIM_FLAG_ARRAY) != 0;
        int baseType = cimType & ~CIM_FLAG_ARRAY;

        if (isArray)
        {
            if (raw is Array arr)
                return NormalizeCimArray(arr, baseType);
            return raw;
        }

        try
        {
            switch (baseType)
            {
                case CIM_UINT64:
                    if (raw is ulong u64) return u64;
                    if (raw is string sU64 && ulong.TryParse(sU64, out var parsedU64)) return parsedU64;
                    return Convert.ToUInt64(raw);

                case CIM_SINT64:
                    if (raw is long i64) return i64;
                    if (raw is string sI64 && long.TryParse(sI64, out var parsedI64)) return parsedI64;
                    return Convert.ToInt64(raw);

                case CIM_UINT32:
                    if (raw is uint u32) return u32;
                    if (raw is int i32) return unchecked((uint)i32);
                    return Convert.ToUInt32(raw);

                case CIM_UINT16:
                    if (raw is ushort u16) return u16;
                    if (raw is short i16) return unchecked((ushort)i16);
                    if (raw is int i32For16) return unchecked((ushort)i32For16);
                    return Convert.ToUInt16(raw);

                case CIM_UINT8:
                    if (raw is byte u8) return u8;
                    if (raw is sbyte i8) return unchecked((byte)i8);
                    return Convert.ToByte(raw);

                case CIM_CHAR16:
                    if (raw is char c16) return c16;
                    if (raw is string sChar && sChar.Length > 0) return sChar[0];
                    return (char)unchecked((ushort)Convert.ToInt32(raw));

                default:
                    return raw;
            }
        }
        catch
        {
            return raw;
        }
    }

    private static object NormalizeCimArray(Array arr, int baseType)
    {
        try
        {
            switch (baseType)
            {
                case CIM_UINT8:
                    if (arr is byte[] bArr) return bArr;
                    var bytes = new byte[arr.Length];
                    for (int i = 0; i < arr.Length; i++)
                        bytes[i] = Convert.ToByte(arr.GetValue(i));
                    return bytes;

                case CIM_UINT16:
                    if (arr is ushort[] usArr) return usArr;
                    var ushorts = new ushort[arr.Length];
                    for (int i = 0; i < arr.Length; i++)
                    {
                        var el = arr.GetValue(i);
                        ushorts[i] = el is int iv ? unchecked((ushort)iv)
                            : el is short sv ? unchecked((ushort)sv)
                            : Convert.ToUInt16(el);
                    }
                    return ushorts;

                case CIM_UINT32:
                    if (arr is uint[] uiArr) return uiArr;
                    var uints = new uint[arr.Length];
                    for (int i = 0; i < arr.Length; i++)
                    {
                        var el = arr.GetValue(i);
                        uints[i] = el is int iv ? unchecked((uint)iv) : Convert.ToUInt32(el);
                    }
                    return uints;

                case CIM_STRING:
                    if (arr is string[] strArr) return strArr;
                    var strs = new string[arr.Length];
                    for (int i = 0; i < arr.Length; i++)
                        strs[i] = arr.GetValue(i)?.ToString() ?? "";
                    return strs;

                case CIM_CHAR16:
                    if (arr is char[] cArr) return cArr;
                    var chars = new char[arr.Length];
                    for (int i = 0; i < arr.Length; i++)
                    {
                        var el = arr.GetValue(i);
                        chars[i] = el is char ch ? ch
                            : el is string s && s.Length > 0 ? s[0]
                            : (char)unchecked((ushort)Convert.ToInt32(el));
                    }
                    return chars;

                default:
                    return arr;
            }
        }
        catch
        {
            return arr;
        }
    }

    private static IWbemLocator? CreateLocator()
    {
        var clsid = ClsidWbemLocator;
        var iid = IidIWbemLocator;
        int hr = CoCreateInstance(ref clsid, IntPtr.Zero, CLSCTX_INPROC_SERVER, ref iid, out var obj);
        if (hr < 0 || obj == null)
            return null;
        return obj as IWbemLocator;
    }

    private static void ApplyProxyBlanket(object comObj, Type ifaceType)
    {
        IntPtr pIface = IntPtr.Zero;
        IntPtr pUnk = IntPtr.Zero;
        try
        {
            // COM requires CoSetProxyBlanket on the exact interface proxy (not just IUnknown)
            // or EnumWbemClassObject.Next returns WBEM_E_ACCESS_DENIED (0x80041003).
            pIface = Marshal.GetComInterfaceForObject(comObj, ifaceType);
            _ = CoSetProxyBlanket(
                pIface,
                RPC_C_AUTHN_WINNT,
                RPC_C_AUTHZ_NONE,
                IntPtr.Zero,
                RPC_C_AUTHN_LEVEL_CALL,
                RPC_C_IMP_LEVEL_IMPERSONATE,
                IntPtr.Zero,
                EOAC_NONE);

            pUnk = Marshal.GetIUnknownForObject(comObj);
            _ = CoSetProxyBlanket(
                pUnk,
                RPC_C_AUTHN_WINNT,
                RPC_C_AUTHZ_NONE,
                IntPtr.Zero,
                RPC_C_AUTHN_LEVEL_CALL,
                RPC_C_IMP_LEVEL_IMPERSONATE,
                IntPtr.Zero,
                EOAC_NONE);
        }
        catch
        {
            // Inproc providers or stripped WinPE security contexts may not require blanket; ignore
        }
        finally
        {
            if (pUnk != IntPtr.Zero)
                Marshal.Release(pUnk);
            if (pIface != IntPtr.Zero)
                Marshal.Release(pIface);
        }
    }

    private static void ReleaseCom(object? comObj)
    {
        if (comObj != null && Marshal.IsComObject(comObj))
        {
            try { Marshal.FinalReleaseComObject(comObj); } catch { /* ignore */ }
        }
    }

    [DllImport("ole32.dll")]
    private static extern int CoCreateInstance(
        ref Guid rclsid,
        IntPtr pUnkOuter,
        uint dwClsContext,
        ref Guid riid,
        [MarshalAs(UnmanagedType.IUnknown)] out object? ppv);

    [DllImport("ole32.dll")]
    private static extern int CoSetProxyBlanket(
        IntPtr pProxy,
        uint dwAuthnSvc,
        uint dwAuthzSvc,
        IntPtr pServerPrincName,
        uint dwAuthnLevel,
        uint dwImpLevel,
        IntPtr pAuthInfo,
        uint dwCapabilities);

    [ComImport]
    [Guid("DC12A687-737F-11CF-884D-00AA004B2E24")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IWbemLocator
    {
        [PreserveSig]
        int ConnectServer(
            [MarshalAs(UnmanagedType.BStr)] string strNetworkResource,
            [MarshalAs(UnmanagedType.BStr)] string? strUser,
            [MarshalAs(UnmanagedType.BStr)] string? strPassword,
            [MarshalAs(UnmanagedType.BStr)] string? strLocale,
            int lSecurityFlags,
            [MarshalAs(UnmanagedType.BStr)] string? strAuthority,
            IntPtr pCtx,
            [MarshalAs(UnmanagedType.Interface)] out IWbemServices? ppNamespace);
    }

    [ComImport]
    [Guid("9556DC99-828C-11CF-A37E-00AA003240C7")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IWbemServices
    {
        // Slots 3..19 must match exact COM vtable order before ExecQuery at slot 20
        [PreserveSig] int _OpenNamespace();
        [PreserveSig] int _CancelAsyncCall();
        [PreserveSig] int _QueryObjectSink();
        [PreserveSig] int _GetObject();
        [PreserveSig] int _GetObjectAsync();
        [PreserveSig] int _PutClass();
        [PreserveSig] int _PutClassAsync();
        [PreserveSig] int _DeleteClass();
        [PreserveSig] int _DeleteClassAsync();
        [PreserveSig] int _CreateClassEnum();
        [PreserveSig] int _CreateClassEnumAsync();
        [PreserveSig] int _PutInstance();
        [PreserveSig] int _PutInstanceAsync();
        [PreserveSig] int _DeleteInstance();
        [PreserveSig] int _DeleteInstanceAsync();
        [PreserveSig] int _CreateInstanceEnum();
        [PreserveSig] int _CreateInstanceEnumAsync();

        [PreserveSig]
        int ExecQuery(
            [MarshalAs(UnmanagedType.BStr)] string strQueryLanguage,
            [MarshalAs(UnmanagedType.BStr)] string strQuery,
            int lFlags,
            IntPtr pCtx,
            [MarshalAs(UnmanagedType.Interface)] out IEnumWbemClassObject? ppEnum);
    }

    [ComImport]
    [Guid("027947E1-D731-11CE-A357-000000000001")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IEnumWbemClassObject
    {
        [PreserveSig]
        int Reset();

        [PreserveSig]
        int Next(
            int lTimeout,
            uint uCount,
            [MarshalAs(UnmanagedType.Interface)] out IWbemClassObject? apObjects,
            out uint puReturned);
    }

    [ComImport]
    [Guid("DC12A681-737F-11CF-884D-00AA004B2E24")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IWbemClassObject
    {
        [PreserveSig] int _GetQualifierSet();
        [PreserveSig] int _Get();
        [PreserveSig] int _Put();
        [PreserveSig] int _Delete();
        [PreserveSig] int _GetNames();

        [PreserveSig]
        int BeginEnumeration(int lEnumFlags);

        [PreserveSig]
        int Next(
            int lFlags,
            [MarshalAs(UnmanagedType.BStr)] out string? strName,
            [MarshalAs(UnmanagedType.Struct)] out object? pVal,
            out int pType,
            out int plFlavor);

        [PreserveSig]
        int EndEnumeration();
    }
}
