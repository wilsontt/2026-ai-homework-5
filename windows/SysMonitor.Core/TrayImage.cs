namespace SysMonitor.Core;

/// <summary>工作列圖示的像素繪製。</summary>
public static class TrayImage
{
    /// <summary>低於此高度放不下 9 階與間隔，改為相鄰排列。</summary>
    private const int MinimumSizeWithGaps = Hourglass.SegmentCount * 2;

    /// <returns>由上到下、0xAARRGGBB 的正方形像素；透明處為 0。</returns>
    public static uint[] Draw(int size, double? percent)
    {
        var pixels = new uint[size * size];
        var lit = Hourglass.LitCount(percent);
        // 每階占一格；格高足夠時保留 1 像素以上的間隔
        var slot = Math.Max(1, size / Hourglass.SegmentCount);
        var gap = size >= MinimumSizeWithGaps ? Math.Max(1, slot / 3) : 0;
        var height = Math.Max(1, slot - gap);
        var used = slot * Hourglass.SegmentCount - gap;
        var bottom = size - 1 - Math.Max(0, (size - used) / 2);

        for (var index = 0; index < Hourglass.SegmentCount; index++)
        {
            var width = Math.Max(2, (int)Math.Round(size * Hourglass.WidthRatios[index]));
            var left = (size - width) / 2;
            var colour = 0xFF000000 | (index < lit ? Hourglass.LitColors[index] : Hourglass.UnlitColor);
            for (var row = 0; row < height; row++)
            {
                var y = bottom - index * slot - row;
                if (y < 0) continue;
                Array.Fill(pixels, colour, y * size + left, width);
            }
        }
        return pixels;
    }
}
