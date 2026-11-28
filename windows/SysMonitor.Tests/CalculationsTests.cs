using SysMonitor.Core;

namespace SysMonitor.Tests;

public class CalculationsTests
{
    // Kernel 時間含 Idle
    private static CpuTimes Times(ulong idle, ulong kernel, ulong user) => new(idle, kernel, user);

    [Fact]
    public void CpuUsageSumsAllCores()
    {
        var usage = Calculations.CpuUsage(
            [Times(0, 0, 0), Times(0, 0, 0)],
            [Times(50, 70, 30), Times(100, 100, 0)]);
        Assert.NotNull(usage);
        Assert.Equal(25, usage.Value.Usage);
        Assert.Equal(15, usage.Value.User);
        Assert.Equal(10, usage.Value.System);
    }

    [Fact]
    public void CpuUsageNeedsComparableSamples()
    {
        Assert.Null(Calculations.CpuUsage([Times(0, 0, 0)], [Times(1, 1, 1), Times(1, 1, 1)]));
        Assert.Null(Calculations.CpuUsage([Times(5, 5, 5)], [Times(5, 5, 5)]));
        Assert.Null(Calculations.CpuUsage([], []));
    }

    [Fact]
    public void MergesProcessorGroups()
    {
        // 兩個 64 核處理器群組攤平後的 128 筆
        var before = Enumerable.Repeat(Times(0, 0, 0), 128).ToList();
        var after = Enumerable.Range(0, 128).Select(i => i < 64 ? Times(0, 0, 100) : Times(100, 100, 0)).ToList();
        Assert.Equal(50, Calculations.CpuUsage(before, after)!.Value.Usage);
        var cores = Calculations.CoreUsages(before, after);
        Assert.Equal(128, cores.Count);
        Assert.Equal(100, cores[0]);
        Assert.Equal(0, cores[127]);
    }

    [Fact]
    public void ResetCountersAreUnreadableNotHuge()
    {
        var before = new[] { Times(100, 100, 100), Times(0, 0, 0) };
        var after = new[] { Times(10, 10, 10), Times(0, 0, 50) };
        Assert.Equal(new double?[] { null, 100 }, Calculations.CoreUsages(before, after));
        Assert.Equal(100, Calculations.CpuUsage(before, after)!.Value.Usage);
    }

    [Fact]
    public void MemoryUsage()
    {
        var info = Calculations.Memory(new MemoryStatus(100, 25));
        Assert.Equal(75, info.UsagePercent);
        Assert.Equal(75ul, info.UsedBytes);
        Assert.Null(Calculations.Memory(new MemoryStatus(0, 0)).UsedBytes);
        Assert.Equal(0ul, Calculations.Memory(new MemoryStatus(10, 20)).UsedBytes);
    }

    private static InterfaceCounter Nic(string name, ulong received, ulong sent, bool hardware = true,
                                        bool up = true) => new(name, hardware, up, received, sent);

    [Fact]
    public void SumsOnlyHardwareInterfaces()
    {
        var before = new[] { Nic("A", 0, 0), Nic("B", 0, 0), Nic("vEthernet", 0, 0, hardware: false),
                             Nic("down", 0, 0, up: false) };
        var after = new[] { Nic("A", 100, 10), Nic("B", 300, 20), Nic("vEthernet", 9000, 9000, hardware: false),
                            Nic("down", 9000, 9000, up: false) };
        var rate = Calculations.NetworkRate(before, after, 2)!.Value;
        Assert.Equal(200, rate.Down);
        Assert.Equal(15, rate.Up);
        Assert.Equal("B", rate.InterfaceName);
    }

    [Fact]
    public void NetworkWithoutBaselineIsUnknown()
    {
        Assert.Null(Calculations.NetworkRate([Nic("A", 1, 1)], [Nic("B", 9, 9)], 1));
        Assert.Null(Calculations.NetworkRate([], [Nic("A", 1, 1)], 1));
        Assert.Null(Calculations.NetworkRate([Nic("A", 1, 1)], [Nic("A", 2, 2)], 0));
        var reset = Calculations.NetworkRate([Nic("A", 900, 900)], [Nic("A", 10, 10)], 1)!.Value;
        Assert.Equal((0d, 0d), (reset.Down, reset.Up));
    }

    [Fact]
    public void BandwidthPercent()
    {
        Assert.Equal(25, Calculations.BandwidthPercent(3_125_000, 100));
        Assert.Equal(100, Calculations.BandwidthPercent(99_000_000, 100));
        Assert.Equal(0, Calculations.BandwidthPercent(5, 0));
    }

    private static RawVolume Volume(string root, VolumeKind kind = VolumeKind.Fixed, bool ready = true,
                                    long? total = 100, long? free = 40, string name = "Data",
                                    bool system = false) => new(name, root, kind, ready, total, free, system);

    [Fact]
    public void SkipsNetworkOpticalAndNotReadyVolumes()
    {
        Assert.Null(Calculations.Volume(Volume(@"Z:\", VolumeKind.Network)));
        Assert.Null(Calculations.Volume(Volume(@"D:\", VolumeKind.Optical)));
        Assert.Null(Calculations.Volume(Volume(@"E:\", VolumeKind.Removable, ready: false)));
        Assert.Null(Calculations.Volume(Volume(@"F:\", total: 0)));
        Assert.Null(Calculations.Volume(Volume(@"G:\", free: null)));
        Assert.Null(Calculations.Volume(Volume(@"H:\", free: -1)));
        Assert.NotNull(Calculations.Volume(Volume(@"I:\", VolumeKind.Removable)));
    }

    [Fact]
    public void VolumeValuesAndFallbackName()
    {
        var info = Calculations.Volume(Volume(@"C:\", name: " "))!;
        Assert.Equal("C:", info.Name);
        Assert.Equal(60, info.UsagePercent);
        Assert.Equal(60ul, info.UsedBytes);
        Assert.Equal(0ul, Calculations.Volume(Volume(@"C:\", free: 500))!.UsedBytes);
    }
}
