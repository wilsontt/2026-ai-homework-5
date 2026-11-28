using System.Text.Json;
using SysMonitor.Core;

namespace SysMonitor.Tests;

public class HourglassTests
{
    private static string SharedVectors()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "spec", "hourglass.json")))
            directory = directory.Parent;
        Assert.NotNull(directory);
        return Path.Combine(directory.FullName, "spec", "hourglass.json");
    }

    [Fact]
    public void LitCountMatchesSharedVectors()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(SharedVectors()));
        var cases = document.RootElement.GetProperty("cases").EnumerateArray().ToList();
        Assert.NotEmpty(cases);
        foreach (var item in cases)
        {
            var percent = item.GetProperty("percent");
            double? value = percent.ValueKind == JsonValueKind.Null ? null : percent.GetDouble();
            Assert.Equal(item.GetProperty("lit").GetInt32(), Hourglass.LitCount(value));
        }
    }

    [Fact]
    public void NonFiniteIsUnlit()
    {
        foreach (var value in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
        {
            Assert.Equal(0, Hourglass.LitCount(value));
            Assert.Null(Hourglass.AccentIndex(value));
        }
    }

    [Fact]
    public void ZeroKeepsLowestColourAndUnreadableHasNone()
    {
        Assert.Equal(0, Hourglass.AccentIndex(0));
        Assert.Equal(8, Hourglass.AccentIndex(100));
        Assert.Null(Hourglass.AccentIndex(null));
    }
}
