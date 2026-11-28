using SysMonitor.Core;

namespace SysMonitor.Shell;

/// <summary>排行頁的捲動內容：各核心環或 GPU 摘要、前 10 名、註記。</summary>
internal sealed class RankingCanvas : ScrollCanvas
{
    private const int RingWidth = 4, ShareHeight = 3;

    private readonly ToolTip _tip = new();
    private TopCategory _category;
    private Snapshot? _snapshot;
    private TopAppsResult? _result;
    private bool _failed;
    private string _tipText = "";

    /// <summary>換類別時清掉舊資料。</summary>
    public void Begin(TopCategory category, Snapshot? snapshot)
    {
        (_category, _snapshot, _result, _failed) = (category, snapshot, null, false);
        AutoScrollPosition = Point.Empty;
        Reload();
    }

    public void Update(Snapshot? snapshot)
    {
        if (snapshot is null) return;
        _snapshot = snapshot;
        Reload();
    }

    public void Show(TopAppsResult? result, bool failed)
    {
        (_result, _failed) = (result, failed);
        Reload();
    }

    private IReadOnlyList<CoreGroup> Groups() => _category == TopCategory.Cpu && _snapshot is { } s
        ? CoreGroups.Build(s.Cpu.Cores) : [];

    private RankingPage Page(IReadOnlyList<CoreGroup> groups) => RankingLayout.Compute(
        ClientSize.Width, groups, _category == TopCategory.Gpu, _result?.Apps.Count ?? 0,
        _result?.Note is not null, DeviceDpi);

    protected override int ContentHeight() => Page(Groups()).Height;

    protected override void Draw(Graphics graphics, Fonts fonts)
    {
        var groups = Groups();
        var page = Page(groups);
        for (var i = 0; i < groups.Count; i++) DrawGroup(graphics, fonts, groups[i], page.Groups[i]);
        if (page.Summary is { } summary) DrawSummary(graphics, fonts, ToClient(summary));
        for (var i = 0; i < page.Apps.Count; i++)
            DrawApp(graphics, fonts, ToClient(page.Apps[i]), i, _result!.Apps[i]);
        if (page.Message is { } message)
        {
            var text = _result is not null ? "目前沒有活動" : _failed ? DetailRows.UnavailableText : "讀取中…";
            TextRenderer.DrawText(graphics, text, fonts.Title, ToClient(message), Theme.Muted,
                Theme.Text | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
        if (page.Note is { } note)
            TextRenderer.DrawText(graphics, _result!.Note, fonts.Detail, ToClient(note), Theme.Muted,
                TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak);
    }

    private void DrawGroup(Graphics graphics, Fonts fonts, CoreGroup group, GroupBlock block)
    {
        var title = ToClient(block.Title);
        TextRenderer.DrawText(graphics, group.Title, fonts.Detail, title, Theme.Muted,
            Theme.Text | TextFormatFlags.VerticalCenter);
        TextRenderer.DrawText(graphics, CoreGroups.Text(group.AveragePercent), fonts.Detail, title, Theme.Muted,
            Theme.Text | TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
        float width = DetailLayout.Pixels(RingWidth, DeviceDpi);
        using var back = new Pen(Theme.FromRgb(Hourglass.UnlitColor), width);
        for (var i = 0; i < group.Cores.Count; i++)
        {
            var ring = (RectangleF)ToClient(block.Rings[i]);
            ring.Inflate(-width / 2, -width / 2);
            graphics.DrawEllipse(back, ring);
            if (group.Cores[i].Percent is not { } percent) continue;
            using var front = new Pen(Theme.Accent(percent), width);
            // 從正上方順時針
            graphics.DrawArc(front, ring, -90, (float)(Math.Clamp(percent, 0, 100) * 3.6));
        }
    }

    private void DrawSummary(Graphics graphics, Fonts fonts, Rectangle area)
    {
        var text = TopAppsText.GpuSummary(_snapshot?.Gpu ?? GpuInfo.Unavailable);
        var y = area.Top + (area.Height - fonts.Title.Height - fonts.Detail.Height) / 2;
        TextRenderer.DrawText(graphics, text, fonts.Title,
            new Rectangle(area.Left, y, area.Width, fonts.Title.Height), ForeColor, Theme.Text);
        TextRenderer.DrawText(graphics, TopAppsText.GpuPerCoreNote, fonts.Detail,
            new Rectangle(area.Left, y + fonts.Title.Height, area.Width, fonts.Detail.Height), Theme.Muted,
            Theme.Text);
    }

    private void DrawApp(Graphics graphics, Fonts fonts, Rectangle area, int index, TopApp app)
    {
        int P(int logical) => DetailLayout.Pixels(logical, DeviceDpi);
        // 隔列底色，方便橫向對照名稱與數值
        if (index % 2 == 1)
        {
            using var stripe = new SolidBrush(Theme.Stripe);
            graphics.FillRectangle(stripe, area);
        }
        var line = new Rectangle(area.Left + P(6), area.Top + P(5), area.Width - P(12), fonts.Title.Height);
        TextRenderer.DrawText(graphics, (index + 1).ToString(), fonts.Detail,
            new Rectangle(line.Left, line.Top, P(18), line.Height), Theme.Muted,
            Theme.Text | TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        var value = TopAppsText.Value(app.Value, app.Unit);
        var valueWidth = TextRenderer.MeasureText(graphics, value, fonts.Title, Size.Empty,
            Theme.Text & ~TextFormatFlags.EndEllipsis).Width;
        var nameLeft = line.Left + P(26);
        TextRenderer.DrawText(graphics, value, fonts.Title,
            new Rectangle(line.Right - valueWidth, line.Top, valueWidth, line.Height), ForeColor, Theme.Text);
        TextRenderer.DrawText(graphics, app.Name, fonts.Title,
            new Rectangle(nameLeft, line.Top, Math.Max(0, line.Right - valueWidth - P(8) - nameLeft), line.Height),
            ForeColor, Theme.Text);
        var share = Math.Clamp(app.Share, 0, 1);
        Theme.FillCapsule(graphics, Theme.Accent(share * 100), nameLeft, area.Bottom - P(7),
            (float)((line.Right - nameLeft) * share), P(ShareHeight));
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var groups = Groups();
        var page = Page(groups);
        var p = ToContent(e.Location);
        var text = "";
        for (var g = 0; g < groups.Count; g++)
        {
            for (var i = 0; i < page.Groups[g].Rings.Count; i++)
            {
                var r = page.Groups[g].Rings[i];
                if (p.X >= r.Left && p.X < r.Right && p.Y >= r.Top && p.Y < r.Bottom)
                    text = CoreGroups.Label(groups[g].Cores[i].Number, groups[g].Cores[i].Percent);
            }
        }
        if (text == _tipText) return; // 重設會讓提示閃爍
        _tipText = text;
        _tip.SetToolTip(this, text);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _tip.Dispose();
        base.Dispose(disposing);
    }
}
