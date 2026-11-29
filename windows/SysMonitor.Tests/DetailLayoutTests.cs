using SysMonitor.Core;

namespace SysMonitor.Tests;

public class DetailLayoutTests
{
    private static int Columns(int width) =>
        DetailLayout.Compute(width, 8, 96).Select(c => c.Bounds.Left).Distinct().Count();

    [Theory]
    [InlineData(-1, 1)]
    [InlineData(0, 1)]
    [InlineData(339, 1)]
    [InlineData(879, 1)]
    [InlineData(880, 2)]
    [InlineData(1319, 2)]
    [InlineData(1320, 3)]
    public void ColumnCountFollowsWidth(int width, int expected) => Assert.Equal(expected, Columns(width));

    [Theory]
    [InlineData(347, 96)]
    [InlineData(700, 96)]
    [InlineData(1500, 144)]
    public void CellsDoNotOverlapAndStayInside(int width, int dpi)
    {
        var cells = DetailLayout.Compute(width, 9, dpi);
        Assert.Equal(9, cells.Count);
        var height = DetailLayout.ContentHeight(width, 9, dpi);
        foreach (var cell in cells)
        {
            Assert.InRange(cell.Bounds.Left, 0, width);
            Assert.InRange(cell.Bounds.Right, 0, width);
            Assert.InRange(cell.Bounds.Bottom, 0, height);
            Assert.True(cell.Meter.Right < cell.Text.Left);
            Assert.True(cell.Text.Right < cell.Value.Left);
            Assert.True(cell.Value.Right <= cell.Bounds.Right);
        }
        Assert.DoesNotContain(cells.SelectMany((a, i) => cells.Skip(i + 1).Select(b => a.Bounds.Overlaps(b.Bounds))),
                              overlap => overlap);
    }

    [Fact]
    public void ValueGetsAtLeast125AtOneColumn()
    {
        // 最小視窗扣掉邊框與捲軸約剩 347
        var cell = DetailLayout.Compute(347, 1, 96)[0];
        Assert.True(cell.Value.Right - cell.Value.Left >= 125);
        Assert.Equal(40, cell.Meter.Right - cell.Meter.Left);
        Assert.Equal(54, cell.Meter.Bottom - cell.Meter.Top);
    }

    [Theory]
    [InlineData(300, 96, 120)]
    [InlineData(340, 96, 120)]
    [InlineData(364, 96, 144)]
    [InlineData(440, 96, 220)]
    [InlineData(679, 96, 220)]
    [InlineData(680, 96, 220)]
    [InlineData(880, 96, 220)]
    [InlineData(1366, 96, 220)]
    [InlineData(546, 144, 216)]
    [InlineData(1320, 144, 330)]
    public void DetailTextWidensWithTheColumn(int width, int dpi, int expected)
    {
        var cell = DetailLayout.Compute(width, 8, dpi)[0];
        Assert.Equal(expected, cell.Text.Right - cell.Text.Left);
        if (width >= DetailLayout.Pixels(340, dpi))
            Assert.True(cell.Value.Right - cell.Value.Left >= DetailLayout.Pixels(132, dpi));
    }

    [Fact]
    public void ScalesWithDpi()
    {
        var normal = DetailLayout.Compute(400, 2, 96);
        var large = DetailLayout.Compute(600, 2, 144);
        static PixelRect Times(PixelRect r) => new(r.Left * 3 / 2, r.Top * 3 / 2, r.Right * 3 / 2, r.Bottom * 3 / 2);
        Assert.Equal(Times(normal[1].Meter), large[1].Meter);
        Assert.Equal(Times(normal[1].Value), large[1].Value);
    }

    [Fact]
    public void ContentHeightCoversAllRows()
    {
        Assert.Equal(76 * 12, DetailLayout.ContentHeight(400, 12, 96));
        Assert.Equal(76 * 4, DetailLayout.ContentHeight(1320, 12, 96));
        Assert.Equal(76 * 5, DetailLayout.ContentHeight(1320, 13, 96));
        Assert.Equal(0, DetailLayout.ContentHeight(400, 0, 96));
        Assert.Empty(DetailLayout.Compute(400, 0, 96));
    }

    [Theory]
    [InlineData(100, 125, 1.0)]
    [InlineData(125, 100, 0.8)]
    [InlineData(500, 100, 0.7)]
    [InlineData(0, 100, 1.0)]
    [InlineData(100, 0, 0.7)]
    public void ValueFontShrinksNotBelowSeventyPercent(int text, int available, double expected) =>
        Assert.Equal(expected, DetailLayout.ValueScale(text, available), 3);
}
