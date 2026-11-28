using SysMonitor.Core;

namespace SysMonitor.Shell;

/// <summary>明細列表：色條、名稱與細項、大字數值；點一列開啟排行。</summary>
internal sealed class RowPanel : ScrollCanvas
{
    private const int BarHeight = 4;

    private IReadOnlyList<DetailRow> _rows = [];

    public event Action<DetailRow>? RowClicked;

    public void Render(IReadOnlyList<DetailRow> rows)
    {
        _rows = rows;
        Reload();
    }

    protected override int ContentHeight() =>
        DetailLayout.ContentHeight(ClientSize.Width, _rows.Count, DeviceDpi);

    private DetailRow? RowAt(Point client)
    {
        var p = ToContent(client);
        return DetailLayout.RowAt(p.X, p.Y, ClientSize.Width, _rows.Count, DeviceDpi) is { } index
            && TopAppsText.CategoryFor(_rows[index].Id) is not null ? _rows[index] : null;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Cursor = RowAt(e.Location) is null ? Cursors.Default : Cursors.Hand;
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button == MouseButtons.Left && RowAt(e.Location) is { } row) RowClicked?.Invoke(row);
    }

    protected override void Draw(Graphics graphics, Fonts fonts)
    {
        if (_rows.Count == 0)
        {
            TextRenderer.DrawText(graphics, "讀取中…", fonts.Title, ClientRectangle, Theme.Muted,
                Theme.Text | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }
        var cells = DetailLayout.Compute(ClientSize.Width, _rows.Count, DeviceDpi);
        for (var i = 0; i < _rows.Count; i++)
        {
            var bounds = ToClient(cells[i].Bounds);
            if (bounds.Bottom < 0 || bounds.Top > ClientSize.Height) continue;
            DrawMeter(graphics, ToClient(cells[i].Meter), _rows[i].LitCount);
            DrawText(graphics, ToClient(cells[i].Text), _rows[i], fonts);
            DrawValue(graphics, ToClient(cells[i].Value), _rows[i], fonts);
        }
    }

    private void DrawMeter(Graphics graphics, Rectangle area, int litCount)
    {
        float height = DetailLayout.Pixels(BarHeight, DeviceDpi);
        var spacing = (area.Height - height * Hourglass.SegmentCount) / (Hourglass.SegmentCount - 1);
        for (var index = 0; index < Hourglass.SegmentCount; index++) // 0 是最下階
        {
            var width = (float)(area.Width * Hourglass.WidthRatios[index]);
            Theme.FillCapsule(graphics,
                Theme.FromRgb(index < litCount ? Hourglass.LitColors[index] : Hourglass.UnlitColor),
                area.Left + (area.Width - width) / 2,
                area.Bottom - height - index * (height + spacing), width, height);
        }
    }

    private void DrawText(Graphics graphics, Rectangle area, DetailRow row, Fonts fonts)
    {
        var total = fonts.Title.Height + row.Details.Count * fonts.Detail.Height;
        var y = area.Top + (area.Height - total) / 2;
        TextRenderer.DrawText(graphics, row.Title, fonts.Title,
            new Rectangle(area.Left, y, area.Width, fonts.Title.Height), ForeColor, Theme.Text);
        if (row.IsEstimate) DrawEstimate(graphics, area, y, row.Title, fonts);
        y += fonts.Title.Height;
        foreach (var detail in row.Details)
        {
            TextRenderer.DrawText(graphics, detail, fonts.Detail,
                new Rectangle(area.Left, y, area.Width, fonts.Detail.Height), Theme.Muted, Theme.Text);
            y += fonts.Detail.Height;
        }
    }

    /// <summary>標題後方的「推估」標籤。</summary>
    private void DrawEstimate(Graphics graphics, Rectangle area, int y, string title, Fonts fonts)
    {
        var left = area.Left + TextRenderer.MeasureText(graphics, title, fonts.Title, Size.Empty,
                                                        Theme.Text & ~TextFormatFlags.EndEllipsis).Width
                   + DetailLayout.Pixels(4, DeviceDpi);
        if (left >= area.Right) return;
        TextRenderer.DrawText(graphics, "推估", fonts.Detail,
            new Rectangle(left, y, area.Right - left, fonts.Title.Height), Theme.Muted,
            Theme.Text | TextFormatFlags.VerticalCenter);
    }

    private static void DrawValue(Graphics graphics, Rectangle area, DetailRow row, Fonts fonts)
    {
        var colour = row.AccentIndex is { } index ? Theme.FromRgb(Hourglass.LitColors[index]) : Theme.Muted;
        var font = row.AccentIndex is null ? fonts.Unreadable : fonts.Value;
        // 量原始寬度時不可帶刪節號旗標
        var measured = TextRenderer.MeasureText(graphics, row.Value, font, Size.Empty,
                                                Theme.Text & ~TextFormatFlags.EndEllipsis).Width;
        var scale = DetailLayout.ValueScale(measured, area.Width);
        using var smaller = scale < 1
            ? new Font(font.FontFamily, (float)(font.Size * scale), font.Style, GraphicsUnit.Pixel) : null;
        TextRenderer.DrawText(graphics, row.Value, smaller ?? font, area, colour,
            Theme.Text | TextFormatFlags.VerticalCenter);
    }
}
