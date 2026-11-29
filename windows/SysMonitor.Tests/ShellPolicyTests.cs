using SysMonitor.Core;

namespace SysMonitor.Tests;

public class ShellPolicyTests
{
    [Theory]
    [InlineData(false, false, QuitDecision.Ask)]
    [InlineData(false, true, QuitDecision.Ignore)]
    [InlineData(true, false, QuitDecision.Terminate)]
    [InlineData(true, true, QuitDecision.Terminate)]
    public void QuitDecisions(bool system, bool dialogOpen, QuitDecision expected) =>
        Assert.Equal(expected, QuitPolicy.Decide(system, dialogOpen));

    private static uint Pixel(uint[] image, int size, int x, int y) => image[y * size + x];

    [Theory]
    [InlineData(16)]
    [InlineData(20)]
    [InlineData(24)]
    [InlineData(32)]
    [InlineData(64)]
    public void DrawsLitSegmentsFromBottom(int size)
    {
        var image = TrayImage.Draw(size, 50); // 5 階
        Assert.Equal(size * size, image.Length);
        var center = Enumerable.Range(0, size).Select(y => Pixel(image, size, size / 2, y))
            .Where(p => p != 0).ToList();
        // 由上往下：未點亮在上、點亮在下；最底一列是第 0 階顏色
        Assert.Equal(0xFF000000 | Hourglass.UnlitColor, center[0]);
        Assert.Equal(0xFF000000 | Hourglass.LitColors[0], center[^1]);
        Assert.All(image, p => Assert.True(p == 0 || p >> 24 == 0xFF));
    }

    [Fact]
    public void HasNineSeparateBarsFromSizeTwenty()
    {
        const int size = 32;
        var image = TrayImage.Draw(size, 100);
        var column = Enumerable.Range(0, size).Select(y => Pixel(image, size, size / 2, y) != 0).ToList();
        Assert.Equal(9, column.Select((on, i) => on && (i == 0 || !column[i - 1])).Count(start => start));
        // 沙漏形：最底階比中間階寬
        int Width(uint colour) => Enumerable.Range(0, size)
            .Max(y => Enumerable.Range(0, size).Count(x => Pixel(image, size, x, y) == (0xFF000000 | colour)));
        Assert.Equal(size, Width(Hourglass.LitColors[0]));
        Assert.True(Width(Hourglass.LitColors[4]) < size / 2);
    }

    [Fact]
    public void UnreadableDrawsAllUnlit() =>
        Assert.All(TrayImage.Draw(32, null).Where(p => p != 0),
                   p => Assert.Equal(0xFF000000 | Hourglass.UnlitColor, p));

    [Theory]
    [InlineData(false, false, false, IconClickAction.Show)]
    [InlineData(true, true, false, IconClickAction.Show)]
    [InlineData(true, false, true, IconClickAction.Show)]
    [InlineData(true, false, false, IconClickAction.Close)]
    public void IconClick(bool exists, bool minimized, bool covered, IconClickAction expected) =>
        Assert.Equal(expected, DetailWindowPolicy.IconClick(exists, minimized, covered));

    private static ScreenWindow Window(nint handle, int x, bool topmost = false, bool visible = true) =>
        new(handle, new PixelRect(x, 0, x + 100, 100), topmost, visible);

    [Fact]
    public void OverlappingWindowAboveCovers() =>
        Assert.True(DetailWindowPolicy.IsCovered(1, [Window(2, 99), Window(1, 0)]));

    [Fact]
    public void WindowsThatHideNothingAreIgnored() =>
        Assert.False(DetailWindowPolicy.IsCovered(1,
        [
            Window(2, 100),                     // 只相鄰
            Window(3, 0, topmost: true),        // 其他層級（工作列等）
            Window(4, 0, visible: false),
            Window(1, 0),
            Window(5, 0),                       // 在下面
        ]));

    [Fact]
    public void PinnedWindowComparesWithinTopmost() =>
        Assert.True(DetailWindowPolicy.IsCovered(1, [Window(2, 0, true), Window(1, 0, true)]));

