using SysMonitor.Core;

namespace SysMonitor.Tests;

public class CoreGroupsTests
{
    private static CoreInfo Core(double? percent, string? kind) => new(percent, kind);

    [Fact]
    public void GroupsByKindPerformanceFirst()
    {
        var groups = CoreGroups.Build([Core(10, "efficiency"), Core(null, "performance"), Core(40, "performance"),
                                       Core(30, "efficiency")]);
        Assert.Equal(new[] { "效能核心（P）", "節能核心（E）" }, groups.Select(g => g.Title));
        Assert.Equal(new double?[] { 40, 20 }, groups.Select(g => g.AveragePercent));
        Assert.Equal(new[] { 2, 3 }, groups[0].Cores.Select(c => c.Number));
        Assert.Equal(new[] { 1, 4 }, groups[1].Cores.Select(c => c.Number));
    }

    [Fact]
    public void UnknownKindGivesSingleGroup()
    {
        var group = Assert.Single(CoreGroups.Build([Core(10, "performance"), Core(30, null)]));
        Assert.Equal(("核心", (double?)20), (group.Title, group.AveragePercent));
        Assert.Empty(CoreGroups.Build([]));
        Assert.Null(Assert.Single(CoreGroups.Build([Core(null, null)])).AveragePercent);
    }

    [Fact]
    public void Labels()
    {
        Assert.Equal("核心 3：42%", CoreGroups.Label(3, 41.6));
        Assert.Equal("核心 1：無法讀取", CoreGroups.Label(1, null));
    }
}

public class RankingLayoutTests
{
    private static IReadOnlyList<CoreGroup> Cores(int count) =>
        CoreGroups.Build(Enumerable.Range(0, count)
            .Select(i => new CoreInfo(1, i < 4 ? "efficiency" : "performance")).ToList());

    private static List<PixelRect> Blocks(RankingPage page) =>
    [
        .. page.Groups.SelectMany(g => g.Rings.Prepend(g.Title)),
        .. page.Summary is { } s ? new[] { s } : [],
        .. page.Apps,
        .. page.Message is { } m ? new[] { m } : [],
        .. page.Note is { } n ? new[] { n } : [],
    ];

    [Theory]
    [InlineData(347, 16, 96)]
    [InlineData(520, 16, 144)]
    [InlineData(347, 128, 96)]
    public void BlocksDoNotOverlapAndStayInside(int width, int cores, int dpi)
    {
        var page = RankingLayout.Compute(width, Cores(cores), true, 10, true, dpi);
        var blocks = Blocks(page);
        Assert.Equal(cores, page.Groups.Sum(g => g.Rings.Count));
        Assert.Equal(10, page.Apps.Count);
        Assert.All(blocks, b =>
        {
            Assert.True(b.Left >= 0 && b.Right <= width && b.Top >= 0 && b.Bottom <= page.Height, b.ToString());
        });
        for (var i = 0; i < blocks.Count; i++)
            for (var j = i + 1; j < blocks.Count; j++)
                Assert.False(blocks[i].Overlaps(blocks[j]), $"{blocks[i]} / {blocks[j]}");
    }

    [Fact]
    public void RingsWrapWithinWidth()
    {
        var page = RankingLayout.Compute(200, Cores(16), false, 0, false, 96);
        var rings = page.Groups[0].Rings; // 12 個效能核心
        Assert.True(rings.Select(r => r.Top).Distinct().Count() > 1);
        Assert.All(rings, r => Assert.Equal((28, 28), (r.Right - r.Left, r.Bottom - r.Top)));
    }

    [Fact]
    public void EmptyListShowsMessageAndNarrowWidthIsSafe()
    {
        var page = RankingLayout.Compute(300, [], false, 0, false, 96);
        Assert.NotNull(page.Message);
        Assert.Empty(page.Apps);
        Assert.Null(page.Summary);
        Assert.Null(RankingLayout.Compute(300, [], false, 3, false, 96).Message);
        Assert.NotEmpty(RankingLayout.Compute(0, Cores(4), false, 1, false, 0).Apps);
    }
}

public class RowHitTests
{
    [Theory]
    [InlineData(10, 0, 0)]
    [InlineData(10, 75, 0)]
    [InlineData(10, 76, 1)]
    [InlineData(10, 380, null)]
    [InlineData(-1, 10, null)]
    [InlineData(400, 10, null)]
    public void RowAtSingleColumn(int x, int y, int? expected) =>
        Assert.Equal(expected, DetailLayout.RowAt(x, y, 400, 5, 96));

    [Fact]
    public void RowAtSecondColumnAndEmptyCell()
    {
        Assert.Equal(1, DetailLayout.RowAt(500, 10, 900, 3, 96));
        Assert.Null(DetailLayout.RowAt(500, 80, 900, 3, 96)); // 第二列右側沒有項目
    }
}
