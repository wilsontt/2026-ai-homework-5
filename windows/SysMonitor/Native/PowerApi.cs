using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;

namespace SysMonitor.Native;

/// <summary>電源狀態、電源方案與電池裝置。</summary>
[SupportedOSPlatform("windows")]
internal static unsafe partial class PowerApi
{
    /// <summary>GUID_DEVCLASS_BATTERY</summary>
    public static readonly Guid BatteryInterface = new("72631e54-78a4-11d0-bcf7-00aa00b7b32a");
    /// <summary>DIGCF_PRESENT | DIGCF_DEVICEINTERFACE</summary>
    public const uint PresentInterfaces = 0x12;
    /// <summary>x64 的 SP_DEVICE_INTERFACE_DETAIL_DATA_W.cbSize；路徑從第 4 個位元組開始。</summary>
    public const uint DetailHeaderSize = 8;
    public const int DevicePathOffset = 4;
    public const uint IoctlBatteryQueryTag = 0x294040, IoctlBatteryQueryInformation = 0x294044;
    public const uint GenericRead = 0x80000000, GenericWrite = 0x40000000;
    public const uint ShareReadWrite = 0x3, OpenExisting = 3;

    /// <summary>SP_DEVICE_INTERFACE_DATA</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct DeviceInterfaceData
    {
        public uint Size;
        public Guid InterfaceClass;
        public uint Flags;
        public nint Reserved;
    }

    /// <summary>BATTERY_QUERY_INFORMATION；InformationLevel 0 為 BatteryInformation。</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct BatteryQueryInformation
    {
        public uint BatteryTag;
        public int InformationLevel;
        public int AtRate;
    }

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetSystemPowerStatus(byte* status);

    [LibraryImport("powrprof.dll")]
    public static partial uint PowerGetActiveScheme(nint rootKey, out Guid* scheme);

    [LibraryImport("kernel32.dll")]
    public static partial nint LocalFree(void* memory);

    [LibraryImport("setupapi.dll", EntryPoint = "SetupDiGetClassDevsW")]
    public static partial nint SetupDiGetClassDevs(Guid* classGuid, nint enumerator, nint parent, uint flags);

    [LibraryImport("setupapi.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetupDiEnumDeviceInterfaces(nint set, nint deviceInfo, Guid* classGuid, uint index,
        DeviceInterfaceData* data);

    [LibraryImport("setupapi.dll", EntryPoint = "SetupDiGetDeviceInterfaceDetailW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetupDiGetDeviceInterfaceDetail(nint set, DeviceInterfaceData* data, byte* detail,
        uint size, out uint requiredSize, nint deviceInfo);

    [LibraryImport("setupapi.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetupDiDestroyDeviceInfoList(nint set);

    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", StringMarshalling = StringMarshalling.Utf16)]
    public static partial SafeFileHandle CreateFile(string path, uint access, uint share, nint security,
        uint disposition, uint flags, nint template);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DeviceIoControl(SafeFileHandle device, uint code, void* input, uint inputSize,
        void* output, uint outputSize, out uint returned, nint overlapped);
}
