using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using SysMonitor.Core;
using SysMonitor.Native;

namespace SysMonitor;

/// <summary>以 Win32 取得原始資料，不需系統管理員權限；任一呼叫失敗回傳 null 或空清單。</summary>
[SupportedOSPlatform("windows")]
public sealed unsafe class WindowsMetricsSource : IMetricsSource
{
    private readonly GpuCounter _gpu = new();

    public double? GpuUsage() => _gpu.Read() is { } items ? TopParsing.GpuOverall(items) : null;

    private const int MaximumProcessorsPerGroup = 64;
    private const uint MaximumInterfaces = 4096;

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
