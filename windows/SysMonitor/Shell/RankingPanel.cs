using SysMonitor.Core;

namespace SysMonitor.Shell;

/// <summary>蓋在明細列表位置的排行頁：返回鈕、標題、推估標籤與內容。</summary>
internal sealed class RankingPanel : Panel
{
    private readonly RankingCanvas _canvas = new() { Dock = DockStyle.Fill };
    private readonly Label _title = new() { AutoSize = true, Anchor = AnchorStyles.Left };
    private readonly Label _estimate = new()
    {
        Text = "推估", AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = Color.Orange,
        BorderStyle = BorderStyle.FixedSingle,
    };

    public event Action? Back;

    public RankingPanel()
    {
        var back = new Button { Text = "‹ 返回", AutoSize = true, FlatStyle = FlatStyle.Flat };
        back.FlatAppearance.BorderSize = 0;
        back.BackColor = Theme.Stripe;
        back.Click += (_, _) => Back?.Invoke();
        var header = new FlowLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false, Padding = new Padding(8, 2, 8, 2),
        };
        header.Controls.AddRange([back, _title, _estimate]);
        // Fill 要最先加入，標題列才排在上方
        Controls.Add(_canvas);
        Controls.Add(header);
    }

    public void Begin(TopCategory category, Snapshot? snapshot)
    {
        _title.Text = TopAppsText.Title(category);
        _estimate.Visible = TopRanking.IsEstimate(category);
        _canvas.Begin(category, snapshot);
    }

    public void UpdateSnapshot(Snapshot? snapshot) => _canvas.Update(snapshot);

    public void ShowResult(TopAppsResult? result, bool failed) => _canvas.Show(result, failed);
}
