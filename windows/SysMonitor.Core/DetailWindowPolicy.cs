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
    private const int BaseDpi = 96;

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

    /// <summary>小於最小尺寸時回傳應放大成的大小，否則 null。</summary>
    public static PixelSize? Enlarged(PixelSize current, int dpi)
    {
        if (dpi <= 0) dpi = BaseDpi;
        var width = Math.Max(current.Width, MinimumSize.Width * dpi / BaseDpi);
        var height = Math.Max(current.Height, MinimumSize.Height * dpi / BaseDpi);
        return width == current.Width && height == current.Height ? null : new PixelSize(width, height);
    }
}
