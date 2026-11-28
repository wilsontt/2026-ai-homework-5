using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security;
using Microsoft.Win32;
using SysMonitor.Core;
using SysMonitor.Native;
// Windows Forms 也有同名型別
using PowerStatus = SysMonitor.Core.PowerStatus;

namespace SysMonitor;

/// <summary>以 Win32 取得原始資料，不需系統管理員權限；任一呼叫失敗回傳 null 或空清單。</summary>
[SupportedOSPlatform("windows")]
public sealed unsafe class WindowsMetricsSource : IMetricsSource
{
    private const int MaximumProcessorsPerGroup = 64;
    private const uint MaximumInterfaces = 4096;
    private const int PowerStatusBytes = 12;
    /// <summary>顯示介面卡的裝置類別。</summary>
    private const string DisplayClass =
        @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";

    private readonly PdhCounter _gpu = new(PdhCounter.GpuEngine, needsTwoSamples: true);
    private readonly PdhCounter _thermal = new(PdhCounter.ThermalZone, needsTwoSamples: false);

    public double? GpuUsage() => _gpu.Read() is { } items ? TopParsing.GpuOverall(items) : null;

    public IReadOnlyList<double>? ThermalZonesKelvin() => _thermal.Read()?.Select(i => i.Value).ToList();

    public string? GpuName()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(DisplayClass);
            return key is null ? null : Sensors.GpuName(key.GetSubKeyNames()
                .Where(n => n.Length == 4 && n.All(char.IsAsciiDigit))
                .Select(n => Adapter(key, n)).OfType<DisplayAdapter>().ToList());
        }
        catch (Exception e) when (e is SecurityException or UnauthorizedAccessException or IOException)
        {
            return null;
        }
    }

    private static DisplayAdapter? Adapter(RegistryKey parent, string name)
    {
        try
        {
            using var key = parent.OpenSubKey(name);
            return key?.GetValue("DriverDesc") is string description
                ? new DisplayAdapter(description, key.GetValue("MatchingDeviceId") as string) : null;
        }
        catch (Exception e) when (e is SecurityException or UnauthorizedAccessException or IOException)
        {
            return null;
        }
    }

    public PowerStatus? PowerStatus()
    {
        var buffer = stackalloc byte[PowerStatusBytes];
        return PowerApi.GetSystemPowerStatus(buffer)
            ? NativeLayouts.PowerStatus(new ReadOnlySpan<byte>(buffer, PowerStatusBytes)) : null;
    }

    public IReadOnlyList<BatteryCapacity> Batteries() => BatteryReader.Read();

    public Guid? PowerScheme()
    {
        if (PowerApi.PowerGetActiveScheme(0, out var scheme) != 0 || scheme is null) return null;
        var result = *scheme;
        PowerApi.LocalFree(scheme);
        return result;
    }

    /// <summary>逐處理器群組讀取，超過 64 個邏輯處理器的伺服器也完整。</summary>
    public IReadOnlyList<CpuTimes>? CpuTimes()
    {
        var result = new List<CpuTimes>();
        var buffer = new byte[MaximumProcessorsPerGroup * NativeLayouts.ProcessorTimesSize];
        var groups = SystemApi.GetActiveProcessorGroupCount();
        for (ushort group = 0; group < groups; group++)
        {
            fixed (byte* output = buffer)
            {
                var status = SystemApi.NtQuerySystemInformationEx(
                    SystemApi.SystemProcessorPerformanceInformation, &group, sizeof(ushort),
                    output, (uint)buffer.Length, out var length);
                if (status != 0 || length > buffer.Length) return null;
                result.AddRange(NativeLayouts.ProcessorTimes(buffer.AsSpan(0, (int)length)));
            }
        }
        return result.Count > 0 ? result : null;
    }

    public IReadOnlyList<string?> CoreKinds()
    {
        SystemApi.GetSystemCpuSetInformation(null, 0, out var length, 0, 0);
        if (length == 0) return [];
        var buffer = new byte[length];
        fixed (byte* output = buffer)
        {
            return SystemApi.GetSystemCpuSetInformation(output, length, out var written, 0, 0)
                ? NativeLayouts.CoreKinds(buffer.AsSpan(0, (int)Math.Min(written, length)))
                : [];
        }
    }

    public MemoryStatus? Memory()
    {
        var status = new SystemApi.MemoryStatusEx { Length = (uint)Marshal.SizeOf<SystemApi.MemoryStatusEx>() };
        return SystemApi.GlobalMemoryStatusEx(ref status)
            ? new MemoryStatus(status.TotalPhys, status.AvailPhys) : null;
    }

    public IReadOnlyList<InterfaceCounter>? Interfaces()
    {
        if (SystemApi.GetIfTable2(out var table) != 0) return null;
        try
        {
            var count = *(uint*)table;
            if (count > MaximumInterfaces) return null;
            // 筆數之後對齊 8 位元組才是資料列
            return NativeLayouts.Interfaces(
                new ReadOnlySpan<byte>(table + 8, (int)count * NativeLayouts.InterfaceRowSize));
        }
        finally
        {
            SystemApi.FreeMibTable(table);
        }
    }

    public IReadOnlyList<RawVolume> Volumes()
    {
        DriveInfo[] drives;
        try { drives = DriveInfo.GetDrives(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; }
        var system = Path.GetPathRoot(Environment.SystemDirectory);
        return drives.Select(d => Read(d, system)).OfType<RawVolume>().ToList();
    }

    private static RawVolume? Read(DriveInfo drive, string? system)
    {
        var kind = drive.DriveType switch
        {
            DriveType.Fixed => VolumeKind.Fixed,
            DriveType.Removable => VolumeKind.Removable,
            DriveType.Network => VolumeKind.Network,
            DriveType.CDRom => VolumeKind.Optical,
            _ => VolumeKind.Other,
        };
        // 網路磁碟離線時查詢會卡很久，非本機磁碟不讀容量
        if (kind is not (VolumeKind.Fixed or VolumeKind.Removable)) return null;
        try
        {
            if (!drive.IsReady) return null;
            return new RawVolume(drive.VolumeLabel, drive.Name, kind, true, drive.TotalSize, drive.TotalFreeSpace,
                                 string.Equals(drive.Name, system, StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
