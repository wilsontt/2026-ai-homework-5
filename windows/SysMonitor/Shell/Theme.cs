using System.Drawing.Drawing2D;
using SysMonitor.Core;

namespace SysMonitor.Shell;

/// <summary>自繪控制項共用的顏色、文字旗標與字型。</summary>
internal static class Theme
{
    public const TextFormatFlags Text =
        TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine
        | TextFormatFlags.EndEllipsis;
    public static readonly Color Muted = Color.FromArgb(0x9B, 0x9B, 0x99);
    public static readonly Color Stripe = Color.FromArgb(0x3A, 0x3A, 0x38);

    public static Color FromRgb(uint rgb) => Color.FromArgb(unchecked((int)(0xFF000000 | rgb)));

    /// <summary>依百分比取色階顏色；讀不到為灰色。</summary>
    public static Color Accent(double? percent) =>
        Hourglass.AccentIndex(percent) is { } index ? FromRgb(Hourglass.LitColors[index]) : Muted;

    /// <summary>兩端為半圓的長條。</summary>
    public static void FillCapsule(Graphics graphics, Color colour, float x, float y, float width, float height)
    {
        using var brush = new SolidBrush(colour);
        using var path = new GraphicsPath();
        width = Math.Max(width, height);
        path.AddArc(x, y, height, height, 90, 180);
        path.AddArc(x + width - height, y, height, height, 270, 180);
        path.CloseFigure();
        graphics.FillPath(brush, path);
    }
}

/// <summary>以像素指定字級，換到不同顯示比例的螢幕時重建。</summary>
internal sealed class Fonts(int dpi) : IDisposable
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

/// <summary>可垂直捲動的自繪面板基底。</summary>
internal abstract class ScrollCanvas : ScrollableControl
{
    private Fonts? _fonts;

    protected ScrollCanvas()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint
                 | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        AutoScroll = true;
    }

    /// <summary>目前寬度下的內容高度。</summary>
    protected abstract int ContentHeight();

    protected abstract void Draw(Graphics graphics, Fonts fonts);

    /// <summary>滑鼠位置換算成內容座標。</summary>
    protected Point ToContent(Point client) => new(client.X, client.Y - AutoScrollPosition.Y);

    protected void Reload()
    {
        UpdateScrollSize();
        Invalidate();
    }

    private void UpdateScrollSize()
    {
        var size = new Size(0, ContentHeight());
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
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Draw(e.Graphics, _fonts);
    }

    /// <summary>內容座標的矩形換成目前捲動位置下的繪圖矩形。</summary>
    protected Rectangle ToClient(PixelRect r) => Rectangle.FromLTRB(
        r.Left, r.Top + AutoScrollPosition.Y, r.Right, r.Bottom + AutoScrollPosition.Y);

    protected override void Dispose(bool disposing)
    {
        if (disposing) _fonts?.Dispose();
        base.Dispose(disposing);
    }
}
