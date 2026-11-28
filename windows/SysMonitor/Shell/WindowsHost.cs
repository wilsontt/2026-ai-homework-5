using System.Runtime.Versioning;
using SysMonitor.Core;
using SysMonitor.Native;
using SysMonitor.Web;

namespace SysMonitor.Shell;

/// <summary>Windows 上的啟動流程：單一執行個體、本機服務、工作列介面與背景取樣。</summary>
[SupportedOSPlatform("windows")]
internal static class WindowsHost
{
    public static int Run(SamplingService sampling, SettingsStore settings, string dataFolder)
    {
        // 每個登入工作階段只保留一個執行個體
        using var mutex = new Mutex(true, @"Local\SysMonitor", out var isFirst);
        if (!isFirst) return 0;

        try
        {
            var shell = new ShellApp(sampling);
            var server = DetailServer.StartAsync(DetailServer.DefaultPort, sampling, settings, shell)
                .GetAwaiter().GetResult();
            using var cancellation = new CancellationTokenSource();
            var loop = Task.CompletedTask;
            Exception? failure = null;
            var ui = new Thread(() =>
            {
                try
                {
                    shell.Run(
                        () => new EdgeWindow(server.Port, server.Token, Path.Combine(dataFolder, "edge"), settings),
                        () => loop = Task.Run(() => sampling.RunAsync(cancellation.Token)));
                }
                catch (Exception e)
                {
                    failure = e;
                }
            });
            ui.SetApartmentState(ApartmentState.STA);
            ui.Start();
            ui.Join();
            cancellation.Cancel();
            loop.GetAwaiter().GetResult();
            server.DisposeAsync().AsTask().GetAwaiter().GetResult();
            if (failure is not null) throw failure;
            return 0;
        }
        catch (Exception e)
        {
            // 沒有主控台，啟動失敗要讓使用者看得到
            ShellApi.MessageBoxW(0, $"SysMonitor 無法啟動：{e.Message}", "系統資源監控",
                ShellApi.MessageBoxWarning | ShellApi.MessageBoxSetForeground);
            return 1;
        }
    }
}
