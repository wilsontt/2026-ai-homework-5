using SysMonitor.Core;

namespace SysMonitor.Tests;

public class SamplerTests
{
    private sealed class FakeSource : IMetricsSource
    {
        public List<CpuTimes>? Ticks = [new(0, 0, 0)];
        public MemoryStatus? Status = new(100, 50);
        public List<InterfaceCounter>? Counters = [new("A", true, true, 0, 0)];
        public List<RawVolume> RawVolumes =
            [Volume(@"D:\"), Volume(@"C:\", system: true), Volume(@"E:\")];
        public List<string?> Kinds = ["performance"];
        public int MemoryCalls, NetworkCalls, VolumeCalls, KindCalls, GpuCalls;
        public double? Gpu;
        public double? GpuUsage() { GpuCalls++; return Gpu; }
        public int NameCalls, SensorCalls;
        public string? Name;
        public PowerStatus? Power;
        public List<double>? Zones;
        public string? GpuName() { NameCalls++; return Name; }
        public PowerStatus? PowerStatus() { SensorCalls++; return Power; }
        public IReadOnlyList<BatteryCapacity> Batteries() { SensorCalls++; return []; }
        public Guid? PowerScheme() { SensorCalls++; return null; }
        public IReadOnlyList<double>? ThermalZonesKelvin() { SensorCalls++; return Zones; }

        public static RawVolume Volume(string root, bool system = false) =>
            new(root, root, VolumeKind.Fixed, true, 100, 40, system);

        public IReadOnlyList<CpuTimes>? CpuTimes() => Ticks;
        public IReadOnlyList<string?> CoreKinds() { KindCalls++; return Kinds; }
        public MemoryStatus? Memory() { MemoryCalls++; return Status; }
        public IReadOnlyList<InterfaceCounter>? Interfaces() { NetworkCalls++; return Counters; }
        public IReadOnlyList<RawVolume> Volumes() { VolumeCalls++; return RawVolumes; }

        public void Advance()
        {
            Ticks = Ticks!.Select(t => new CpuTimes(t.Idle + 50, t.Kernel + 70, t.User + 30)).ToList();
            Counters = Counters!.Select(c => c with { Received = c.Received + 1000, Sent = c.Sent + 500 }).ToList();
        }
    }

    private sealed class Clock { public DateTimeOffset Time = DateTimeOffset.UnixEpoch.AddDays(1);
                                 public void Add(double seconds) => Time = Time.AddSeconds(seconds); }

    private static (Sampler, FakeSource, Clock) Make()
    {
        var source = new FakeSource();
        var clock = new Clock();
        return (new Sampler(source, () => clock.Time), source, clock);
    }

    private static Snapshot Full(Sampler sampler, double scale = 100) => sampler.Sample(SamplingScope.Full, scale);

    [Fact]
    public void FirstSampleHasNoRates()
    {
        var (sampler, _, _) = Make();
        var s = Full(sampler);
        Assert.Null(s.Cpu.UsagePercent);
        Assert.Null(s.Network.DownloadBytesPerSec);
        Assert.Null(s.Network.UsagePercent);
        Assert.Equal(50ul, s.Memory.UsedBytes);
        Assert.Equal(new[] { @"C:\", @"D:\", @"E:\" }, s.Volumes.Select(v => v.MountPath));
        Assert.Equal(new CoreInfo(null, "performance"), Assert.Single(s.Cpu.Cores));
    }

    [Fact]
    public void IconOnlyScopeSkipsSensors()
    {
        var (sampler, source, _) = Make();
        var s = sampler.Sample(SamplingScope.IconOnly, 100);
        Assert.Equal(0, source.SensorCalls + source.NameCalls);
        Assert.Equal(BatteryInfo.Unavailable, s.Battery);
        Assert.Equal(ThermalInfo.Unavailable, s.Thermal);
    }

    [Fact]
    public void SensorsAreCachedForFiveSeconds()
    {
        var (sampler, source, clock) = Make();
        source.Name = "Card";
        source.Power = new(true, 80, true, false);
        source.Zones = [318.15];
        var first = Full(sampler);
        Assert.Equal("Card", first.Gpu.Name);
        Assert.Equal(80, first.Battery.ChargePercent);
        Assert.Equal(45, first.Thermal.CpuCelsius!.Value, 6);
        var calls = source.SensorCalls;
        clock.Add(4);
        Full(sampler);
        Assert.Equal(calls, source.SensorCalls);
        clock.Add(1);
        Full(sampler);
        Assert.Equal(calls * 2, source.SensorCalls);
        Assert.Equal(1, source.NameCalls);
    }

    [Fact]
    public void SecondSampleHasRates()
    {
        var (sampler, source, clock) = Make();
        Full(sampler);
        source.Advance();
        clock.Add(1);
        var s = Full(sampler);
        Assert.Equal(50, s.Cpu.UsagePercent);
        Assert.Equal(30, s.Cpu.UserPercent);
        Assert.Equal(20, s.Cpu.SystemPercent);
        Assert.Equal(50, Assert.Single(s.Cpu.Cores).UsagePercent);
        Assert.Equal(1000, s.Network.DownloadBytesPerSec);
        Assert.Equal(500, s.Network.UploadBytesPerSec);
        Assert.Equal("A", s.Network.InterfaceName);
        Assert.Equal(1500.0 / 12_500_000 * 100, s.Network.UsagePercent!.Value, 9);
        Assert.Equal(1, source.KindCalls);
    }

    [Fact]
    public void ShortIntervalReusesRates()
    {
        var (sampler, source, clock) = Make();
        Full(sampler);
        source.Advance();
        clock.Add(1);
        Full(sampler);
        clock.Add(0.1);
        var s = Full(sampler, 1000);
        Assert.Equal(50, s.Cpu.UsagePercent);
        Assert.Equal(1000, s.Network.DownloadBytesPerSec);
        Assert.Equal(1500.0 / 125_000_000 * 100, s.Network.UsagePercent!.Value, 9);
    }

    [Fact]
    public void StaleNetworkSampleIsDiscarded()
    {
        var (sampler, source, clock) = Make();
        Full(sampler);
        source.Advance();
        clock.Add(11);
        Assert.Null(Full(sampler).Network.DownloadBytesPerSec);
    }

    [Fact]
    public void IconOnlySkipsOtherSources()
    {
        var (sampler, source, _) = Make();
        var s = sampler.Sample(SamplingScope.IconOnly, 100);
        Assert.Equal(0, source.MemoryCalls + source.NetworkCalls + source.VolumeCalls + source.KindCalls);
        Assert.Empty(s.Volumes);
        Assert.Empty(s.Cpu.Cores);
        Assert.Null(s.Memory.UsedBytes);
    }

    [Fact]
    public void VolumesCachedForFiveSecondsAndClockRollbackRefreshes()
    {
        var (sampler, source, clock) = Make();
        Full(sampler);
        clock.Add(4.9);
        Full(sampler);
        Assert.Equal(1, source.VolumeCalls);
        clock.Add(0.1);
        Full(sampler);
        Assert.Equal(2, source.VolumeCalls);
        clock.Add(-600);
        Full(sampler);
        Assert.Equal(3, source.VolumeCalls);
    }

    [Fact]
    public void FailedSourcesYieldNull()
    {
        var (sampler, source, clock) = Make();
        Full(sampler);
        (source.Ticks, source.Status, source.Counters) = (null, null, null);
        clock.Add(1);
        var s = Full(sampler);
        Assert.Null(s.Cpu.UsagePercent);
        Assert.All(s.Cpu.Cores, c => Assert.Null(c.UsagePercent));
        Assert.Equal(Environment.ProcessorCount, s.Cpu.Cores.Count);
        Assert.Null(s.Memory.UsedBytes);
        Assert.Equal(100ul, s.Memory.TotalBytes); // 總量沿用最後讀到的值
        Assert.Null(s.Network.InterfaceName);
        Assert.Equal(GpuInfo.Unavailable, s.Gpu);
        Assert.Equal(BatteryInfo.Unavailable, s.Battery);
    }

    [Fact]
    public void SamplerReportsGpuUsage()
    {
        var (sampler, source, clock) = Make();
        source.Gpu = 12;
        Assert.Equal(new GpuInfo(null, 12), Full(sampler).Gpu);
        Assert.Equal("12%", DetailRows.Build(Full(sampler)).Single(r => r.Id == "gpu").Value);
        Assert.Equal(1, source.GpuCalls); // 間隔過短沿用上次值
        sampler.Sample(SamplingScope.IconOnly, 100);
        Assert.Equal(1, source.GpuCalls);
    }

    [Fact]
    public void MissingGpuCounterStaysUnreadable()
    {
        var (sampler, _, _) = Make();
        Assert.Equal(GpuInfo.Unavailable, Full(sampler).Gpu);
    }

    [Fact]
    public void GpuReadingAcrossALongGapIsDiscarded()
    {
        var (sampler, source, clock) = Make();
        source.Gpu = 12;
        Full(sampler);
        clock.Add(60); // 這次讀到的是整段關閉期間的平均
        Assert.Null(Full(sampler).Gpu.UsagePercent);
        clock.Add(1);
        Assert.Equal(12, Full(sampler).Gpu.UsagePercent);
    }
}
