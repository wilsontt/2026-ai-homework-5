using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using SysMonitor.Core;

namespace SysMonitor.Web;

/// <summary>明細網頁要求本機程式做的事。</summary>
public interface IDetailHost
{
    void CloseWindow();
    void RequestQuit();
    void ApplyPinned(bool pinned);
}

/// <summary>只綁 127.0.0.1 的明細頁面服務。</summary>
public sealed class DetailServer : IAsyncDisposable
{
    public const int DefaultPort = 5288;
    private const long MaximumBodyBytes = 1024;

    private static readonly Dictionary<string, (string File, string Type)> Pages = new()
    {
        ["/"] = ("index.html", "text/html; charset=utf-8"),
        ["/app.js"] = ("app.js", "text/javascript; charset=utf-8"),
        ["/legacy.js"] = ("legacy.js", "text/javascript; charset=utf-8"),
        ["/styles.css"] = ("styles.css", "text/css; charset=utf-8"),
    };

    private readonly WebApplication _app;

    public int Port { get; private set; }
    public string Token { get; }

    private DetailServer(WebApplication app, string token) => (_app, Token) = (app, token);

    /// <summary>啟動服務；偏好的埠被占用時改用空閒埠。</summary>
    public static async Task<DetailServer> StartAsync(
        int preferredPort, SamplingService sampling, SettingsStore settings, IDetailHost host)
    {
        try
        {
            return await Start(preferredPort, sampling, settings, host);
        }
        // 被占用丟 IOException；埠在系統保留範圍時（Hyper-V 主機常見）丟 SocketException
        catch (Exception e) when (preferredPort != 0 && e is IOException or SocketException)
        {
            return await Start(0, sampling, settings, host);
        }
    }

    private static async Task<DetailServer> Start(
        int port, SamplingService sampling, SettingsStore settings, IDetailHost host)
    {
        // 空白建構器：不讀設定檔與環境變數，監聽位址只由程式決定
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.WebHost.UseKestrelCore().ConfigureKestrel(options =>
        {
            options.Limits.MaxRequestBodySize = MaximumBodyBytes;
            options.Listen(IPAddress.Loopback, port);
        });
        builder.Services.AddRoutingCore();
        var app = builder.Build();
        var server = new DetailServer(app, ApiSecurity.NewToken());

        app.Use(async (context, next) =>
        {
            if (!ApiSecurity.IsLocalHost(context.Request.Host.Value, server.Port))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }
            context.Response.Headers.CacheControl = "no-store";
            context.Response.Headers.ContentSecurityPolicy = "default-src 'self'";
            context.Response.Headers.XContentTypeOptions = "nosniff";
            if (context.Request.Path.StartsWithSegments("/api")
                && !ApiSecurity.IsValidToken(context.Request.Headers[ApiSecurity.TokenHeader], server.Token))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }
            await next(context);
        });

        foreach (var (path, page) in Pages)
            app.MapGet(path, () => Results.Stream(Open(page.File), page.Type));

        app.MapGet("/api/state", () => Results.Json(new
        {
            rows = sampling.Rows(),
            refreshInterval = settings.RefreshInterval,
            networkScaleMbps = settings.NetworkScaleMbps,
            isPinned = settings.IsPinned,
        }));
        app.MapPost("/api/settings", async (HttpRequest request) =>
        {
            if (await ReadSettings(request) is not { } change) return Results.BadRequest();
            if (change.Interval is { } interval) settings.RefreshInterval = interval;
            if (change.Scale is { } scale) settings.NetworkScaleMbps = scale;
            if (change.Pinned is { } pinned)
            {
                settings.IsPinned = pinned;
                host.ApplyPinned(pinned);
            }
            sampling.Wake();
            return Results.NoContent();
        });
        app.MapPost("/api/window/close", () => { host.CloseWindow(); return Results.NoContent(); });
        app.MapPost("/api/quit-request", () => { host.RequestQuit(); return Results.NoContent(); });

        try
        {
            await app.StartAsync();
        }
        catch
        {
            await app.DisposeAsync();
            throw;
        }
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!
            .Addresses.First();
        server.Port = new Uri(address).Port;
        return server;
    }

    /// <summary>任一欄位不合法就整筆拒絕。</summary>
    private static async Task<(double? Interval, double? Scale, bool? Pinned)?> ReadSettings(HttpRequest request)
    {
        try
        {
            using var document = await JsonDocument.ParseAsync(request.Body);
            if (document.RootElement.ValueKind != JsonValueKind.Object) return null;
            double? interval = null, scale = null;
            bool? pinned = null;
            foreach (var property in document.RootElement.EnumerateObject())
            {
                var value = property.Value;
                switch (property.Name)
                {
                    case "refreshInterval" when value.ValueKind == JsonValueKind.Number
                                                && SettingsStore.Intervals.Contains(value.GetDouble()):
                        interval = value.GetDouble();
                        break;
                    case "networkScaleMbps" when value.ValueKind == JsonValueKind.Number
                                                 && SettingsStore.Scales.Contains(value.GetDouble()):
                        scale = value.GetDouble();
                        break;
                    case "isPinned" when value.ValueKind is JsonValueKind.True or JsonValueKind.False:
                        pinned = value.GetBoolean();
                        break;
                    default:
                        return null;
                }
            }
            return (interval, scale, pinned);
        }
        catch (Exception e) when (e is JsonException or BadHttpRequestException or IOException)
        {
            return null;
        }
    }

    private static Stream Open(string file) =>
        typeof(DetailServer).Assembly.GetManifestResourceStream($"wwwroot/{file}")
        ?? throw new InvalidOperationException($"缺少嵌入資源 {file}");

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }
}
