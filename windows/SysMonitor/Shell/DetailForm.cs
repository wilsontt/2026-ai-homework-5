using System.Globalization;
using SysMonitor.Core;
using SysMonitor.Native;

namespace SysMonitor.Shell;

/// <summary>可縮放、可置頂的明細視窗（規格 7.2）。</summary>
internal sealed class DetailForm : Form
{
    private static readonly Color Background = Color.FromArgb(0x2A, 0x2A, 0x28);
    private static readonly Color Control = Color.FromArgb(0x45, 0x45, 0x43);
    private static readonly Color Selected = Color.FromArgb(0x70, 0x70, 0x6E);

    private readonly SamplingService _sampling;
    private readonly SettingsStore _settings;
    private readonly RowPanel _rows = new() { Dock = DockStyle.Fill };
    private readonly RankingPanel _ranking = new() { Dock = DockStyle.Fill, Visible = false };
    private readonly RankingEngine _engine;
    /// <summary>最小化前是否為最大化。</summary>
    private bool _restoreMaximized;

    public event Action? QuitRequested;

    public DetailForm(SamplingService sampling, SettingsStore settings)
    {
        (_sampling, _settings) = (sampling, settings);
        SuspendLayout();
        // 版面以 96 DPI 定義，由 Windows Forms 依顯示比例放大
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = TopAppsText.WindowTitle(null);
        BackColor = Background;
        ForeColor = Color.White;
        Font = new Font("Microsoft JhengHei UI", 9);
        StartPosition = FormStartPosition.Manual;
        KeyPreview = true;
        ShowIcon = false;
        TopMost = settings.IsPinned;
        _engine = new RankingEngine(this, _ranking.ShowResult);
        _rows.RowClicked += OpenRanking;
        _ranking.Back += CloseRanking;
        // 後加入的 Dock 控制項先排版，Fill 要最先加入
        Controls.Add(_rows);
        Controls.Add(_ranking);
        Controls.Add(Header());
        Controls.Add(Footer());
        ResumeLayout(false);
        PerformLayout();
    }

    public void Render(IReadOnlyList<DetailRow> rows, Snapshot? snapshot)
    {
        _rows.Render(rows);
        if (_ranking.Visible) _ranking.UpdateSnapshot(snapshot);
    }

    private void OpenRanking(DetailRow row)
    {
        if (TopAppsText.CategoryFor(row.Id) is not { } category) return;
        Text = TopAppsText.WindowTitle(row.Title);
        _ranking.Begin(category, _sampling.Detail);
        _ranking.Visible = true;
        _rows.Visible = false;
        _engine.Start(category);
    }

    private void CloseRanking()
    {
        _engine.Stop();
        Text = TopAppsText.WindowTitle(null);
        _rows.Visible = true;
        _ranking.Visible = false;
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        _restoreMaximized = DetailWindowPolicy.RestoreMaximized(_restoreMaximized,
            WindowState == FormWindowState.Minimized, WindowState == FormWindowState.Maximized);
        // 建構期間就可能觸發，此時取樣器還沒建立
        if (_engine is not null) _engine.Paused = WindowState == FormWindowState.Minimized;
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _engine.Stop();
        base.OnFormClosed(e);
    }

    /// <summary>帶到最前面。</summary>
    public void BringForward()
    {
        if (WindowState == FormWindowState.Minimized)
            WindowState = _restoreMaximized ? FormWindowState.Maximized : FormWindowState.Normal;
        // 先設最上層再依置頂設定還原，確保叫得到最前面
        TopMost = true;
        TopMost = _settings.IsPinned;
        Activate();
        WindowApi.SetForegroundWindow(Handle);
    }

    private TableLayoutPanel Header()
    {
        var panel = Table(columns: 1);
        panel.Dock = DockStyle.Top;
        var pinned = new CheckBox
        {
            Text = "置頂", AutoSize = true, Anchor = AnchorStyles.Right, Checked = _settings.IsPinned,
        };
        pinned.CheckedChanged += (_, _) =>
        {
            _settings.IsPinned = pinned.Checked;
            TopMost = pinned.Checked;
        };
        panel.Controls.Add(pinned);
        return panel;
    }

