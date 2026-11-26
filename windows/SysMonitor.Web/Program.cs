using System.Diagnostics;
using System.Runtime.InteropServices;
using SysMonitor.Web.Services;

var builder = WebApplication.CreateBuilder(args);

var port = 5288;
var portArg = args.FirstOrDefault(a => a.StartsWith("--port=", StringComparison.OrdinalIgnoreCase));
if (portArg is not null && int.TryParse(portArg.Split('=')[1], out var parsedPort) && parsedPort is > 0 and < 65536)
{
    port = parsedPort;
}

var noBrowser = args.Any(a => string.Equals(a, "--no-browser", StringComparison.OrdinalIgnoreCase));
var listenUrl = $"http://127.0.0.1:{port}";

builder.WebHost.UseUrls(listenUrl);
builder.Services.AddSingleton<SystemMetricsService>();

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/api/metrics", (SystemMetricsService metrics, string? drive, double? scaleMbps) =>
{
    var snapshot = metrics.Collect(drive, scaleMbps ?? 100.0);
    return Results.Ok(snapshot);
});

app.MapGet("/api/health", () => Results.Ok(new
{
    status = "ok",
    os = RuntimeInformation.OSDescription,
    timestamp = DateTimeOffset.UtcNow
}));

app.Lifetime.ApplicationStarted.Register(() =>
{
    Console.WriteLine($"[SysMonitor] 監控面板運行於 {listenUrl}");
    if (!noBrowser)
    {
        TryOpenWidgetWindow(listenUrl);
    }
});

app.Run();

static void TryOpenWidgetWindow(string url)
{
    try
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            // Prefer Microsoft Edge App Mode on Windows 11 for a clean desktop widget window
            string[] edgeCandidates =
            [
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft", "Edge", "Application", "msedge.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Microsoft", "Edge", "Application", "msedge.exe")
            ];

            var edgePath = edgeCandidates.FirstOrDefault(File.Exists);
            if (edgePath is not null)
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = edgePath,
                    Arguments = $"--app={url} --window-size=600,390",
                    UseShellExecute = true
                });
                return;
            }

            Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
        }
        else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            Process.Start("open", url);
        }
    }
    catch
    {
        // Headless or browser unavailable; user can open URL manually
    }
}
