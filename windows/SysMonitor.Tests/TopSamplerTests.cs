using SysMonitor.Core;

namespace SysMonitor.Tests;

public class TopSamplerTests
{
    private sealed class FakeSource : IProcessSource
    {
        public int ProcessCalls, GpuCalls, TcpCalls;
        private ulong _cpu;

        public IReadOnlyList<RawProcess>? Processes()
        {
            ProcessCalls++;
            _cpu += 10_000_000;
            return [new RawProcess(1, 1, "A", _cpu, 10, 0)];
        }
        public IReadOnlyList<(string Instance, double Value)>? GpuCounters()
        {
            GpuCalls++;
            return [("pid_1_luid_0_phys_0_eng_0_engtype_3D", 12)];
        }
        public IReadOnlyDictionary<int, int>? TcpConnections() { TcpCalls++; return null; }
    }

    private sealed class Clock { public DateTimeOffset Time = DateTimeOffset.UnixEpoch.AddDays(1); }

    private static (TopSampler, FakeSource, Clock) Make()
    {
        var source = new FakeSource();
        var clock = new Clock();
        return (new TopSampler(source, () => clock.Time), source, clock);
    }

    [Fact]
    public void ReadsOnlyNeededSources()
    {
        var (sampler, source, _) = Make();
        sampler.Sample(TopCategory.Cpu);
        Assert.Equal((1, 0, 0), (source.ProcessCalls, source.GpuCalls, source.TcpCalls));
        Assert.Equal(12, sampler.Sample(TopCategory.Gpu)!.Apps[0].Value);
        Assert.Equal((2, 1, 0), (source.ProcessCalls, source.GpuCalls, source.TcpCalls));
        Assert.Null(sampler.Sample(TopCategory.Network));
        Assert.Equal((3, 1, 1), (source.ProcessCalls, source.GpuCalls, source.TcpCalls));
    }

    [Fact]
    public void SecondSampleGivesRanking()
    {
        var (sampler, _, clock) = Make();
        Assert.Null(sampler.Sample(TopCategory.Cpu));
        clock.Time = clock.Time.AddSeconds(1);
        Assert.Equal("A", sampler.Sample(TopCategory.Cpu)!.Apps[0].Name);
    }

    [Fact]
    public void ChangingCategoryDropsPreviousSample()
    {
        var (sampler, _, clock) = Make();
        sampler.Sample(TopCategory.Cpu);
        clock.Time = clock.Time.AddSeconds(1);
        Assert.Null(sampler.Sample(TopCategory.Disk));
    }

    [Fact]
    public void WarmingUpUntilThereIsAUsablePreviousSample()
    {
        var (sampler, _, clock) = Make();
        sampler.Sample(TopCategory.Cpu);
        Assert.True(sampler.IsWarmingUp);
        clock.Time = clock.Time.AddSeconds(1);
        sampler.Sample(TopCategory.Cpu);
        Assert.False(sampler.IsWarmingUp);
        // 最小化或睡眠太久後還原：重新暖機，不算讀取失敗
        clock.Time = clock.Time.AddSeconds(30);
        Assert.Null(sampler.Sample(TopCategory.Cpu));
        Assert.True(sampler.IsWarmingUp);
        sampler.Sample(TopCategory.Disk);
        Assert.True(sampler.IsWarmingUp);
    }

    [Fact]
    public void SecondFailedReadIsNotWarmingUp()
    {
        var (sampler, _, clock) = Make();
        sampler.Sample(TopCategory.Network);
        clock.Time = clock.Time.AddSeconds(1);
        Assert.Null(sampler.Sample(TopCategory.Network)); // 假來源讀不到 TCP 表
        Assert.False(sampler.IsWarmingUp);
    }

    [Theory]
    [InlineData(16)]
    [InlineData(-1)]
    public void StalePreviousSampleIsDropped(double seconds)
    {
        var (sampler, _, clock) = Make();
        sampler.Sample(TopCategory.Cpu);
        clock.Time = clock.Time.AddSeconds(seconds);
        Assert.Null(sampler.Sample(TopCategory.Cpu));
    }
}

public class RankingScheduleTests
{
    private static readonly TopAppsResult Result = new("cpu", false, null, []);

    [Fact]
    public void KeepsTheScreenOnlyWhileWarmingUpWithoutAResult()
    {
        Assert.False(RankingSchedule.ShouldPublish(null, warmingUp: true));
        Assert.True(RankingSchedule.ShouldPublish(null, warmingUp: false));
        Assert.True(RankingSchedule.ShouldPublish(Result, warmingUp: true));
        Assert.True(RankingSchedule.ShouldPublish(Result, warmingUp: false));
    }

    [Theory]
    [InlineData(false, false, 3000)]
    [InlineData(false, true, 1000)]
    [InlineData(true, false, 250)]
    [InlineData(true, true, 250)]
    public void DelayIsShortWhilePausedSoRestoreIsNoticed(bool paused, bool warmingUp, int milliseconds) =>
        Assert.Equal(TimeSpan.FromMilliseconds(milliseconds), RankingSchedule.Delay(paused, warmingUp));
}
