namespace SysMonitor.Core;

public record GroupBlock(PixelRect Title, IReadOnlyList<PixelRect> Rings);

/// <summary>排行頁捲動內容各區塊的位置；Message 是清單為空時的提示。</summary>
public record RankingPage(IReadOnlyList<GroupBlock> Groups, PixelRect? Summary, IReadOnlyList<PixelRect> Apps,
                          PixelRect? Message, PixelRect? Note, int Height);

public static class RankingLayout
{
    private const int Padding = 12, Gap = 8, RingSize = 28, TitleHeight = 18;
    private const int SummaryHeight = 44, RowHeight = 36, NoteHeight = 36;

    public static RankingPage Compute(int clientWidth, IReadOnlyList<CoreGroup> groups, bool hasSummary,
                                      int appCount, bool hasNote, int dpi)
    {
        int P(int logical) => DetailLayout.Pixels(logical, dpi);
        var left = Math.Min(P(Padding), Math.Max(0, clientWidth) / 2);
        var right = Math.Max(left, clientWidth - left);
        var y = P(Gap);

        PixelRect Block(int height)
        {
            var block = new PixelRect(left, y, right, y + P(height));
            y = block.Bottom;
            return block;
        }

        var blocks = new List<GroupBlock>();
        var step = P(RingSize) + P(Gap);
        var perLine = Math.Max(1, (right - left + P(Gap)) / step);
        foreach (var group in groups)
        {
            var title = Block(TitleHeight);
            var ringTop = y + P(Gap) / 2;
            var rings = group.Cores.Select((_, i) =>
            {
                var x = left + i % perLine * step;
                var top = ringTop + i / perLine * step;
                return new PixelRect(x, top, x + P(RingSize), top + P(RingSize));
            }).ToList();
            if (rings.Count > 0) y = rings[^1].Bottom;
            y += P(Gap);
            blocks.Add(new GroupBlock(title, rings));
        }
        PixelRect? summary = hasSummary ? Block(SummaryHeight) : null;
        y += P(Gap) / 2;
        var apps = Enumerable.Range(0, Math.Max(0, appCount)).Select(_ => Block(RowHeight)).ToList();
        PixelRect? message = appCount > 0 ? null : Block(RowHeight);
        PixelRect? note = hasNote ? Block(NoteHeight) : null;
        return new RankingPage(blocks, summary, apps, message, note, y + P(Gap));
    }
}
