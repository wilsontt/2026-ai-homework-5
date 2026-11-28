using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using SysMonitor.Core;
using SysMonitor.Native;

namespace SysMonitor.Shell;

/// <summary>工作列圖示、右鍵選單、結束詢問與明細視窗的開關。僅限介面執行緒。</summary>
internal sealed class TrayContext : ApplicationContext
{
    private readonly SamplingService _sampling;
    private readonly SettingsStore _settings;
    /// <summary>用來把背景取樣結果送回介面執行緒。</summary>
    private readonly Control _dispatcher = new();
    private readonly ContextMenuStrip _menu = new();
    private readonly NotifyIcon _notifyIcon = new();
    private Icon? _icon;
    private int _litCount = -1;
    private DetailForm? _detail;
    private bool _dialogOpen;

    public TrayContext(SamplingService sampling, SettingsStore settings)
    {
        (_sampling, _settings) = (sampling, settings);
        _ = _dispatcher.Handle; // 在介面執行緒建立控制代碼

        _menu.Items.Add("開啟明細", null, (_, _) => ShowDetail());
        _menu.Items.Add("關閉常駐圖示／結束…", null, (_, _) => AskToQuit());
        _notifyIcon.ContextMenuStrip = _menu;
        _notifyIcon.MouseUp += (_, e) => { if (e.Button == MouseButtons.Left) ToggleDetail(); };
        UpdateIcon(null);
        _notifyIcon.Visible = true;
        _sampling.Updated += OnSampled;
    }

    private void OnSampled(Snapshot snapshot)
    {
        try
        {
            _dispatcher.BeginInvoke(() =>
            {
                UpdateIcon(snapshot.Cpu.UsagePercent);
                _detail?.Render(_sampling.Rows(), _sampling.Detail);
            });
        }
        catch (InvalidOperationException)
        {
            // 程式正在結束，介面已經不在
        }
    }

    private void UpdateIcon(double? cpuPercent)
    {
        _notifyIcon.Text = StatusText.Title(cpuPercent);
        var litCount = Hourglass.LitCount(cpuPercent);
        // 外觀只由點亮階數決定，沒變就不重畫
        if (litCount == _litCount) return;
        _litCount = litCount;
        var previous = _icon;
        _icon = CreateIcon(cpuPercent);
        _notifyIcon.Icon = _icon;
        Release(previous);
    }

    private static Icon CreateIcon(double? cpuPercent)
    {
        var size = Math.Max(16, SystemInformation.SmallIconSize.Width);
        var pixels = TrayImage.Draw(size, cpuPercent);
        using var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        var data = bitmap.LockBits(new Rectangle(0, 0, size, size), ImageLockMode.WriteOnly, bitmap.PixelFormat);
        // 32 位元格式每列剛好是 寬 × 4 位元組
        Marshal.Copy(Array.ConvertAll(pixels, p => unchecked((int)p)), 0, data.Scan0, pixels.Length);
        bitmap.UnlockBits(data);
        return Icon.FromHandle(bitmap.GetHicon());
    }

    /// <summary>GetHicon 產生的控制代碼要自行釋放。</summary>
    private static void Release(Icon? icon)
    {
        if (icon is null) return;
        var handle = icon.Handle;
        icon.Dispose();
        WindowApi.DestroyIcon(handle);
    }

    private void ToggleDetail()
    {
        // 詢問中不開關視窗：對話框可能正以它為擁有者
        if (_dialogOpen) return;
        var exists = _detail is not null;
        var minimized = _detail?.WindowState == FormWindowState.Minimized;
        var covered = _detail is null || WindowList.IsCovered(_detail.Handle);
        if (DetailWindowPolicy.IconClick(exists, minimized, covered) == IconClickAction.Close) _detail?.Close();
        else ShowDetail();
    }

    private void ShowDetail()
    {
        if (_dialogOpen) return;
        if (_detail is null)
        {
            _detail = new DetailForm(_sampling, _settings);
            _detail.QuitRequested += AskToQuit;
            _detail.Resize += (_, _) => SyncDetailState();
            _detail.FormClosed += (_, _) =>
            {
                _detail = null;
                SyncDetailState();
            };
            _detail.Show();
        }
        _detail.BringForward();
        SyncDetailState();
    }

    /// <summary>視窗看得到時才完整取樣。</summary>
    private void SyncDetailState() =>
        _sampling.DetailOpen = _detail is { WindowState: not FormWindowState.Minimized };

    private void AskToQuit()
    {
        if (QuitPolicy.Decide(systemInitiated: false, _dialogOpen) != QuitDecision.Ask) return;
        _dialogOpen = true;
        var quit = new TaskDialogButton("結束程式");
        var stay = new TaskDialogButton("留在工作列");
        var page = new TaskDialogPage
        {
            Caption = "系統資源監控",
            Heading = "要結束系統資源監控嗎？",
            Text = "選「留在工作列」會繼續在背景監控。",
            Buttons = { quit, stay },
            DefaultButton = stay,
            AllowCancel = true, // Esc 等同留下
        };
        // 明細視窗開著時當作擁有者，置頂時對話框才不會被蓋住
        var pressed = _detail is { Visible: true, WindowState: not FormWindowState.Minimized } owner
            ? TaskDialog.ShowDialog(owner, page)
            : TaskDialog.ShowDialog(page);
        _dialogOpen = false;
        if (pressed != quit) return;
        _detail?.Close();
        _notifyIcon.Visible = false;
        ExitThread();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _sampling.Updated -= OnSampled;
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            _menu.Dispose();
            Release(_icon);
            _icon = null;
            _dispatcher.Dispose();
        }
        base.Dispose(disposing);
    }
}
