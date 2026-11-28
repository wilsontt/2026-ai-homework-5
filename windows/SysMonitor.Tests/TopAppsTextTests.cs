using SysMonitor.Core;

namespace SysMonitor.Tests;

public class TopAppsTextTests
{
    [Fact]
    public void Titles() => Assert.Equal(
        ["CPU 前 10 名", "GPU 前 10 名", "RAM 前 10 名", "磁碟讀寫前 10 名", "網路前 10 名", "耗電前 10 名", "發熱前 10 名"],
        Enum.GetValues<TopCategory>().Select(TopAppsText.Title));

    [Fact]
    public void CategoryFromRowId()
    {
        Assert.Equal(TopCategory.Cpu, TopAppsText.CategoryFor("cpu"));
        Assert.Equal(TopCategory.Disk, TopAppsText.CategoryFor(@"volume:C:\"));
        Assert.Equal(TopCategory.Thermal, TopAppsText.CategoryFor("thermal"));
        Assert.Null(TopAppsText.CategoryFor("nothing"));
        Assert.Null(TopAppsText.CategoryFor("1"));
    }

    [Theory]
    [InlineData(12.34, "%", "12.3%")]
    [InlineData(1_073_741_824, "bytes", "1.0 GB")]
    [InlineData(2048, "B/s", "2 KB/s")]
    [InlineData(3, "connections", "3 條連線")]
    [InlineData(42.4, "score", "42 分")]
    [InlineData(-1, "bytes", "0 MB")]
    [InlineData(double.NaN, "%", "無法讀取")]
    [InlineData(double.PositiveInfinity, "bytes", "無法讀取")]
    public void Values(double value, string unit, string expected) =>
        Assert.Equal(expected, TopAppsText.Value(value, unit));

    [Fact]
    public void WindowTitleAndGpuSummary()
    {
        Assert.Equal("系統資源監控", TopAppsText.WindowTitle(null));
        Assert.Equal("系統資源監控 · Data", TopAppsText.WindowTitle("Data"));
        Assert.Equal("整體 12% · 40 核心", TopAppsText.GpuSummary(new GpuInfo(null, 12.4, 40)));
        Assert.Equal("整體 無法讀取", TopAppsText.GpuSummary(GpuInfo.Unavailable));
        Assert.Equal("系統不提供 GPU 逐核使用量", TopAppsText.GpuPerCoreNote);
    }
}
