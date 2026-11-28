using System.Text;
using SysMonitor;
using SysMonitor.Core;
using SysMonitor.Shell;
using SysMonitor.Web;

IMetricsSource source = OperatingSystem.IsWindows() ? new WindowsMetricsSource() : new UnsupportedMetricsSource();

if (args.Contains("--dump-json"))
{
    // 直接寫位元組，避免主控台編碼把中文磁碟名稱弄壞
    var json = Json.Serialize(Dump.Create(source, TimeSpan.FromSeconds(1)));
    using var output = Console.OpenStandardOutput();
    output.Write(Encoding.UTF8.GetBytes(json + Environment.NewLine));
    return 0;
}

var dataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                              "SysMonitor");
var settings = new SettingsStore(Path.Combine(dataFolder, "settings.json"));
var sampling = new SamplingService(new Sampler(source, () => DateTimeOffset.UtcNow), settings);
using var cancellation = new CancellationTokenSource();

if (!OperatingSystem.IsWindows())
{
    if (!args.Contains("--serve"))
    {
        Console.Error.WriteLine("非 Windows 平台只支援 --dump-json 與 --serve（預覽版面）。");
        return 1;
    }
    await using var preview = await DetailServer.StartAsync(
        DetailServer.DefaultPort, sampling, settings, new PreviewHost());
    sampling.DetailOpen = true;
    Console.WriteLine($"http://127.0.0.1:{preview.Port}/#{preview.Token}（Ctrl+C 結束）");
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancellation.Cancel(); };
    await sampling.RunAsync(cancellation.Token);
    return 0;
}

return WindowsHost.Run(sampling, settings, dataFolder);

/// <summary>預覽版面用：視窗操作不做任何事。</summary>
internal sealed class PreviewHost : IDetailHost
{
    public void CloseWindow() { }
    public void RequestQuit() { }
    public void ApplyPinned(bool pinned) { }
}
