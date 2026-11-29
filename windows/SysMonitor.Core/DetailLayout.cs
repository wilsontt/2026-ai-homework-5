namespace SysMonitor.Core;

/// <summary>一列在內容座標中的各區塊。</summary>
public record RowCell(PixelRect Bounds, PixelRect Meter, PixelRect Text, PixelRect Value);

/// <summary>明細列表的版面；尺寸以 96 DPI 定義，依實際 DPI 放大。</summary>
public static class DetailLayout
{
    public const int ColumnWidth = 340, RowHeight = 76;
    private const int Padding = 14, Gap = 10, MeterWidth = 40, MeterHeight = 54, TextWidth = 120;
    /// <summary>欄比基本欄寬寬時，多出的空間先給細項文字，最寬到此值。</summary>
    private const int MaximumTextWidth = 220;
    /// <summary>每欄至少這麼寬才多切一欄，多欄時文字欄不會比單欄拉寬後更窄。</summary>
    private const int ColumnSplitWidth = ColumnWidth + MaximumTextWidth - TextWidth;
    private const int BaseDpi = 96;
    private const double MinimumValueScale = 0.7;

    public static int Pixels(int logical, int dpi) => logical * (dpi > 0 ? dpi : BaseDpi) / BaseDpi;

    public static PixelSize Scale(PixelSize size, int dpi) => new(Pixels(size.Width, dpi), Pixels(size.Height, dpi));

    private static int Columns(int clientWidth, int dpi) =>
        Math.Max(1, clientWidth / Pixels(ColumnSplitWidth, dpi));

    public static IReadOnlyList<RowCell> Compute(int clientWidth, int rowCount, int dpi)
    {
        var columns = Columns(clientWidth, dpi);
        var width = Math.Max(0, clientWidth) / columns;
        int P(int logical) => Pixels(logical, dpi);
        var textWidth = P(TextWidth) + Math.Clamp(width - P(ColumnWidth), 0, P(MaximumTextWidth) - P(TextWidth));
        return Enumerable.Range(0, Math.Max(0, rowCount)).Select(i =>
        {
            var left = i % columns * width;
            var top = i / columns * P(RowHeight);
            var meterLeft = left + P(Padding);
            var meterTop = top + (P(RowHeight) - P(MeterHeight)) / 2;
            var textLeft = meterLeft + P(MeterWidth) + P(Gap);
            var valueLeft = textLeft + textWidth + P(Gap);
            var right = left + width;
            var bottom = top + P(RowHeight);
            return new RowCell(
                new PixelRect(left, top, right, bottom),
                new PixelRect(meterLeft, meterTop, meterLeft + P(MeterWidth), meterTop + P(MeterHeight)),
                new PixelRect(textLeft, top, textLeft + textWidth, bottom),
                new PixelRect(valueLeft, top, Math.Max(valueLeft, right - P(Padding)), bottom));
        }).ToList();
    }

    /// <summary>內容座標上的那一列；沒有項目的位置為 null。</summary>
    public static int? RowAt(int x, int y, int clientWidth, int rowCount, int dpi)
    {
        var cells = Compute(clientWidth, rowCount, dpi);
        for (var i = 0; i < cells.Count; i++)
        {
            var b = cells[i].Bounds;
            if (x >= b.Left && x < b.Right && y >= b.Top && y < b.Bottom) return i;
        }
        return null;
    }

    public static int ContentHeight(int clientWidth, int rowCount, int dpi)
    {
        var columns = Columns(clientWidth, dpi);
        return (Math.Max(0, rowCount) + columns - 1) / columns * Pixels(RowHeight, dpi);
    }

    /// <summary>數值放不下時字級要縮小的比例，最小 0.7。</summary>
    public static double ValueScale(int textWidth, int availableWidth) =>
        textWidth <= 0 ? 1 : Math.Clamp((double)availableWidth / textWidth, MinimumValueScale, 1);
}
