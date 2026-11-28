using System.Text;
using SysMonitor;
using SysMonitor.Core;

IMetricsSource source = OperatingSystem.IsWindows() ? new WindowsMetricsSource() : new UnsupportedMetricsSource();

if (args.Contains("--dump-json"))
{
    // 直接寫位元組，避免主控台編碼把中文磁碟名稱弄壞
    var json = Json.Serialize(Dump.Create(source, TimeSpan.FromSeconds(1)));
    using var output = Console.OpenStandardOutput();
    output.Write(Encoding.UTF8.GetBytes(json + Environment.NewLine));
}
return 0;
