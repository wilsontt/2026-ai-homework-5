using System.Text.RegularExpressions;
using SysMonitor.Core;
using SysMonitor.Web;

namespace SysMonitor.Tests;

/// <summary>樣式表的固定寬度必須放得下最長的一列，否則右側數字會被切掉。</summary>
public class LayoutTests
{
    /// <summary>視窗外框比網頁多出的寬度：左右隱形邊框與直向捲軸。</summary>
    private const int FrameAndScrollbar = 16 + 17;
    /// <summary>22px 粗體下最長數值（如「125.4 MB/s」）所需寬度。</summary>
    private const int WidestValue = 125;

    private static string Styles()
    {
        using var stream = typeof(DetailServer).Assembly.GetManifestResourceStream("wwwroot/styles.css")!;
        return new StreamReader(stream).ReadToEnd();
    }

    private static int Pixels(string pattern)
    {
        var match = Regex.Match(Styles(), pattern, RegexOptions.Singleline);
        Assert.True(match.Success, pattern);
        return int.Parse(match.Groups[1].Value);
    }

    private static int RowWidth() =>
        2 * Pixels(@"\.row \{[^}]*padding: 0 (\d+)px")
        + Pixels(@"\.meter \{[^}]*width: (\d+)px")
        + 2 * Pixels(@"\.row \{[^}]*gap: (\d+)px")
        + Pixels(@"\.text \{ width: (\d+)px")
        + WidestValue;

    [Fact]
    public void EachColumnFitsTheWidestRow() =>
        Assert.True(Pixels(@"minmax\(min\((\d+)px") >= RowWidth(), $"欄寬需至少 {RowWidth()}px");

    [Fact]
    public void MinimumWindowFitsOneColumn() =>
        Assert.True(DetailWindowPolicy.MinimumSize.Width - FrameAndScrollbar >= Pixels(@"minmax\(min\((\d+)px"));
}
