using SysMonitor.Core;

namespace SysMonitor.Tests;

public sealed class SettingsTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("sysmonitor").FullName;
    private string FilePath => Path.Combine(_folder, "sub", "settings.json");

    public void Dispose() => Directory.Delete(_folder, true);

    [Fact]
    public void DefaultsWhenMissing()
    {
        var store = new SettingsStore(FilePath);
        Assert.Equal((1d, 100d, false), (store.RefreshInterval, store.NetworkScaleMbps, store.IsPinned));
    }

    [Fact]
    public void ValuesPersist()
    {
        var store = new SettingsStore(FilePath) { RefreshInterval = 0.5, NetworkScaleMbps = 1000, IsPinned = true };
        var reopened = new SettingsStore(FilePath);
        Assert.Equal((0.5, 1000d, true), (reopened.RefreshInterval, reopened.NetworkScaleMbps, reopened.IsPinned));
        Assert.True(store.IsPinned);
    }

    [Fact]
    public void ValuesOutsideOptionsAreIgnored()
    {
        var store = new SettingsStore(FilePath) { RefreshInterval = 3, NetworkScaleMbps = -1 };
        Assert.Equal((1d, 100d), (store.RefreshInterval, store.NetworkScaleMbps));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("[1,2]")]
    [InlineData("""{"refreshInterval":"2","networkScaleMbps":7,"isPinned":"yes"}""")]
    public void CorruptSettingsFallBackToDefaults(string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, content);
        var store = new SettingsStore(FilePath);
        Assert.Equal((1d, 100d, false), (store.RefreshInterval, store.NetworkScaleMbps, store.IsPinned));
    }

    [Fact]
    public void UnwritableLocationDoesNotThrow()
    {
        var blocker = Path.Combine(_folder, "file");
        File.WriteAllText(blocker, "");
        var store = new SettingsStore(Path.Combine(blocker, "settings.json")) { RefreshInterval = 2 };
        Assert.Equal(2, store.RefreshInterval);
    }

    [Fact]
    public void ClosedDetailSamplesIconOnlyEveryTwoSeconds()
    {
        Assert.Equal((TimeSpan.FromSeconds(2), SamplingScope.IconOnly), SamplingPolicy.Plan(false, 0.5));
        Assert.Equal((TimeSpan.FromSeconds(0.5), SamplingScope.Full), SamplingPolicy.Plan(true, 0.5));
        Assert.Equal((TimeSpan.FromSeconds(1), SamplingScope.Full), SamplingPolicy.Plan(true, 99));
    }
}

public sealed class WindowBoundsTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("sysmonitor").FullName;
    private string FilePath => Path.Combine(_folder, "settings.json");
    public void Dispose() => Directory.Delete(_folder, true);

    [Fact]
    public void BoundsPersist()
    {
        Assert.Null(new SettingsStore(FilePath).WindowBounds);
        var bounds = new PixelRect(-1500, 20, -1100, 640); // 左側螢幕座標為負
        _ = new SettingsStore(FilePath) { WindowBounds = bounds };
        Assert.Equal(bounds, new SettingsStore(FilePath).WindowBounds);
    }

    [Theory]
    [InlineData("""{"windowBounds":"x"}""")]
    [InlineData("""{"windowBounds":[1,2,3]}""")]
    [InlineData("""{"windowBounds":[1,2,"3",4]}""")]
    [InlineData("""{"windowBounds":[10,10,10,400]}""")]
    [InlineData("""{"windowBounds":[0,0,2000000000,400]}""")]
    [InlineData("""{"windowBounds":[0,0,1.5,400]}""")]
    public void RejectsGarbageBounds(string content)
    {
        File.WriteAllText(FilePath, content);
        Assert.Null(new SettingsStore(FilePath).WindowBounds);
    }
}
