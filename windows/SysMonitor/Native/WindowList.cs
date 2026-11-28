using System.Runtime.InteropServices;
using SysMonitor.Core;

namespace SysMonitor.Native;

/// <summary>向系統查詢視窗前後順序，判斷明細視窗是否被蓋住。</summary>
internal static unsafe class WindowList
{
    private const string TaskbarClassName = "Shell_TrayWnd";

    public static bool IsCovered(nint window) => DetailWindowPolicy.IsCovered(window, Snapshot());

    /// <summary>畫面上可能遮住東西的視窗，由上層到下層。</summary>
    private static List<ScreenWindow> Snapshot()
    {
        var windows = new List<nint>();
        var handle = GCHandle.Alloc(windows);
        try { WindowApi.EnumWindows(&Collect, GCHandle.ToIntPtr(handle)); }
        finally { handle.Free(); }

        var result = new List<ScreenWindow>();
        foreach (var window in windows)
        {
            if (!WindowApi.IsWindowVisible(window) || WindowApi.IsIconic(window)) continue;
            // 隱形（cloaked）、滑鼠穿透的覆蓋層與工作列不算遮擋
            var cloaked = 0;
            _ = WindowApi.DwmGetWindowAttribute(window, WindowApi.DwmCloaked, &cloaked, sizeof(int));
            var style = (uint)WindowApi.GetWindowLongPtrW(window, WindowApi.GwlExStyle);
            if (cloaked != 0 || (style & WindowApi.ExTransparent) != 0 || ClassName(window) == TaskbarClassName)
                continue;
            // 取不含陰影邊框的實際範圍，避免相鄰視窗被判成重疊
            WindowApi.Rect r;
            if (WindowApi.DwmGetWindowAttribute(window, WindowApi.DwmExtendedFrameBounds, &r,
                    (uint)sizeof(WindowApi.Rect)) != 0
                && !WindowApi.GetWindowRect(window, out r)) continue;
            result.Add(new ScreenWindow(window, new PixelRect(r.Left, r.Top, r.Right, r.Bottom),
                                        (style & WindowApi.ExTopmost) != 0, true));
        }
        return result;
    }

    private static string ClassName(nint window)
    {
        var buffer = stackalloc char[256];
        return new string(buffer, 0, WindowApi.GetClassNameW(window, buffer, 256));
    }

    [UnmanagedCallersOnly]
    private static int Collect(nint window, nint parameter)
    {
        ((List<nint>)GCHandle.FromIntPtr(parameter).Target!).Add(window);
        return 1;
    }
}
