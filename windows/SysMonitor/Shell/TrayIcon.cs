using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using SysMonitor.Core;
using SysMonitor.Native;

namespace SysMonitor.Shell;

/// <summary>工作列通知區域的圖示。僅限訊息迴圈執行緒使用。</summary>
[SupportedOSPlatform("windows")]
internal sealed unsafe class TrayIcon(nint window, uint callbackMessage) : IDisposable
{
    private const uint Id = 1;
    private nint _icon;
    private string _tip = StatusText.Title(null);
    private int _litCount = -1;
    private double? _percent;

    /// <summary>加入圖示；檔案總管重啟後也呼叫這裡。</summary>
    public void Add()
    {
        if (_icon == 0) _icon = CreateIcon(_percent);
        var data = Data();
        ShellApi.Shell_NotifyIconW(ShellApi.NimAdd, in data);
    }

    public void Update(double? cpuPercent)
    {
        var litCount = Hourglass.LitCount(cpuPercent);
        var tip = StatusText.Title(cpuPercent);
        if (litCount == _litCount && tip == _tip) return;
        var previous = _icon;
        // 外觀只由點亮階數決定，沒變就不重畫
        if (litCount != _litCount || previous == 0) _icon = CreateIcon(cpuPercent);
        (_litCount, _tip, _percent) = (litCount, tip, cpuPercent);
        var data = Data();
        ShellApi.Shell_NotifyIconW(ShellApi.NimModify, in data);
        if (previous != 0 && previous != _icon) ShellApi.DestroyIcon(previous);
    }

    private ShellApi.NotifyIconData Data()
    {
        var data = new ShellApi.NotifyIconData
        {
            Size = (uint)sizeof(ShellApi.NotifyIconData), Window = window, Id = Id,
            Flags = ShellApi.NifMessage | ShellApi.NifIcon | ShellApi.NifTip,
            CallbackMessage = callbackMessage, Icon = _icon,
        };
        var length = Math.Min(_tip.Length, 127);
        for (var i = 0; i < length; i++) data.Tip[i] = _tip[i];
        return data;
    }

    private static nint CreateIcon(double? percent)
    {
        var size = Math.Max(16, ShellApi.GetSystemMetrics(ShellApi.SmallIconWidth));
        var header = new ShellApi.BitmapInfoHeader
        {
            Size = (uint)sizeof(ShellApi.BitmapInfoHeader), Width = size, Height = -size, // 負值：由上到下
            Planes = 1, BitCount = 32,
        };
        var color = ShellApi.CreateDIBSection(0, in header, 0, out var bits, 0, 0);
        if (color == 0) return 0;
        var pixels = TrayImage.Draw(size, percent);
        pixels.AsSpan().CopyTo(new Span<uint>((void*)bits, pixels.Length));
        // 透明度由色彩點陣圖的 alpha 決定，遮罩全為 0
        var maskBits = new byte[(size + 15) / 16 * 2 * size];
        nint mask;
        fixed (byte* pointer = maskBits) mask = ShellApi.CreateBitmap(size, size, 1, 1, pointer);
        var info = new ShellApi.IconInfo { IsIcon = 1, Mask = mask, Color = color };
        var icon = ShellApi.CreateIconIndirect(in info);
        ShellApi.DeleteObject(color);
        ShellApi.DeleteObject(mask);
        return icon;
    }

    public void Dispose()
    {
        var data = Data();
        ShellApi.Shell_NotifyIconW(ShellApi.NimDelete, in data);
        if (_icon != 0) ShellApi.DestroyIcon(_icon);
        _icon = 0;
    }
}
