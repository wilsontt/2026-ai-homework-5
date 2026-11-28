using SysMonitor.Core;

namespace SysMonitor.Shell;

/// <summary>啟動流程：單一執行個體、工作列介面與背景取樣。</summary>
internal static class WindowsHost
{
    public static int Run(IMetricsSource source)
    {
        // 每個登入工作階段只保留一個執行個體
        using var mutex = new Mutex(true, @"Local\SysMonitor", out var isFirst);
        if (!isFirst) return 0;

        try
        {
            ApplicationConfiguration.Initialize();
            var dataFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SysMonitor");
            var settings = new SettingsStore(Path.Combine(dataFolder, "settings.json"));
            var sampling = new SamplingService(new Sampler(source, () => DateTimeOffset.UtcNow), settings);
            using var cancellation = new CancellationTokenSource();
            using var context = new TrayContext(sampling, settings);
            var loop = Task.Run(() => sampling.RunAsync(cancellation.Token));
            Application.Run(context);
            cancellation.Cancel();
            loop.GetAwaiter().GetResult();
            return 0;
        }
        catch (Exception e)
        {
            // 沒有主控台，啟動失敗要讓使用者看得到
            MessageBox.Show($"SysMonitor 無法啟動：{e.Message}", "系統資源監控",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return 1;
        }
    }
}
