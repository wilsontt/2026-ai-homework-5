using System.Text;
using SysMonitor.Core;
using SysMonitor.Shell;

namespace SysMonitor;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var source = new WindowsMetricsSource();
        if (!args.Contains("--dump-json")) return WindowsHost.Run(source);

        // 直接寫位元組，避免主控台編碼把中文磁碟名稱弄壞
        var json = Json.Serialize(Dump.Create(source, TimeSpan.FromSeconds(1), new WindowsProcessSource()));
        using var output = Console.OpenStandardOutput();
        output.Write(Encoding.UTF8.GetBytes(json + Environment.NewLine));
        return 0;
    }
}
