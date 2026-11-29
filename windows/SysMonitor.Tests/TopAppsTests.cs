using SysMonitor.Core;

namespace SysMonitor.Tests;

public class TopRankingTests
{
    private static RawProcess P(int pid, string name, long start = 1, ulong cpu = 0, ulong ram = 0, ulong io = 0) =>
        new(pid, start, name, cpu, ram, io);

    private static TopSample Sample(double seconds, RawProcess[]? processes = null,
                                    Dictionary<int, double>? gpu = null, Dictionary<int, int>? tcp = null) =>
        new(DateTimeOffset.UnixEpoch.AddSeconds(seconds), processes, gpu, tcp);

    private static TopAppsResult? Rank(TopCategory category, TopSample? previous, TopSample current) =>
        TopRanking.Rank(category, previous, current, 8, 1000);

    [Fact]
    public void MergesProcessesWithTheSameName()
    {
        var result = Rank(TopCategory.Ram, null, Sample(0, [P(1, "chrome", ram: 100), P(2, "Chrome", ram: 300)]))!;
        var app = Assert.Single(result.Apps);
        Assert.Equal(new TopApp("Chrome", 2, 400, "bytes", 0.4), app);
        Assert.Equal(("ram", false, (string?)null), (result.Category, result.IsEstimate, result.Note));
    }

    [Fact]
    public void KeepsTopTenDropsZeroAndBreaksTiesByName()
    {
        var many = Enumerable.Range(1, 12).Select(i => P(i, $"app{i}", ram: (ulong)i)).ToArray();
        var apps = Rank(TopCategory.Ram, null, Sample(0, many))!.Apps;
        Assert.Equal(10, apps.Count);
        Assert.Equal(("app12", "app3"), (apps[0].Name, apps[^1].Name));
        var tied = Rank(TopCategory.Ram, null, Sample(0, [P(1, "B", ram: 5), P(2, "A", ram: 5), P(3, "C")]))!;
        Assert.Equal(new[] { "A", "B" }, tied.Apps.Select(a => a.Name));
    }

    [Fact]
    public void CpuPercentOfWholeMachine()
    {
        // 100 奈秒為單位：1 秒內增加 2 秒的 CPU 時間、8 核
        var result = Rank(TopCategory.Cpu, Sample(0, [P(1, "A")]), Sample(1, [P(1, "A", cpu: 20_000_000)]))!;
        Assert.Equal(new TopApp("A", 1, 25, "%", 0.25), Assert.Single(result.Apps));
        Assert.Equal("占整台電腦的百分比", result.Note);
    }

    [Fact]
    public void ReusedPidIsNotCompared() =>
        Assert.Empty(Rank(TopCategory.Cpu, Sample(0, [P(1, "A", start: 1)]),
                          Sample(1, [P(1, "B", start: 2, cpu: 90_000_000)]))!.Apps);

    [Fact]
    public void DecreasingCountersCountAsZero() =>
        Assert.Empty(Rank(TopCategory.Disk, Sample(0, [P(1, "A", io: 500)]), Sample(1, [P(1, "A", io: 100)]))!.Apps);

    [Fact]
    public void DiskIsLabelledAsEstimate()
    {
        var result = Rank(TopCategory.Disk, Sample(0, [P(1, "A"), P(2, "B")]),
                          Sample(2, [P(1, "A", io: 600), P(2, "B", io: 200)]))!;
        Assert.True(result.IsEstimate);
        Assert.Equal(new double[] { 300, 100 }, result.Apps.Select(a => a.Value));
        Assert.Equal(new[] { 0.75, 0.25 }, result.Apps.Select(a => a.Share));
        Assert.Equal("B/s", result.Apps[0].Unit);
        Assert.Equal("全機磁碟讀寫，不分磁碟區；含網路與裝置讀寫", result.Note);
    }

    [Fact]
    public void GpuUsesCounterValuesAndProcessNames()
    {
        var result = Rank(TopCategory.Gpu, null,
            Sample(0, [P(1, "A")], gpu: new() { [1] = 10, [9] = 5, [7] = 0 }))!;
        Assert.False(result.IsEstimate);
        Assert.Equal(new[] { "A", "PID 9" }, result.Apps.Select(a => a.Name));
        Assert.Equal(0.1, result.Apps[0].Share, 9);
    }

    [Fact]
    public void NetworkRanksByConnectionCount()
    {
        var result = Rank(TopCategory.Network, null,
            Sample(0, [P(1, "A"), P(2, "A"), P(3, "B")], tcp: new() { [1] = 2, [2] = 1, [3] = 1 }))!;
        Assert.True(result.IsEstimate);
        Assert.Equal(new TopApp("A", 1, 3, "connections", 0.75), result.Apps[0]);
        Assert.Equal("依已建立的 TCP 連線數推估", result.Note);
    }

    [Fact]
    public void EstimateScore()
    {
        var after = Sample(1, [P(1, "A", cpu: 40_000_000, io: 50_000_000)]);
        var result = Rank(TopCategory.Battery, Sample(0, [P(1, "A")]), after)!;
        Assert.True(result.IsEstimate);
        Assert.Equal(new TopApp("A", 1, 50, "score", 0.5), Assert.Single(result.Apps));
        Assert.Equal("依 CPU 與磁碟活躍度推估", result.Note);
        Assert.True(Rank(TopCategory.Thermal, Sample(0, [P(1, "A")]), Sample(1, [P(1, "A")]))!.IsEstimate);
    }

    [Fact]
    public void EstimateScoreCapsAfterMergingProcesses()
    {
        // 三個同名行程各讀寫 100 MB/s：磁碟部分合併後最多 20 分
        var before = Sample(0, [P(1, "A"), P(2, "A"), P(3, "A")]);
        var disk = Sample(1, [P(1, "A", io: 100_000_000), P(2, "A", io: 100_000_000), P(3, "A", io: 100_000_000)]);
        Assert.Equal(20, Assert.Single(Rank(TopCategory.Battery, before, disk)!.Apps).Value, 9);
        // CPU 滿載加磁碟全速也不超過 100 分；代表行程取單一分數最高者
        var busy = Sample(1, [P(1, "A", cpu: 20_000_000, io: 100_000_000),
                              P(2, "A", cpu: 60_000_000, io: 100_000_000), P(3, "A", io: 100_000_000)]);
        var app = Assert.Single(Rank(TopCategory.Thermal, before, busy)!.Apps);
        Assert.Equal(new TopApp("A", 2, 100, "score", 1), app);
    }

    [Fact]
    public void RateCategoriesNeedAnEarlierSample()
    {
        var current = Sample(1, [P(1, "A", ram: 1)]);
        foreach (var c in new[] { TopCategory.Cpu, TopCategory.Disk, TopCategory.Battery, TopCategory.Thermal })
        {
            Assert.Null(Rank(c, null, current));
            Assert.Null(Rank(c, current, current)); // 間隔為 0
        }
        Assert.NotNull(Rank(TopCategory.Ram, null, current));
    }

    [Fact]
    public void MissingSourceGivesNull()
    {
        Assert.Null(Rank(TopCategory.Ram, null, Sample(0)));
        Assert.Null(Rank(TopCategory.Gpu, null, Sample(0, [])));
        Assert.Null(Rank(TopCategory.Network, null, Sample(0, [])));
    }
}
