using System.Buffers.Binary;
using System.Text;
using SysMonitor.Core;

namespace SysMonitor.Tests;

public class NativeLayoutsTests
{
    [Fact]
    public void ParsesProcessorTimes()
    {
        var buffer = new byte[96];
        BinaryPrimitives.WriteUInt64LittleEndian(buffer.AsSpan(48), 10);      // Idle
        BinaryPrimitives.WriteUInt64LittleEndian(buffer.AsSpan(56), 20);      // Kernel
        BinaryPrimitives.WriteUInt64LittleEndian(buffer.AsSpan(64), 30);      // User
        var times = NativeLayouts.ProcessorTimes(buffer);
        Assert.Equal(2, times.Count);
        Assert.Equal(new CpuTimes(10, 20, 30), times[1]);
        Assert.Empty(NativeLayouts.ProcessorTimes(new byte[47]));
    }

    private static byte[] CpuSet(ushort group, byte index, byte efficiency)
    {
        var record = new byte[32];
        BinaryPrimitives.WriteUInt32LittleEndian(record, 32);
        BinaryPrimitives.WriteUInt16LittleEndian(record.AsSpan(12), group);
        record[14] = index;
        record[18] = efficiency;
        return record;
    }

    [Fact]
    public void CoreKindsFollowGroupAndIndexOrder()
    {
        byte[] buffer = [.. CpuSet(1, 0, 0), .. CpuSet(0, 1, 1), .. CpuSet(0, 0, 0)];
        Assert.Equal(new[] { "efficiency", "performance", "efficiency" }, NativeLayouts.CoreKinds(buffer));
    }

    [Fact]
    public void SingleEfficiencyClassIsUnknownAndBadSizeStops()
    {
        byte[] same = [.. CpuSet(0, 0, 0), .. CpuSet(0, 1, 0)];
        Assert.Equal(new string?[] { null, null }, NativeLayouts.CoreKinds(same));
        Assert.Empty(NativeLayouts.CoreKinds(new byte[32])); // 長度欄為 0
        var truncated = CpuSet(0, 0, 0)[..20];
        Assert.Empty(NativeLayouts.CoreKinds(truncated));
    }

    private static byte[] InterfaceRow(string alias, byte flags, int status, ulong received, ulong sent)
    {
        var row = new byte[NativeLayouts.InterfaceRowSize];
        Encoding.Unicode.GetBytes(alias, row.AsSpan(28));
        row[1152] = flags;
        BinaryPrimitives.WriteInt32LittleEndian(row.AsSpan(1156), status);
        BinaryPrimitives.WriteUInt64LittleEndian(row.AsSpan(1208), received);
        BinaryPrimitives.WriteUInt64LittleEndian(row.AsSpan(1280), sent);
        return row;
    }

    [Fact]
    public void ParsesInterfaceRows()
    {
        byte[] rows =
        [
            .. InterfaceRow("乙太網路", 0b01, 1, 100, 200),
            .. InterfaceRow("乙太網路-篩選器", 0b11, 1, 100, 200),
            .. InterfaceRow("vEthernet", 0b00, 1, 5, 5),
            .. InterfaceRow("Wi-Fi", 0b01, 2, 0, 0),
        ];
        var list = NativeLayouts.Interfaces(rows);
        Assert.Equal(new InterfaceCounter("乙太網路", true, true, 100, 200), list[0]);
        Assert.False(list[1].IsHardware); // 篩選器介面會重複實體介面的計數
        Assert.False(list[2].IsHardware);
        Assert.False(list[3].IsUp);
    }

    [Fact]
    public void UnsupportedPlatformDumpsNulls()
    {
        var report = Dump.Create(new UnsupportedMetricsSource(), TimeSpan.Zero);
        var snapshot = report.Snapshot;
        Assert.Null(snapshot.Cpu.UsagePercent);
        Assert.Null(snapshot.Memory.UsedBytes);
        Assert.Empty(snapshot.Volumes);
        Assert.Null(snapshot.Network.DownloadBytesPerSec);
        Assert.Empty(report.TopApps);
        Assert.Contains("\"usagePercent\": null", Json.Serialize(report));
    }

    private sealed class OneProcess : IProcessSource
    {
        private ulong _cpu;
        public IReadOnlyList<RawProcess>? Processes() =>
            [new RawProcess(1, 1, "A", _cpu += 1_000_000, 5, 0)];
        public IReadOnlyList<(string Instance, double Value)>? GpuCounters() => null;
        public IReadOnlyDictionary<int, int>? TcpConnections() => new Dictionary<int, int> { [1] = 2 };
    }

    [Fact]
    public void DumpListsReadableCategories()
    {
        var report = Dump.Create(new UnsupportedMetricsSource(), TimeSpan.FromMilliseconds(20), new OneProcess());
        Assert.Equal(new[] { "cpu", "ram", "disk", "network", "battery", "thermal" },
                     report.TopApps.Select(t => t.Category));
    }
}
