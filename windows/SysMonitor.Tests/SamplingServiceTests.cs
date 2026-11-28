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
