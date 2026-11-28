using System.Drawing.Drawing2D;
using SysMonitor.Core;

namespace SysMonitor.Shell;

/// <summary>自繪的明細列表：色條、名稱與細項、大字數值；放不下時垂直捲動。</summary>
internal sealed class RowPanel : ScrollableControl
{
    private const TextFormatFlags TextFlags =
        TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine
        | TextFormatFlags.EndEllipsis;
    private const int BarHeight = 4;
    private static readonly Color Muted = Color.FromArgb(0x9B, 0x9B, 0x99);

    private IReadOnlyList<DetailRow> _rows = [];
    private Fonts? _fonts;

    public RowPanel()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint
                 | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        AutoScroll = true;
    }

    public void Render(IReadOnlyList<DetailRow> rows)
    {
        _rows = rows;
        UpdateScrollSize();
        Invalidate();
    }

    private void UpdateScrollSize()
    {
        var size = new Size(0, DetailLayout.ContentHeight(ClientSize.Width, _rows.Count, DeviceDpi));
        // 只在改變時設定，避免版面重算互相觸發
        if (AutoScrollMinSize != size) AutoScrollMinSize = size;
    }

    protected override void OnClientSizeChanged(EventArgs e)
    {
        base.OnClientSizeChanged(e);
        UpdateScrollSize();
    }

    protected override void OnScroll(ScrollEventArgs se)
    {
        base.OnScroll(se);
        Invalidate();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        Invalidate();
    }

    // 取得焦點後滑鼠滾輪才有作用（Server 2016 的預設行為）
    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        if (FindForm()?.ContainsFocus == true) Focus();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        if (_fonts?.Dpi != DeviceDpi)
        {
            _fonts?.Dispose();
            _fonts = new Fonts(DeviceDpi);
        }
        if (_rows.Count == 0)
        {
            TextRenderer.DrawText(e.Graphics, "讀取中…", _fonts.Title, ClientRectangle, Muted,
                TextFlags | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var offset = AutoScrollPosition.Y;
        var cells = DetailLayout.Compute(ClientSize.Width, _rows.Count, DeviceDpi);
        for (var i = 0; i < _rows.Count; i++)
        {
            var cell = cells[i];
            if (cell.Bounds.Bottom + offset < 0 || cell.Bounds.Top + offset > ClientSize.Height) continue;
            DrawMeter(e.Graphics, Rectangle(cell.Meter, offset), _rows[i].LitCount);
            DrawText(e.Graphics, Rectangle(cell.Text, offset), _rows[i], _fonts);
            DrawValue(e.Graphics, Rectangle(cell.Value, offset), _rows[i], _fonts);
        }
    }

    private static Rectangle Rectangle(PixelRect r, int offset) =>
        System.Drawing.Rectangle.FromLTRB(r.Left, r.Top + offset, r.Right, r.Bottom + offset);

    private static Color FromRgb(uint rgb) => Color.FromArgb(unchecked((int)(0xFF000000 | rgb)));

    private void DrawMeter(Graphics graphics, Rectangle area, int litCount)
    {
        float height = DetailLayout.Pixels(BarHeight, DeviceDpi);
        var spacing = (area.Height - height * Hourglass.SegmentCount) / (Hourglass.SegmentCount - 1);
        for (var index = 0; index < Hourglass.SegmentCount; index++) // 0 是最下階
        {
            var width = (float)(area.Width * Hourglass.WidthRatios[index]);
            var x = area.Left + (area.Width - width) / 2;
            var y = area.Bottom - height - index * (height + spacing);
            using var brush = new SolidBrush(
                FromRgb(index < litCount ? Hourglass.LitColors[index] : Hourglass.UnlitColor));
            using var path = new GraphicsPath();
            path.AddArc(x, y, height, height, 90, 180);
            path.AddArc(x + width - height, y, height, height, 270, 180);
            path.CloseFigure();
            graphics.FillPath(brush, path);
        }
    }

    private void DrawText(Graphics graphics, Rectangle area, DetailRow row, Fonts fonts)
    {
        var total = fonts.Title.Height + row.Details.Count * fonts.Detail.Height;
        var y = area.Top + (area.Height - total) / 2;
        TextRenderer.DrawText(graphics, row.Title, fonts.Title,
            new Rectangle(area.Left, y, area.Width, fonts.Title.Height), ForeColor, TextFlags);
        y += fonts.Title.Height;
        foreach (var detail in row.Details)
        {
            TextRenderer.DrawText(graphics, detail, fonts.Detail,
                new Rectangle(area.Left, y, area.Width, fonts.Detail.Height), Muted, TextFlags);
            y += fonts.Detail.Height;
        }
    }

    private static void DrawValue(Graphics graphics, Rectangle area, DetailRow row, Fonts fonts)
    {
        var colour = row.AccentIndex is { } index ? FromRgb(Hourglass.LitColors[index]) : Muted;
        var font = row.AccentIndex is null ? fonts.Unreadable : fonts.Value;
        // 量原始寬度時不可帶刪節號旗標
        var measured = TextRenderer.MeasureText(graphics, row.Value, font, Size.Empty,
                                                TextFlags & ~TextFormatFlags.EndEllipsis).Width;
        var scale = DetailLayout.ValueScale(measured, area.Width);
        using var smaller = scale < 1
            ? new Font(font.FontFamily, (float)(font.Size * scale), font.Style, GraphicsUnit.Pixel) : null;
        TextRenderer.DrawText(graphics, row.Value, smaller ?? font, area, colour,
            TextFlags | TextFormatFlags.VerticalCenter);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _fonts?.Dispose();
        base.Dispose(disposing);
    }

    /// <summary>以像素指定字級，換到不同顯示比例的螢幕時重建。</summary>
    private sealed class Fonts(int dpi) : IDisposable
    {
        private const string Family = "Microsoft JhengHei UI";

        public int Dpi { get; } = dpi;
        public Font Title { get; } = Create(13, FontStyle.Bold, dpi);
        public Font Detail { get; } = Create(11, FontStyle.Regular, dpi);
        public Font Value { get; } = Create(22, FontStyle.Bold, dpi);
        public Font Unreadable { get; } = Create(14, FontStyle.Bold, dpi);

        private static Font Create(int pixels, FontStyle style, int dpi) =>
            new(Family, DetailLayout.Pixels(pixels, dpi), style, GraphicsUnit.Pixel);

        public void Dispose()
        {
            Title.Dispose();
            Detail.Dispose();
            Value.Dispose();
            Unreadable.Dispose();
        }
    }
}
