using System.Buffers.Binary;
using System.Text;

namespace SysMonitor.Core;

/// <summary>Win32 結構的位元組解析（位移固定，獨立出來以便在任何平台測試）。</summary>
public static class NativeLayouts
{
    /// <summary>SYSTEM_PROCESSOR_PERFORMANCE_INFORMATION</summary>
    public const int ProcessorTimesSize = 48;
    /// <summary>MIB_IF_ROW2</summary>
    public const int InterfaceRowSize = 1352;
    private const int CpuSetMinimumSize = 19;
    private const int PowerStatusSize = 12;
    private const int BatteryInformationSize = 36;

    public static IReadOnlyList<CpuTimes> ProcessorTimes(ReadOnlySpan<byte> buffer)
    {
        var result = new List<CpuTimes>(buffer.Length / ProcessorTimesSize);
        for (var offset = 0; offset + ProcessorTimesSize <= buffer.Length; offset += ProcessorTimesSize)
        {
            var record = buffer[offset..];
            result.Add(new CpuTimes(BinaryPrimitives.ReadUInt64LittleEndian(record),
                                    BinaryPrimitives.ReadUInt64LittleEndian(record[8..]),
                                    BinaryPrimitives.ReadUInt64LittleEndian(record[16..])));
        }
        return result;
    }

    /// <summary>
    /// 解析 SYSTEM_CPU_SET_INFORMATION，依（群組, 邏輯處理器）排序。
    /// EfficiencyClass 有兩種以上時最高者為效能核心，其餘為節能核心；只有一種視為不明。
    /// </summary>
    public static IReadOnlyList<string?> CoreKinds(ReadOnlySpan<byte> buffer)
    {
        var cores = new List<(ushort Group, byte Index, byte Efficiency)>();
        var offset = 0;
        while (offset + CpuSetMinimumSize <= buffer.Length)
        {
            var record = buffer[offset..];
            var size = (long)BinaryPrimitives.ReadUInt32LittleEndian(record);
            if (size < CpuSetMinimumSize || size > record.Length) break;
            if (BinaryPrimitives.ReadUInt32LittleEndian(record[4..]) == 0) // CpuSetInformation
                cores.Add((BinaryPrimitives.ReadUInt16LittleEndian(record[12..]), record[14], record[18]));
            offset += (int)size;
        }
        if (cores.Count == 0) return [];
        var highest = cores.Max(c => c.Efficiency);
        var mixed = cores.Any(c => c.Efficiency != highest);
        return cores.OrderBy(c => c.Group).ThenBy(c => c.Index)
            .Select(c => !mixed ? null : c.Efficiency == highest ? "performance" : "efficiency")
            .ToList();
    }

    /// <summary>解析 SYSTEM_POWER_STATUS；255 代表未知。</summary>
    public static PowerStatus? PowerStatus(ReadOnlySpan<byte> bytes)
    {
        const byte unknown = 255, charging = 8, noBattery = 128;
        if (bytes.Length < PowerStatusSize) return null;
        byte ac = bytes[0], flag = bytes[1], percent = bytes[2];
        bool? known = flag == unknown ? null : true;
        return new PowerStatus(
            known is null ? null : (flag & noBattery) == 0,
            percent <= 100 ? percent : null,
            ac switch { 0 => false, 1 => true, _ => null },
            known is null ? null : (flag & charging) != 0);
    }

    /// <summary>解析 BATTERY_INFORMATION；UPS 等非系統電池回傳 null。</summary>
    public static BatteryCapacity? BatteryInformation(ReadOnlySpan<byte> bytes)
    {
        const uint systemBattery = 0x80000000;
        if (bytes.Length < BatteryInformationSize
            || (BinaryPrimitives.ReadUInt32LittleEndian(bytes) & systemBattery) == 0) return null;
        return new BatteryCapacity(BinaryPrimitives.ReadUInt32LittleEndian(bytes[12..]),
                                   BinaryPrimitives.ReadUInt32LittleEndian(bytes[16..]),
                                   BinaryPrimitives.ReadUInt32LittleEndian(bytes[32..]));
    }

    /// <summary>解析 MIB_IF_ROW2 陣列。</summary>
    public static IReadOnlyList<InterfaceCounter> Interfaces(ReadOnlySpan<byte> rows)
    {
        const int aliasOffset = 28, aliasBytes = 514, flagsOffset = 1152, statusOffset = 1156;
        const int receivedOffset = 1208, sentOffset = 1280;
        const byte hardwareFlag = 0b01, filterFlag = 0b10;
        const int statusUp = 1;

        var result = new List<InterfaceCounter>(rows.Length / InterfaceRowSize);
        for (var offset = 0; offset + InterfaceRowSize <= rows.Length; offset += InterfaceRowSize)
        {
            var row = rows.Slice(offset, InterfaceRowSize);
            var alias = Encoding.Unicode.GetString(row.Slice(aliasOffset, aliasBytes));
            var end = alias.IndexOf('\0');
            var flags = row[flagsOffset];
            result.Add(new InterfaceCounter(
                end < 0 ? alias : alias[..end],
                (flags & hardwareFlag) != 0 && (flags & filterFlag) == 0,
                BinaryPrimitives.ReadInt32LittleEndian(row[statusOffset..]) == statusUp,
                BinaryPrimitives.ReadUInt64LittleEndian(row[receivedOffset..]),
                BinaryPrimitives.ReadUInt64LittleEndian(row[sentOffset..])));
        }
        return result;
    }
}
