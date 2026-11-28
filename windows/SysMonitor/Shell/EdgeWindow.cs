using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using SysMonitor.Core;
using SysMonitor.Native;

namespace SysMonitor.Shell;

/// <summary>以 Edge 應用程式模式顯示的明細視窗。僅限訊息迴圈執行緒使用。</summary>
[SupportedOSPlatform("windows")]
internal sealed unsafe class EdgeWindow(int port, string token, string profileFolder, SettingsStore settings)
{
    private const string WindowClassName = "Chrome_WidgetWin_1";
    private const string WindowTitle = "系統資源監控";
    private const string TaskbarClassName = "Shell_TrayWnd";
    private static readonly PixelSize DefaultSize = new(360, 620);
    /// <summary>啟動 Edge 後最多等這麼久視窗出現。</summary>
    private static readonly TimeSpan LaunchTimeout = TimeSpan.FromSeconds(15);

    private nint _handle;
    private long? _launchedAt;

    private bool Exists => _handle != 0 && ShellApi.IsWindow(_handle);

    /// <summary>左鍵點工作列圖示。</summary>
    public void Toggle()
    {
        Locate();
        var minimized = Exists && ShellApi.IsIconic(_handle);
        var covered = !Exists || DetailWindowPolicy.IsCovered(_handle, Snapshot());
        if (DetailWindowPolicy.IconClick(Exists, minimized, covered) == IconClickAction.Close) Close();
        else Show();
    }

    public void Show()
    {
        Locate();
        if (!Exists)
        {
            Launch();
            return;
        }
        if (ShellApi.IsIconic(_handle)) ShellApi.ShowWindow(_handle, ShellApi.SwRestore);
        // 先設最上層再依置頂設定還原，確保叫得到最前面
        SetTopmost(true);
        SetTopmost(settings.IsPinned);
        ShellApi.SetForegroundWindow(_handle);
    }

    public void Close()
    {
        Locate();
        if (Exists) ShellApi.PostMessageW(_handle, ShellApi.WmClose, 0, 0);
    }

    public void ApplyPinned(bool pinned)
    {
        Locate();
        if (Exists) SetTopmost(pinned);
    }

    /// <summary>定時呼叫：追蹤視窗、套用最小尺寸。</summary>
    /// <returns>需要完整取樣（視窗開著或正在開啟）時為 true。</returns>
    public bool Monitor()
    {
        var found = Locate();
        if (found)
        {
            EnforceMinimumSize();
            return !ShellApi.IsIconic(_handle);
        }
        return _launchedAt is { } started && Stopwatch.GetElapsedTime(started) < LaunchTimeout;
    }

