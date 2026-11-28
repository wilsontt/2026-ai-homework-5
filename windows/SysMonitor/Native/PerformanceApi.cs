using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace SysMonitor.Native;

/// <summary>行程清單、效能計數器與 TCP 連線表。</summary>
[SupportedOSPlatform("windows")]
internal static unsafe partial class PerformanceApi
{
    public const int SystemProcessInformation = 5;
    public const int StatusInfoLengthMismatch = unchecked((int)0xC0000004);
    public const uint PdhFormatDouble = 0x00000200;
    public const uint PdhMoreData = 0x800007D2;
    public const uint ErrorInsufficientBuffer = 122;
    public const int AddressFamilyIPv4 = 2, AddressFamilyIPv6 = 23, TcpTableOwnerPidAll = 5;

    /// <summary>PDH_FMT_COUNTERVALUE_ITEM_W</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct CounterItem
    {
        public nint Name;
        public uint Status;
        public double Value;
    }

    [LibraryImport("ntdll.dll")]
    public static partial int NtQuerySystemInformation(int infoClass, byte* buffer, uint length,
        out uint returnLength);

    [LibraryImport("pdh.dll")]
    public static partial uint PdhOpenQueryW(nint dataSource, nint userData, out nint query);

    [LibraryImport("pdh.dll", StringMarshalling = StringMarshalling.Utf16)]
    public static partial uint PdhAddEnglishCounterW(nint query, string path, nint userData, out nint counter);

    [LibraryImport("pdh.dll")]
    public static partial uint PdhCollectQueryData(nint query);

    [LibraryImport("pdh.dll")]
    public static partial uint PdhGetFormattedCounterArrayW(nint counter, uint format, ref uint bufferSize,
        out uint itemCount, byte* buffer);

    [LibraryImport("pdh.dll")]
    public static partial uint PdhCloseQuery(nint query);

    [LibraryImport("iphlpapi.dll")]
    public static partial uint GetExtendedTcpTable(byte* table, ref uint size,
        [MarshalAs(UnmanagedType.Bool)] bool ordered, int addressFamily, int tableClass, uint reserved);
}