    private TableLayoutPanel Footer()
    {
        var panel = Table(columns: 1);
        panel.Dock = DockStyle.Bottom;
        panel.Controls.Add(Choices("更新頻率", SettingsStore.Intervals, _settings.RefreshInterval,
            value => string.Create(CultureInfo.InvariantCulture, $"{value} 秒"),
            value => _settings.RefreshInterval = value));
        panel.Controls.Add(Choices("網路基準", SettingsStore.Scales, _settings.NetworkScaleMbps,
            value => value >= 1000 ? "1 Gbps" : "100 Mbps",
            value => _settings.NetworkScaleMbps = value));
        var buttons = Table(columns: 2);
        buttons.Controls.Add(Command("關閉明細（留在工作列）", Close));
        buttons.Controls.Add(Command("關閉常駐圖示／結束…", () => QuitRequested?.Invoke()));
        panel.Controls.Add(buttons);
        return panel;
    }

    private static TableLayoutPanel Table(int columns)
    {
        var table = new TableLayoutPanel
        {
            ColumnCount = columns, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, Padding = new Padding(6, 2, 6, 2),
            Margin = Padding.Empty,
        };
        for (var i = 0; i < columns; i++) table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / columns));
        return table;
    }

    /// <summary>左側標題加上一排等寬的單選按鈕。</summary>
    private TableLayoutPanel Choices(string title, IReadOnlyList<double> values, double current,
                                     Func<double, string> text, Action<double> select)
    {
        var table = new TableLayoutPanel
        {
            ColumnCount = values.Count + 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill, Margin = Padding.Empty,
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        table.Controls.Add(new Label { Text = title, AutoSize = true, Anchor = AnchorStyles.Left });
        foreach (var value in values)
        {
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / values.Count));
            var button = new RadioButton
            {
                Text = text(value), Appearance = Appearance.Button, FlatStyle = FlatStyle.Flat,
                TextAlign = ContentAlignment.MiddleCenter, Dock = DockStyle.Fill, Height = 26,
                BackColor = Control, Checked = value == current, Margin = new Padding(1),
            };
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.CheckedBackColor = Selected;
            button.CheckedChanged += (_, _) =>
            {
                if (!button.Checked) return;
                select(value);
                _sampling.Wake();
            };
            table.Controls.Add(button);
        }
        return table;
    }

    private static Button Command(string text, Action action)
    {
        var button = new Button
        {
            Text = text, FlatStyle = FlatStyle.Flat, BackColor = Control, Dock = DockStyle.Fill, Height = 30,
        };
        button.FlatAppearance.BorderSize = 0;
        button.Click += (_, _) => action();
        return button;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        // Windows 10／11 使用深色標題列；舊版系統忽略此設定
        var dark = 1;
        _ = WindowApi.DwmSetWindowAttribute(Handle, WindowApi.DwmUseImmersiveDarkMode, in dark, sizeof(int));
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e); // 自動縮放完成後才套用位置與大小
        var minimum = DetailLayout.Scale(DetailWindowPolicy.MinimumSize, DeviceDpi);
        var areas = Screen.AllScreens.OrderByDescending(s => s.Primary).Select(s => Area(s.WorkingArea)).ToList();
        var bounds = _settings.WindowBounds is { } saved
            ? DetailWindowPolicy.RestoredBounds(saved, minimum, areas)
            : DetailWindowPolicy.InitialBounds(areas[0],
                DetailLayout.Scale(DetailWindowPolicy.DefaultSize, DeviceDpi));
        MinimumSize = new Size(minimum.Width, minimum.Height);
        Bounds = System.Drawing.Rectangle.FromLTRB(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        MinimumSize = Size.Empty; // 先解除限制，讓系統完成縮放
        base.OnDpiChanged(e);
        var minimum = DetailLayout.Scale(DetailWindowPolicy.MinimumSize, e.DeviceDpiNew);
        MinimumSize = new Size(minimum.Width, minimum.Height);
        _rows.Invalidate();
    }

    private static PixelRect Area(Rectangle r) => new(r.Left, r.Top, r.Right, r.Bottom);

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        // 最小化或最大化時記還原後的大小
        _settings.WindowBounds = Area(WindowState == FormWindowState.Normal ? Bounds : RestoreBounds);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Escape when _ranking.Visible:
                CloseRanking();
                return true;
            case Keys.Control | Keys.W:
                Close();
                return true;
            case Keys.Control | Keys.Q:
                QuitRequested?.Invoke();
                return true;
            default:
                return base.ProcessCmdKey(ref msg, keyData);
        }
    }
}
