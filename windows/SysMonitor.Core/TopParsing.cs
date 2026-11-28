using System.Buffers.Binary;
using System.Text;

namespace SysMonitor.Core;

/// <summary>排行用的系統資料解析；位移與長度一律先檢查。</summary>
public static class TopParsing
{
    /// <summary>SYSTEM_PROCESS_INFORMATION 到 I/O 計數為止的長度（x64）。</summary>
    private const int ProcessEntrySize = 248;
    private const int MaximumNameBytes = 1024;

    /// <param name="bufferAddress">緩衝區在記憶體中的位址，用來換算名稱指標。</param>
    public static IReadOnlyList<RawProcess> Processes(ReadOnlySpan<byte> buffer, ulong bufferAddress)
    {
        var result = new List<RawProcess>();
        var offset = 0L;
        while (offset + ProcessEntrySize <= buffer.Length)
        {
            var e = buffer[(int)offset..];
            var pid = BinaryPrimitives.ReadInt64LittleEndian(e[80..]);
            if (pid is > 0 and <= int.MaxValue) // PID 0 是閒置行程
            {
                result.Add(new RawProcess(
                    (int)pid,
                    BinaryPrimitives.ReadInt64LittleEndian(e[32..]),
                    ProcessName(buffer, e, bufferAddress) ?? $"PID {pid}",
                    unchecked(BinaryPrimitives.ReadUInt64LittleEndian(e[40..])
                              + BinaryPrimitives.ReadUInt64LittleEndian(e[48..])),
                    BinaryPrimitives.ReadUInt64LittleEndian(e[8..]),
                    unchecked(BinaryPrimitives.ReadUInt64LittleEndian(e[232..])
                              + BinaryPrimitives.ReadUInt64LittleEndian(e[240..]))));
            }
            var next = BinaryPrimitives.ReadUInt32LittleEndian(e);
            if (next < ProcessEntrySize) break; // 0 是最後一筆
            offset += next;
        }
        return result;
    }

    private static string? ProcessName(ReadOnlySpan<byte> buffer, ReadOnlySpan<byte> entry, ulong bufferAddress)
    {
        var length = BinaryPrimitives.ReadUInt16LittleEndian(entry[56..]);
        var pointer = BinaryPrimitives.ReadUInt64LittleEndian(entry[64..]);
        if (length is 0 or > MaximumNameBytes || pointer < bufferAddress) return null;
        var start = pointer - bufferAddress;
        if (start > (ulong)buffer.Length || (ulong)buffer.Length - start < length) return null;
        var name = Encoding.Unicode.GetString(buffer.Slice((int)start, length));
        return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && name.Length > 4 ? name[..^4] : name;
    }

    /// <summary>各行程的 GPU 使用率：同一引擎類型加總，取最忙的類型。</summary>
    public static IReadOnlyDictionary<int, double> GpuUsage(IEnumerable<(string Instance, double Value)> items) =>
        Engines(items)
            .GroupBy(e => e.Pid)
            .ToDictionary(g => g.Key,
                          g => Math.Min(100, g.GroupBy(e => e.Type).Max(t => t.Sum(e => e.Value))));

    /// <summary>整體使用率：每個引擎跨行程加總，取最忙的引擎；沒有有效資料為 null。</summary>
    public static double? GpuOverall(IEnumerable<(string Instance, double Value)> items)
    {
        var engines = Engines(items).GroupBy(e => e.Engine).ToList();
        return engines.Count == 0 ? null : Math.Min(100, engines.Max(g => g.Sum(e => e.Value)));
    }

    /// <summary>執行個體名稱：pid_1234_luid_…_phys_0_eng_0_engtype_3D。</summary>
    private static IEnumerable<(int Pid, string Engine, string Type, double Value)> Engines(
        IEnumerable<(string Instance, double Value)> items)
    {
        foreach (var (instance, value) in items)
        {
            if (!double.IsFinite(value) || value < 0 || !instance.StartsWith("pid_", StringComparison.Ordinal))
                continue;
            var end = instance.IndexOf('_', 4);
            if (end < 0 || !int.TryParse(instance.AsSpan(4, end - 4), out var pid)) continue;
            var type = instance.IndexOf("engtype_", end, StringComparison.Ordinal);
            if (type < 0) continue;
            yield return (pid, instance[end..], instance[(type + 8)..], value);
        }
    }

    /// <summary>MIB_TCPTABLE_OWNER_PID／MIB_TCP6TABLE_OWNER_PID：每條已建立且非本機迴路的連線回傳其 PID。</summary>
    public static IReadOnlyList<int> TcpOwners(ReadOnlySpan<byte> table, bool ipv6)
    {
        const uint established = 5;
        var rowSize = ipv6 ? 56 : 24;
        var result = new List<int>();
        if (table.Length < 4) return result;
        var count = Math.Min(BinaryPrimitives.ReadUInt32LittleEndian(table), (uint)((table.Length - 4) / rowSize));
        for (var i = 0; i < count; i++)
        {
            var row = table.Slice(4 + i * rowSize, rowSize);
            var state = BinaryPrimitives.ReadUInt32LittleEndian(ipv6 ? row[48..] : row);
            var loopback = ipv6 ? IsLoopback6(row.Slice(24, 16)) : row[12] == 127;
            if (state == established && !loopback)
                result.Add(BinaryPrimitives.ReadInt32LittleEndian(row[(ipv6 ? 52 : 20)..]));
        }
        return result;
    }

    private static bool IsLoopback6(ReadOnlySpan<byte> address)
    {
        if (address[..10].IndexOfAnyExcept((byte)0) >= 0) return false;
        // ::ffff:127.x.x.x
        if (address[10] == 0xFF && address[11] == 0xFF) return address[12] == 127;
        return address[10..15].IndexOfAnyExcept((byte)0) < 0 && address[15] == 1;
    }
}
