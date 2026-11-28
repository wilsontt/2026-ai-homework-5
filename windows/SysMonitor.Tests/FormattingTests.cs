using SysMonitor.Core;

namespace SysMonitor.Tests;

public class FormattingTests
{
    [Fact]
    public void Formats()
    {
        Assert.Equal("16.0 GB", Formatting.Memory(17_179_869_184));
        Assert.Equal("500.0 GB", Formatting.Storage(500_000_000_000));
        Assert.Equal("2.00 TB", Formatting.Storage(2_000_000_000_000));
        Assert.Equal("512 B/s", Formatting.Speed(512));
        Assert.Equal("2 KB/s", Formatting.Speed(2048));
        Assert.Equal("1.5 MB/s", Formatting.Speed(1_572_864));
    }

    [Fact]
    public void UnitBoundaries()
    {
        Assert.Equal("0 B/s", Formatting.Speed(0));
        Assert.Equal("0 B/s", Formatting.Speed(-5));
        Assert.Equal("1 KB/s", Formatting.Speed(1023.9));
        Assert.Equal("1.0 MB/s", Formatting.Speed(1_048_575));
        Assert.Equal("1.00 TB", Formatting.Storage(999_990_000_000));
        Assert.Equal("0 MB", Formatting.Storage(0));
        Assert.Equal("10 MB", Formatting.Storage(10_000_000));
        Assert.Equal("999 MB", Formatting.Storage(999_400_000));
        Assert.Equal("1.0 GB", Formatting.Storage(999_600_000));
        Assert.Equal("500 MB", Formatting.Memory(524_288_000));
    }
}
