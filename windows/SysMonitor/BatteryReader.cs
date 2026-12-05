using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using SysMonitor.Core;
using SysMonitor.Native;

namespace SysMonitor;

/// <summary>直接向電池裝置查詢容量與循環次數，不需系統管理員權限；任一步失敗略過該電池。</summary>
[SupportedOSPlatform("windows")]
internal static unsafe class BatteryReader
{
    private const uint MaximumBatteries = 8;
    private const uint MaximumDetailBytes = 4096;
    private const int InformationBytes = 36;

    public static IReadOnlyList<BatteryCapacity> Read()
    {
        var result = new List<BatteryCapacity>();
        var classGuid = PowerApi.BatteryInterface;
        var set = PowerApi.SetupDiGetClassDevs(&classGuid, 0, 0, PowerApi.PresentInterfaces);
        if (set == -1) return result;
        try
        {
            for (uint index = 0; index < MaximumBatteries; index++)
            {
                var data = new PowerApi.DeviceInterfaceData
                {
                    Size = (uint)Marshal.SizeOf<PowerApi.DeviceInterfaceData>(),
                };
                if (!PowerApi.SetupDiEnumDeviceInterfaces(set, 0, &classGuid, index, &data)) break;
                if (DevicePath(set, &data) is { } path && Query(path) is { } battery) result.Add(battery);
            }
        }
        finally
        {
            PowerApi.SetupDiDestroyDeviceInfoList(set);
        }
        return result;
    }

    private static string? DevicePath(nint set, PowerApi.DeviceInterfaceData* data)
    {
        PowerApi.SetupDiGetDeviceInterfaceDetail(set, data, null, 0, out var size, 0);
        if (size is <= PowerApi.DetailHeaderSize or > MaximumDetailBytes) return null;
        var buffer = new byte[size];
        fixed (byte* pointer = buffer)
        {
            *(uint*)pointer = PowerApi.DetailHeaderSize;
            if (!PowerApi.SetupDiGetDeviceInterfaceDetail(set, data, pointer, size, out _, 0)) return null;
            var characters = (int)(size - PowerApi.DevicePathOffset) / sizeof(char);
            var path = new string((char*)(pointer + PowerApi.DevicePathOffset), 0, characters);
            var end = path.IndexOf('\0');
            return end < 0 ? path : path[..end];
        }
    }

    private static BatteryCapacity? Query(string path)
    {
        // QueryTag / QueryInformation 的 IOCTL 存取位元是 FILE_READ_ACCESS，不要求寫入。
        using var device = PowerApi.CreateFile(path, PowerApi.GenericRead,
            PowerApi.ShareReadWrite, 0, PowerApi.OpenExisting, 0, 0);
        if (device.IsInvalid) return null;
        uint wait = 0, tag = 0;
        if (!PowerApi.DeviceIoControl(device, PowerApi.IoctlBatteryQueryTag, &wait, sizeof(uint),
                &tag, sizeof(uint), out _, 0) || tag == 0) return null;
        var query = new PowerApi.BatteryQueryInformation { BatteryTag = tag };
        var buffer = stackalloc byte[InformationBytes];
        return PowerApi.DeviceIoControl(device, PowerApi.IoctlBatteryQueryInformation, &query,
                (uint)sizeof(PowerApi.BatteryQueryInformation), buffer, InformationBytes, out var returned, 0)
            ? NativeLayouts.BatteryInformation(new ReadOnlySpan<byte>(buffer, (int)Math.Min(returned, InformationBytes)))
            : null;
    }
}
