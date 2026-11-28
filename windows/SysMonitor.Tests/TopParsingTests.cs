using System.Buffers.Binary;
using System.Text;
using SysMonitor.Core;

namespace SysMonitor.Tests;

public class TopParsingTests
{
    private const ulong Address = 0x1000_0000;
    private const int EntrySize = 400;

    /// <summary>仿 SYSTEM_PROCESS_INFORMATION：每筆固定 400 位元組，名稱放在該筆尾端。</summary>
    private static byte[] Processes(params (int Pid, string Name, ulong User, ulong Kernel, ulong Private,
                                            ulong Read, ulong Write)[] items)
    {
        var buffer = new byte[items.Length * EntrySize];
        for (var i = 0; i < items.Length; i++)
        {
            var e = buffer.AsSpan(i * EntrySize, EntrySize);
            var item = items[i];
            BinaryPrimitives.WriteUInt32LittleEndian(e, i == items.Length - 1 ? 0u : EntrySize);
            BinaryPrimitives.WriteUInt64LittleEndian(e[8..], item.Private);
            BinaryPrimitives.WriteInt64LittleEndian(e[32..], 777);
            BinaryPrimitives.WriteUInt64LittleEndian(e[40..], item.User);
            BinaryPrimitives.WriteUInt64LittleEndian(e[48..], item.Kernel);
            var bytes = Encoding.Unicode.GetBytes(item.Name);
            BinaryPrimitives.WriteUInt16LittleEndian(e[56..], (ushort)bytes.Length);
            BinaryPrimitives.WriteUInt64LittleEndian(e[64..], Address + (ulong)(i * EntrySize + 256));
            bytes.CopyTo(e[256..]);
            BinaryPrimitives.WriteInt64LittleEndian(e[80..], item.Pid);
            BinaryPrimitives.WriteUInt64LittleEndian(e[232..], item.Read);
            BinaryPrimitives.WriteUInt64LittleEndian(e[240..], item.Write);
        }
        return buffer;
    }

    [Fact]
    public void ParsesProcessBuffer()
    {
        var list = TopParsing.Processes(
            Processes((4, "System", 1, 2, 3, 4, 5), (900, "記事本.EXE", 10, 20, 30, 40, 50)), Address);
        Assert.Equal(new[]
        {
            new RawProcess(4, 777, "System", 3, 3, 9),
            new RawProcess(900, 777, "記事本", 30, 30, 90),
        }, list);
    }

    [Fact]
    public void IdleProcessIsExcluded() =>
        Assert.Single(TopParsing.Processes(Processes((0, "", 9, 9, 9, 9, 9), (8, "a.exe", 0, 0, 0, 0, 0)), Address));

    [Fact]
    public void TruncatedProcessBufferStopsSafely()
    {
        var buffer = Processes((4, "a", 0, 0, 0, 0, 0), (8, "b", 0, 0, 0, 0, 0));
        Assert.Single(TopParsing.Processes(buffer.AsSpan(0, EntrySize + 100), Address));
        Assert.Empty(TopParsing.Processes(buffer.AsSpan(0, 100), Address));
        // 位移指回自己或過小時停止，不可無限迴圈
        BinaryPrimitives.WriteUInt32LittleEndian(buffer, 8);
        Assert.Single(TopParsing.Processes(buffer, Address));
        // 名稱指標落在緩衝區外時改用 PID
        BinaryPrimitives.WriteUInt64LittleEndian(buffer.AsSpan(64), 5);
        Assert.Equal("PID 4", TopParsing.Processes(buffer, Address)[0].Name);
    }

    private static (string, double) Engine(int pid, int engine, string type, double value) =>
        ($"pid_{pid}_luid_0x00000000_0x0000D34B_phys_0_eng_{engine}_engtype_{type}", value);

    [Fact]
    public void GpuTakesBusiestEngineTypePerProcess()
    {
        var usage = TopParsing.GpuUsage(
            [Engine(4, 0, "3D", 10), Engine(4, 1, "3D", 20), Engine(4, 2, "Copy", 5), Engine(8, 0, "3D", 1)]);
        Assert.Equal(30, usage[4]);
        Assert.Equal(1, usage[8]);
    }

    [Fact]
    public void GpuOverallSumsEachEngineAcrossProcesses()
    {
        var items = new[] { Engine(4, 0, "3D", 10), Engine(8, 0, "3D", 25), Engine(8, 1, "Copy", 30) };
        Assert.Equal(35, TopParsing.GpuOverall(items));
    }

    [Fact]
    public void GpuOverallIsClamped() =>
        Assert.Equal(100, TopParsing.GpuOverall([Engine(4, 0, "3D", 80), Engine(8, 0, "3D", 90)]));

    [Fact]
    public void BadGpuInstanceIsIgnored()
    {
        (string, double)[] items =
            [("garbage", 5), ("pid_x_luid", 5), Engine(4, 0, "3D", double.NaN), Engine(4, 0, "3D", -1)];
        Assert.Empty(TopParsing.GpuUsage(items));
        Assert.Null(TopParsing.GpuOverall(items));
    }

    private static byte[] Table(int rowSize, params Action<byte[]>[] rows)
    {
        var table = new byte[4 + rows.Length * rowSize];
        BinaryPrimitives.WriteUInt32LittleEndian(table, (uint)rows.Length);
        for (var i = 0; i < rows.Length; i++)
        {
            var row = new byte[rowSize];
            rows[i](row);
            row.CopyTo(table, 4 + i * rowSize);
        }
        return table;
    }

    private static Action<byte[]> V4(uint state, byte first, int pid) => row =>
    {
        BinaryPrimitives.WriteUInt32LittleEndian(row, state);
        row[12] = first;
        BinaryPrimitives.WriteInt32LittleEndian(row.AsSpan(20), pid);
    };

    private static Action<byte[]> V6(uint state, byte[] remote, int pid) => row =>
    {
        remote.CopyTo(row, 24);
        BinaryPrimitives.WriteUInt32LittleEndian(row.AsSpan(48), state);
        BinaryPrimitives.WriteInt32LittleEndian(row.AsSpan(52), pid);
    };

    [Fact]
    public void TcpCountsEstablishedNonLoopbackOnly()
    {
        var v4 = Table(24, V4(5, 10, 1), V4(2, 10, 2), V4(5, 127, 3), V4(5, 192, 1));
        Assert.Equal(new[] { 1, 1 }, TopParsing.TcpOwners(v4, ipv6: false));
        byte[] remote = new byte[16], loopback = new byte[16], mapped = new byte[16];
        remote[0] = 0x24;
        loopback[15] = 1;
        (mapped[10], mapped[11], mapped[12], mapped[15]) = (0xFF, 0xFF, 127, 1);
        var v6 = Table(56, V6(5, remote, 7), V6(5, loopback, 8), V6(5, mapped, 9), V6(8, remote, 10));
        Assert.Equal(new[] { 7 }, TopParsing.TcpOwners(v6, ipv6: true));
        // 筆數欄大於實際資料時不越界
        Assert.Single(TopParsing.TcpOwners(v4.AsSpan(0, 4 + 24), ipv6: false));
        Assert.Empty(TopParsing.TcpOwners(new byte[2], ipv6: false));
    }
}
