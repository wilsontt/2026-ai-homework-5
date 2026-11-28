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
