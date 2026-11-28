using SysMonitor.Core;

namespace SysMonitor.Tests;

public sealed class SamplingServiceTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("sysmonitor").FullName;
    public void Dispose() => Directory.Delete(_folder, true);

    private (SamplingService, SettingsStore) Make()
    {
        var settings = new SettingsStore(Path.Combine(_folder, "s.json"));
        var time = DateTimeOffset.UnixEpoch.AddDays(1);
        var sampler = new Sampler(new UnsupportedMetricsSource(), () => time);
        return (new SamplingService(sampler, settings), settings);
    }

    [Fact]
    public void ClosedDetailPublishesIconDataOnly()
    {
        var (service, _) = Make();
        Snapshot? published = null;
        service.Updated += s => published = s;
        Assert.Equal(TimeSpan.FromSeconds(2), service.Tick());
        Assert.NotNull(published);
        Assert.Empty(service.Rows());
    }

    [Fact]
    public void OpeningTakesAQuickSecondSampleThenUsesUserInterval()
    {
        var (service, settings) = Make();
        settings.RefreshInterval = 5;
        service.DetailOpen = true;
        Assert.Equal(TimeSpan.FromSeconds(0.5), service.Tick());
        Assert.NotEmpty(service.Rows());
        Assert.Equal(TimeSpan.FromSeconds(5), service.Tick());
    }

    [Fact]
    public void ClosingClearsRows()
    {
        var (service, _) = Make();
        service.DetailOpen = true;
        service.Tick();
        service.DetailOpen = false;
        Assert.Empty(service.Rows());
        service.DetailOpen = true;
        Assert.Empty(service.Rows()); // 重新開啟時不顯示舊資料
    }
}

public class SamplingLoopTests
{
    private sealed class ThrowingSource : IMetricsSource
    {
        public int Calls;
        public IReadOnlyList<CpuTimes>? CpuTimes() => ++Calls == 1 ? throw new InvalidOperationException() : null;
        public IReadOnlyList<string?> CoreKinds() => [];
        public MemoryStatus? Memory() => null;
        public IReadOnlyList<InterfaceCounter>? Interfaces() => null;
        public IReadOnlyList<RawVolume> Volumes() => [];
        public double? GpuUsage() => null;
        public string? GpuName() => null;
        public PowerStatus? PowerStatus() => null;
        public IReadOnlyList<BatteryCapacity> Batteries() => [];
        public Guid? PowerScheme() => null;
        public IReadOnlyList<double>? ThermalZonesKelvin() => null;
    }

    [Fact]
    public async Task LoopSurvivesAFailedSample()
    {
        var folder = Directory.CreateTempSubdirectory("sysmonitor").FullName;
        var service = new SamplingService(new Sampler(new ThrowingSource(), () => DateTimeOffset.UtcNow),
                                          new SettingsStore(Path.Combine(folder, "s.json")));
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var published = new TaskCompletionSource();
        service.Updated += _ => published.TrySetResult();
        var loop = service.RunAsync(cancellation.Token);
        service.Wake();
        await published.Task.WaitAsync(cancellation.Token);
        await cancellation.CancelAsync();
        await loop;
        Directory.Delete(folder, true);
    }
}

public class LatestDetailTests
{
    [Fact]
    public void DetailSnapshotFollowsOpenState()
    {
        var folder = Directory.CreateTempSubdirectory("sysmonitor").FullName;
        var service = new SamplingService(new Sampler(new UnsupportedMetricsSource(), () => DateTimeOffset.UtcNow),
                                          new SettingsStore(Path.Combine(folder, "s.json")));
        service.Tick();
        Assert.Null(service.Detail);
        service.DetailOpen = true;
        service.Tick();
        Assert.NotNull(service.Detail);
        service.DetailOpen = false;
        Assert.Null(service.Detail);
        Directory.Delete(folder, true);
    }
}