    [Fact]
    public void MissingWindowCountsAsCovered() => Assert.True(DetailWindowPolicy.IsCovered(1, []));

    private static readonly PixelRect Primary = new(0, 0, 1920, 1040);
    private static readonly PixelSize Minimum = new(380, 360);

    [Fact]
    public void InitialBoundsSitAtBottomRight()
    {
        Assert.Equal(new PixelRect(1520, 420, 1920, 1040),
                     DetailWindowPolicy.InitialBounds(Primary, new PixelSize(400, 620)));
        // 工作區比視窗小時縮到工作區內
        Assert.Equal(new PixelRect(0, 0, 300, 500),
                     DetailWindowPolicy.InitialBounds(new PixelRect(0, 0, 300, 500), new PixelSize(400, 620)));
    }

    [Fact]
    public void ReachableBoundsAreKept()
    {
        var second = new PixelRect(1920, 0, 3840, 1040);
        var saved = new PixelRect(2000, 100, 2900, 700);
        Assert.Equal(saved, DetailWindowPolicy.RestoredBounds(saved, Minimum, [Primary, second]));
    }

    [Theory]
    [InlineData(3000, 100)]   // 右側螢幕已拔除
    [InlineData(100, -500)]   // 標題列在畫面上方
    [InlineData(100, 1035)]   // 標題列只露出一點
    public void OffScreenBoundsMoveToPrimary(int x, int y)
    {
        var moved = DetailWindowPolicy.RestoredBounds(new PixelRect(x, y, x + 500, y + 600), Minimum, [Primary]);
        Assert.Equal(new PixelRect(710, 220, 1210, 820), moved);
    }

    [Fact]
    public void RestoredSizeIsClamped()
    {
        Assert.Equal(new PixelRect(100, 100, 480, 460),
                     DetailWindowPolicy.RestoredBounds(new PixelRect(100, 100, 200, 150), Minimum, [Primary]));
        Assert.Equal(new PixelRect(0, 0, 1920, 1040),
                     DetailWindowPolicy.RestoredBounds(new PixelRect(0, 0, 5000, 5000), Minimum, [Primary]));
        var saved = new PixelRect(5000, 0, 5500, 600);
        Assert.Equal(saved, DetailWindowPolicy.RestoredBounds(saved, Minimum, []));
    }

    [Fact]
    public void MinimumSizeScalesWithDpi()
    {
        Assert.Equal(new PixelSize(380, 360), DetailLayout.Scale(DetailWindowPolicy.MinimumSize, 96));
        Assert.Equal(new PixelSize(570, 540), DetailLayout.Scale(DetailWindowPolicy.MinimumSize, 144));
        Assert.Equal(new PixelSize(380, 360), DetailLayout.Scale(DetailWindowPolicy.MinimumSize, 0));
    }
}

public class EmptyWindowTests
{
    // 桌面上常有寬或高為 0 的輔助視窗，不可讓明細視窗永遠算「被蓋住」
    [Fact]
    public void EmptyWindowsAboveDoNotCover()
    {
        var target = new ScreenWindow(1, new PixelRect(0, 0, 100, 100), false, true);
        foreach (var empty in new[] { new PixelRect(10, 50, 10, 50), new PixelRect(10, 0, 90, 0) })
        {
            Assert.False(DetailWindowPolicy.IsCovered(1, [new ScreenWindow(2, empty, false, true), target]));
        }
        Assert.False(DetailWindowPolicy.IsCovered(1,
            [new ScreenWindow(2, new PixelRect(50, 10, 50, 90), false, true), target]));
    }
}

public class RestoreStateTests
{
    [Theory]
    [InlineData(false, false, true, true)]
    [InlineData(true, false, false, false)]
    [InlineData(true, true, false, true)]
    [InlineData(false, true, false, false)]
    public void MinimizingKeepsTheEarlierState(bool previous, bool minimized, bool maximized, bool expected) =>
        Assert.Equal(expected, DetailWindowPolicy.RestoreMaximized(previous, minimized, maximized));
}
