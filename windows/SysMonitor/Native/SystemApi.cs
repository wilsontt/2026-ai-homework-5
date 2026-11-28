using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace SysMonitor.Native;

[SupportedOSPlatform("windows")]
internal static unsafe partial class SystemApi
{
    public const int SystemProcessorPerformanceInformation = 8;

    [StructLayout(LayoutKind.Sequential)]
    public struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys, AvailPhys, TotalPageFile, AvailPageFile, TotalVirtual, AvailVirtual, AvailExtended;
    }

    [LibraryImport("kernel32.dll")]
    public static partial ushort GetActiveProcessorGroupCount();

    [LibraryImport("ntdll.dll")]
    public static partial int NtQuerySystemInformationEx(
        int infoClass, ushort* input, uint inputLength, byte* output, uint outputLength, out uint returnLength);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetSystemCpuSetInformation(
        byte* information, uint bufferLength, out uint returnedLength, nint process, uint flags);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GlobalMemoryStatusEx(ref MemoryStatusEx status);

    [LibraryImport("iphlpapi.dll")]
    public static partial uint GetIfTable2(out byte* table);

    [LibraryImport("iphlpapi.dll")]
    public static partial void FreeMibTable(byte* table);
}
