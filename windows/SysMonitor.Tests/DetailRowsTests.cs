using SysMonitor.Core;

namespace SysMonitor.Tests;

public class DetailRowsTests
{
    private static Snapshot Make(bool available, double scale = 100)
    {
        VolumeInfo Volume(string name, string path) =>
            new(name, path, 60, 600_000_000_000, 400_000_000_000, 1_000_000_000_000);
        return new Snapshot(
            DateTimeOffset.UnixEpoch,
            new CpuInfo(available ? 53.4 : null, available ? 40 : null, available ? 13.4 : null, 8, []),
            GpuInfo.Unavailable,
            new MemoryInfo(available ? 50 : null, available ? 8_589_934_592ul : null,
                           available ? 17_179_869_184ul : 0),
            [Volume("Windows", @"C:\"), Volume("USB", @"E:\")],
            new NetworkInfo(available ? "乙太網路" : null, available ? 2048 : null, available ? 1024 : null,
                            available ? 1 : null, scale),
            BatteryInfo.Unavailable, ThermalInfo.Unavailable);
    }

    private static DetailRow Row(Snapshot s, string id) => DetailRows.Build(s).Single(r => r.Id == id);

    [Fact]
    public void RowsFollowSpecOrder() =>
        Assert.Equal(new[] { "cpu", "gpu", "ram", @"volume:C:\", @"volume:E:\", "network", "battery", "thermal" },
                     DetailRows.Build(Make(true)).Select(r => r.Id));

    [Fact]
    public void ReadableRows()
    {
        var s = Make(true);
        Assert.Equal("53%", Row(s, "cpu").Value);
        Assert.Equal(new[] { "User 40.0%", "System 13.4%", "8 核心" }, Row(s, "cpu").Details);
        Assert.Equal(5, Row(s, "cpu").LitCount);
        Assert.Equal(4, Row(s, "cpu").AccentIndex);
        Assert.Equal(new[] { "已用 8.0 GB", "總量 16.0 GB" }, Row(s, "ram").Details);
        Assert.Equal(new[] { "已用 600.0 GB", "可用 400.0 GB", "總量 1.00 TB" }, Row(s, @"volume:C:\").Details);
        Assert.Equal("3 KB/s", Row(s, "network").Value);
        Assert.Equal(new[] { "↓ 2 KB/s", "↑ 1 KB/s", "乙太網路 · 基準 100 Mbps" }, Row(s, "network").Details);
        Assert.EndsWith("基準 1 Gbps", Row(Make(true, 1000), "network").Details[2]);
    }

    [Fact]
    public void UnreadableRowsSayUnreadable()
    {
        var s = Make(false);
        foreach (var id in new[] { "cpu", "gpu", "ram", "network", "battery", "thermal" })
        {
            Assert.Equal("無法讀取", Row(s, id).Value);
            Assert.Equal(0, Row(s, id).LitCount);
            Assert.Null(Row(s, id).AccentIndex);
        }
        Assert.Equal(new[] { "無法讀取" }, Row(s, "gpu").Details);
        Assert.Equal(new[] { "無法讀取", "總量 無法讀取" }, Row(s, "ram").Details);
        Assert.Empty(Row(s, "battery").Details);
    }

    [Fact]
    public void NoBatteryShowsNoBatteryText()
    {
        var s = Make(false) with { Battery = new BatteryInfo(false, null, null, null, null, null) };
        Assert.Equal("此裝置無電池", Row(s, "battery").Value);
        Assert.Empty(Row(s, "battery").Details);
    }

    [Fact]
    public void BatteryRowMatchesMacRules()
    {
        var s = Make(true) with { Battery = new BatteryInfo(true, 80, 85, 7, "automatic", "acCharging") };
        var row = Row(s, "battery");
        Assert.Equal("80%", row.Value);
        Assert.Equal(Hourglass.LitCount(20), row.LitCount);
        Assert.Equal(new[] { "健康度 85%", "循環 7 次", "平衡 · 充電中" }, row.Details);
        var unknown = Row(s with { Battery = new BatteryInfo(true, null, null, null, null, null) }, "battery");
        Assert.Equal("無法讀取", unknown.Value);
        Assert.Equal(new[] { "健康度 無法讀取", "循環 無法讀取", "模式無法讀取 · 供電無法讀取" }, unknown.Details);
    }

    [Fact]
    public void ThermalRowIsEstimate()
    {
        var s = Make(true) with { Thermal = new ThermalInfo(65, null, null, null, null) };
        var row = Row(s, "thermal");
        Assert.True(row.IsEstimate);
        Assert.Equal("65°C", row.Value);
        Assert.Equal(Hourglass.LitCount(50), row.LitCount);
        Assert.Equal(new[] { "系統熱區 65°C", "GPU -- · 硬碟 --", "風扇 無法讀取" }, row.Details);
    }

    [Fact]
    public void ServerWithoutSensorsShowsUnreadable()
    {
        var s = Make(true) with
        {
            Battery = new BatteryInfo(false, null, null, null, null, null),
            Thermal = Sensors.Thermal(null),
        };
        var row = Row(s, "thermal");
        Assert.False(row.IsEstimate);
        Assert.Equal("無法讀取", row.Value);
        Assert.Equal(new[] { "系統熱區 無法讀取", "GPU -- · 硬碟 --", "風扇 無法讀取" }, row.Details);
    }
}
