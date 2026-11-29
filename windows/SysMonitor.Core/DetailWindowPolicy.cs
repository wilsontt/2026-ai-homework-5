namespace SysMonitor.Core;

public enum IconClickAction { Show, Close }

public record struct PixelSize(int Width, int Height);

public record struct PixelRect(int Left, int Top, int Right, int Bottom)
{
    private readonly bool IsEmpty => Right <= Left || Bottom <= Top;

    public readonly bool Overlaps(PixelRect other) =>
        !IsEmpty && !other.IsEmpty && Left < other.Right && other.Left < Right && Top < other.Bottom && other.Top < Bottom;
}

public record ScreenWindow(nint Handle, PixelRect Bounds, bool IsTopmost, bool IsVisible);

public static class DetailWindowPolicy
{
    /// <summary>96 DPI 下視窗外框的最小尺寸；寬度含邊框與捲軸後仍放得下完整一欄。</summary>
    public static readonly PixelSize MinimumSize = new(380, 360);
    /// <summary>96 DPI 下第一次開啟的大小。</summary>
    public static readonly PixelSize DefaultSize = new(400, 620);
    private const int TitleBarHeight = 30;
    /// <summary>標題列至少露出這麼多，使用者才拖得到。</summary>
    private static readonly PixelSize Reachable = new(80, 14);

    /// <summary>看得完整的視窗，點圖示就關閉；未開啟、最小化或被蓋住則叫到前面。</summary>
    public static IconClickAction IconClick(bool exists, bool minimized, bool covered) =>
        exists && !minimized && !covered ? IconClickAction.Close : IconClickAction.Show;

    /// <summary>同一層級是否有其他視窗壓在上面；清單裡找不到該視窗也算被蓋住。</summary>
    /// <param name="frontToBack">目前的視窗，最上層在前。</param>
    public static bool IsCovered(nint handle, IReadOnlyList<ScreenWindow> frontToBack)
    {
        var index = 0;
        while (index < frontToBack.Count && frontToBack[index].Handle != handle) index++;
        if (index == frontToBack.Count) return true;
        var target = frontToBack[index];
        return frontToBack.Take(index).Any(other =>
            other.IsVisible && other.IsTopmost == target.IsTopmost && other.Bounds.Overlaps(target.Bounds));
    }

    /// <summary>最小化後叫回時是否應還原成最大化：最小化期間沿用先前狀態。</summary>
    public static bool RestoreMaximized(bool previous, bool minimized, bool maximized) =>
        minimized ? previous : maximized;

    /// <summary>第一次開啟：工作區右下角（靠近通知區域）。</summary>
    public static PixelRect InitialBounds(PixelRect workArea, PixelSize size)
    {
        var width = Math.Min(size.Width, workArea.Right - workArea.Left);
        var height = Math.Min(size.Height, workArea.Bottom - workArea.Top);
        return new PixelRect(workArea.Right - width, workArea.Bottom - height, workArea.Right, workArea.Bottom);
    }

    /// <summary>修正儲存的位置：大小夾在最小值與工作區之間；拖不到標題列時移到主螢幕中央。</summary>
    /// <param name="workAreas">各螢幕工作區，第一個是主螢幕。</param>
    public static PixelRect RestoredBounds(PixelRect saved, PixelSize minimum, IReadOnlyList<PixelRect> workAreas)
    {
        if (workAreas.Count == 0) return saved;
        var home = workAreas.Cast<PixelRect?>().FirstOrDefault(area =>
            Math.Min(saved.Right, area!.Value.Right) - Math.Max(saved.Left, area.Value.Left) >= Reachable.Width
            && Math.Min(saved.Top + TitleBarHeight, area.Value.Bottom) - Math.Max(saved.Top, area.Value.Top)
               >= Reachable.Height
            && saved.Top >= area.Value.Top - Reachable.Height);
        var target = home ?? workAreas[0];
        var width = Math.Max(minimum.Width, Math.Min(saved.Right - saved.Left, target.Right - target.Left));
        var height = Math.Max(minimum.Height, Math.Min(saved.Bottom - saved.Top, target.Bottom - target.Top));
        var left = home is null ? (target.Left + target.Right - width) / 2 : saved.Left;
        var top = home is null ? (target.Top + target.Bottom - height) / 2 : saved.Top;
        return new PixelRect(left, top, left + width, top + height);
    }
}
