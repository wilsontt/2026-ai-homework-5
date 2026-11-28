using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using SysMonitor.Core;
using SysMonitor.Native;
using SysMonitor.Web;

namespace SysMonitor.Shell;

/// <summary>
/// 隱藏視窗與訊息迴圈：工作列圖示、右鍵選單、結束詢問與明細視窗。
/// 介面操作都在訊息迴圈執行緒進行；其他執行緒透過 <see cref="Post"/> 送進來。
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed unsafe class ShellApp : IDetailHost
{
    private const string ClassName = "SysMonitorShell";
    private const uint TrayMessage = ShellApi.WmApp + 1, ActionMessage = ShellApi.WmApp + 2;
    private const uint MonitorMilliseconds = 500;
    private const int OpenCommand = 1, QuitCommand = 2;

    private static ShellApp? _current;

    private readonly ConcurrentQueue<Action> _actions = new();
    private readonly SamplingService _sampling;
    private nint _window;
    private uint _taskbarCreated;
    private TrayIcon? _tray;
    private EdgeWindow? _detail;
    private bool _dialogOpen;

    public ShellApp(SamplingService sampling) => _sampling = sampling;

    /// <summary>建立視窗與圖示後跑訊息迴圈，直到使用者結束。必須在 STA 執行緒呼叫。</summary>
    public void Run(Func<EdgeWindow> createDetail, Action started)
    {
        _current = this;
        var instance = ShellApi.GetModuleHandleW(0);
        var name = Marshal.StringToHGlobalUni(ClassName);
        var windowClass = new ShellApi.WindowClass
        {
            Size = (uint)sizeof(ShellApi.WindowClass), Instance = instance, ClassName = name,
            WindowProcedure = (nint)(delegate* unmanaged<nint, uint, nint, nint, nint>)&WindowProcedure,
        };
        if (ShellApi.RegisterClassExW(in windowClass) == 0)
            throw new InvalidOperationException("無法註冊視窗類別");
        _taskbarCreated = ShellApi.RegisterWindowMessageW("TaskbarCreated");
        // 不顯示的最上層視窗：才收得到工作列重建與登出通知，擁有的對話框也會在最前面
        _window = ShellApi.CreateWindowExW(ShellApi.ExTopmost | ShellApi.ExToolWindow, ClassName, "SysMonitor",
            0, 0, 0, 0, 0, 0, 0, instance, 0);
        if (_window == 0) throw new InvalidOperationException("無法建立視窗");

        _tray = new TrayIcon(_window, TrayMessage);
        _tray.Add();
        _detail = createDetail();
        ShellApi.SetTimer(_window, 1, MonitorMilliseconds, 0);
        _sampling.Updated += snapshot => Post(() => _tray?.Update(snapshot.Cpu.UsagePercent));
        started();

        while (ShellApi.GetMessageW(out var message, 0, 0, 0) > 0)
        {
            ShellApi.TranslateMessage(in message);
            ShellApi.DispatchMessageW(in message);
        }
        Marshal.FreeHGlobal(name);
    }

    public void CloseWindow() => Post(() => _detail?.Close());
    public void RequestQuit() => Post(() => AskToQuit(systemInitiated: false));
    public void ApplyPinned(bool pinned) => Post(() => _detail?.ApplyPinned(pinned));

    private void Post(Action action)
    {
        _actions.Enqueue(action);
        ShellApi.PostMessageW(_window, ActionMessage, 0, 0);
    }

    private void AskToQuit(bool systemInitiated)
    {
        switch (QuitPolicy.Decide(systemInitiated, _dialogOpen))
        {
            case QuitDecision.Terminate:
                Quit();
                break;
            case QuitDecision.Ask:
                _dialogOpen = true;
                ShellApi.SetForegroundWindow(_window);
                var quit = QuitDialog.Confirm(_window);
                _dialogOpen = false;
                if (quit) Quit();
                break;
        }
    }

    private void Quit()
    {
        _detail?.Close();
        _tray?.Dispose();
        _tray = null;
        ShellApi.DestroyWindow(_window);
    }

    private void ShowMenu()
    {
        var menu = ShellApi.CreatePopupMenu();
        ShellApi.AppendMenuW(menu, ShellApi.MenuString, OpenCommand, "開啟明細");
        ShellApi.AppendMenuW(menu, ShellApi.MenuString, QuitCommand, "關閉常駐圖示／結束…");
        ShellApi.GetCursorPos(out var cursor);
        // 先取得前景，點選單外面時選單才會關閉
        ShellApi.SetForegroundWindow(_window);
        var command = ShellApi.TrackPopupMenu(menu,
            ShellApi.TrackReturnCommand | ShellApi.TrackRightButton, cursor.X, cursor.Y, 0, _window, 0);
        ShellApi.PostMessageW(_window, 0, 0, 0);
        ShellApi.DestroyMenu(menu);
        if (command == OpenCommand) _detail?.Show();
        else if (command == QuitCommand) AskToQuit(systemInitiated: false);
    }

    private nint Handle(nint window, uint message, nint wParam, nint lParam)
    {
        if (message == _taskbarCreated && _taskbarCreated != 0)
        {
            _tray?.Add();
            return 0;
        }
        switch (message)
        {
            case TrayMessage:
                var mouse = (int)(lParam & 0xFFFF);
                if (mouse == ShellApi.WmLButtonUp) _detail?.Toggle();
                else if (mouse is ShellApi.WmRButtonUp or ShellApi.WmContextMenu) ShowMenu();
                return 0;
            case ActionMessage:
                while (_actions.TryDequeue(out var action)) action();
                return 0;
            case ShellApi.WmTimer:
                if (_detail is not null) _sampling.DetailOpen = _detail.Monitor();
                // 對話框期間可能漏掉的跨執行緒操作在此補做
                while (_actions.TryDequeue(out var pending)) pending();
                return 0;
            case ShellApi.WmQueryEndSession:
                return 1; // 登出、關機直接放行
            case ShellApi.WmEndSession:
                if (wParam != 0) AskToQuit(systemInitiated: true);
                return 0;
            case ShellApi.WmClose:
                AskToQuit(systemInitiated: false);
                return 0;
            case ShellApi.WmDestroy:
                ShellApi.PostQuitMessage(0);
                return 0;
            default:
                return ShellApi.DefWindowProcW(window, message, wParam, lParam);
        }
    }

    [UnmanagedCallersOnly]
    private static nint WindowProcedure(nint window, uint message, nint wParam, nint lParam)
    {
        try
        {
            return _current is { } app
                ? app.Handle(window, message, wParam, lParam)
                : ShellApi.DefWindowProcW(window, message, wParam, lParam);
        }
        // 例外不可穿出到系統呼叫端，否則整個程式直接結束
        catch (Exception e)
        {
            Console.Error.WriteLine(e);
            return 0;
        }
    }
}