    private void Launch()
    {
        // 正在開啟中就不重複啟動
        if (_launchedAt is { } started && Stopwatch.GetElapsedTime(started) < LaunchTimeout) return;
        var folders = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        };
        if (EdgeLocator.Find(folders, File.Exists) is not { } edge)
        {
            ShowError(EdgeLocator.MissingMessage);
            return;
        }
        var start = new ProcessStartInfo(edge) { UseShellExecute = false };
        foreach (var argument in EdgeLocator.Arguments(port, token, profileFolder, DefaultSize))
            start.ArgumentList.Add(argument);
        try
        {
            using var process = Process.Start(start);
            _launchedAt = Stopwatch.GetTimestamp();
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException)
        {
            ShowError($"無法啟動 Microsoft Edge：{e.Message}");
        }
    }

    private static void ShowError(string message) => ShellApi.MessageBoxW(0, message, WindowTitle,
        ShellApi.MessageBoxWarning | ShellApi.MessageBoxSetForeground | ShellApi.MessageBoxTopmost);

    /// <summary>確認記住的視窗仍有效，否則重新尋找；剛找到時套用置頂。</summary>
    private bool Locate()
    {
        if (Exists && Matches(_handle)) return true;
        _handle = Enumerate().FirstOrDefault(Matches);
        if (_handle == 0) return false;
        _launchedAt = null;
        SetTopmost(settings.IsPinned);
        ShellApi.SetForegroundWindow(_handle);
        return true;
    }

    /// <summary>類別、完整標題與行程名稱都相符；一般 Edge 分頁的標題會帶瀏覽器名稱。</summary>
    private static bool Matches(nint window)
    {
        if (!ShellApi.IsWindowVisible(window) || ClassName(window) != WindowClassName) return false;
        var title = stackalloc char[64];
        var length = ShellApi.GetWindowTextW(window, title, 64);
        if (new string(title, 0, length) != WindowTitle) return false;
        ShellApi.GetWindowThreadProcessId(window, out var processId);
        try
        {
            using var process = Process.GetProcessById((int)processId);
            return string.Equals(process.ProcessName, "msedge", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException)
        {
            return false;
        }
    }

    private static string ClassName(nint window)
    {
        var buffer = stackalloc char[256];
        return new string(buffer, 0, ShellApi.GetClassNameW(window, buffer, 256));
    }

    private void SetTopmost(bool topmost) => ShellApi.SetWindowPos(
        _handle, topmost ? ShellApi.HwndTopmost : ShellApi.HwndNotTopmost, 0, 0, 0, 0,
        ShellApi.SwpNoMove | ShellApi.SwpNoSize | ShellApi.SwpNoActivate);

    private void EnforceMinimumSize()
    {
        // 使用者還按著滑鼠時不動，避免拖曳中跳動
        if (ShellApi.IsIconic(_handle) || ShellApi.IsZoomed(_handle)
            || (ShellApi.GetAsyncKeyState(ShellApi.VirtualKeyLeftButton) & 0x8000) != 0) return;
        if (!ShellApi.GetWindowRect(_handle, out var r)) return;
        var current = new PixelSize(r.Right - r.Left, r.Bottom - r.Top);
        if (DetailWindowPolicy.Enlarged(current, (int)ShellApi.GetDpiForWindow(_handle)) is { } size)
            ShellApi.SetWindowPos(_handle, 0, 0, 0, size.Width, size.Height,
                ShellApi.SwpNoMove | ShellApi.SwpNoZOrder | ShellApi.SwpNoActivate);
    }

    /// <summary>畫面上可能遮住東西的視窗，由上層到下層。</summary>
    private static List<ScreenWindow> Snapshot()
    {
        var result = new List<ScreenWindow>();
        foreach (var window in Enumerate())
        {
            if (!ShellApi.IsWindowVisible(window) || ShellApi.IsIconic(window)) continue;
            // 隱形（cloaked）、滑鼠穿透的覆蓋層與工作列不算遮擋
            var cloaked = 0;
            ShellApi.DwmGetWindowAttribute(window, ShellApi.DwmCloaked, &cloaked, sizeof(int));
            var style = (uint)ShellApi.GetWindowLongPtrW(window, ShellApi.GwlExStyle);
            if (cloaked != 0 || (style & ShellApi.ExTransparent) != 0
                || ClassName(window) == TaskbarClassName) continue;
            // 取不含陰影邊框的實際範圍，避免相鄰視窗被判成重疊
            ShellApi.Rect r;
            if (ShellApi.DwmGetWindowAttribute(window, ShellApi.DwmExtendedFrameBounds, &r,
                    (uint)sizeof(ShellApi.Rect)) != 0
                && !ShellApi.GetWindowRect(window, out r)) continue;
            result.Add(new ScreenWindow(window, new PixelRect(r.Left, r.Top, r.Right, r.Bottom),
                                        (style & ShellApi.ExTopmost) != 0, true));
        }
        return result;
    }

    /// <summary>所有最上層視窗，順序即由上到下。</summary>
    private static List<nint> Enumerate()
    {
        var windows = new List<nint>();
        var handle = GCHandle.Alloc(windows);
        try { ShellApi.EnumWindows(&Collect, GCHandle.ToIntPtr(handle)); }
        finally { handle.Free(); }
        return windows;
    }

    [UnmanagedCallersOnly]
    private static int Collect(nint window, nint parameter)
    {
        ((List<nint>)GCHandle.FromIntPtr(parameter).Target!).Add(window);
        return 1;
    }
}
