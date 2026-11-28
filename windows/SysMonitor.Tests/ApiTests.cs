using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using SysMonitor.Core;
using SysMonitor.Web;

namespace SysMonitor.Tests;

public sealed class ApiTests : IAsyncLifetime
{
    private sealed class FakeHost : IDetailHost
    {
        public int Closed, Quit;
        public bool? Pinned;
        public void CloseWindow() => Closed++;
        public void RequestQuit() => Quit++;
        public void ApplyPinned(bool pinned) => Pinned = pinned;
    }

    private readonly string _folder = Directory.CreateTempSubdirectory("sysmonitor").FullName;
    private readonly FakeHost _host = new();
    private readonly HttpClient _client = new();
    private SettingsStore _settings = null!;
    private SamplingService _sampling = null!;
    private DetailServer _server = null!;

    public async Task InitializeAsync()
    {
        _settings = new SettingsStore(Path.Combine(_folder, "s.json"));
        _sampling = new SamplingService(
            new Sampler(new UnsupportedMetricsSource(), () => DateTimeOffset.UtcNow), _settings);
        _server = await DetailServer.StartAsync(0, _sampling, _settings, _host);
    }

    public async Task DisposeAsync()
    {
        await _server.DisposeAsync();
        _client.Dispose();
        Directory.Delete(_folder, true);
    }

    private Task<HttpResponseMessage> Send(HttpMethod method, string path, string? body = null,
                                           string? token = "valid", string? host = null)
    {
        var request = new HttpRequestMessage(method, $"http://127.0.0.1:{_server.Port}{path}");
        if (token is not null)
            request.Headers.Add("X-SysMonitor-Token", token == "valid" ? _server.Token : token);
        if (host is not null) request.Headers.Host = host;
        if (body is not null) request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        return _client.SendAsync(request);
    }

    [Fact]
    public async Task RejectsMissingTokenAndForeignHost()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(HttpMethod.Get, "/api/state", token: null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(HttpMethod.Get, "/api/state", token: "x")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
                     (await Send(HttpMethod.Post, "/api/quit-request", token: null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
                     (await Send(HttpMethod.Get, "/api/state", host: $"evil.example:{_server.Port}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
                     (await Send(HttpMethod.Get, "/", host: "localhost")).StatusCode);
        Assert.Equal(0, _host.Quit);
    }

    [Fact]
    public async Task ServesEmbeddedPageWithoutToken()
    {
        var page = await Send(HttpMethod.Get, "/", token: null);
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Contains("<title>系統資源監控</title>", await page.Content.ReadAsStringAsync());
        Assert.Contains("default-src 'self'", page.Headers.GetValues("Content-Security-Policy").Single());
        foreach (var path in new[] { "/app.js", "/styles.css", "/legacy.js" })
            Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Get, path, token: null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, "/../Program.cs", token: null)).StatusCode);
    }

    [Fact]
    public async Task StateReturnsRowsInSpecOrder()
    {
        _sampling.DetailOpen = true;
        _sampling.Tick();
        var response = await Send(HttpMethod.Get, "/api/state");
        using var state = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = state.RootElement;
        Assert.Equal(new[] { "cpu", "gpu", "ram", "network", "battery", "thermal" },
                     root.GetProperty("rows").EnumerateArray().Select(r => r.GetProperty("id").GetString()));
        Assert.Equal(1, root.GetProperty("refreshInterval").GetDouble());
        Assert.Equal(100, root.GetProperty("networkScaleMbps").GetDouble());
        Assert.False(root.GetProperty("isPinned").GetBoolean());
        var first = root.GetProperty("rows")[0];
        Assert.Equal(JsonValueKind.Null, first.GetProperty("accentIndex").ValueKind);
        Assert.Equal(0, first.GetProperty("litCount").GetInt32());
    }

    [Fact]
    public async Task AppliesValidSettings()
    {
        var response = await Send(HttpMethod.Post, "/api/settings",
                                  """{"refreshInterval":2,"networkScaleMbps":1000,"isPinned":true}""");
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal((2d, 1000d, true),
                     (_settings.RefreshInterval, _settings.NetworkScaleMbps, _settings.IsPinned));
        Assert.True(_host.Pinned);
    }

    [Theory]
    [InlineData("""{"refreshInterval":3}""")]
    [InlineData("""{"refreshInterval":2,"networkScaleMbps":5}""")]
    [InlineData("""{"isPinned":"yes"}""")]
    [InlineData("[]")]
    [InlineData("nonsense")]
    public async Task RejectsInvalidSettings(string body)
    {
        var response = await Send(HttpMethod.Post, "/api/settings", body);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal((1d, 100d, false),
                     (_settings.RefreshInterval, _settings.NetworkScaleMbps, _settings.IsPinned));
        Assert.Null(_host.Pinned);
    }

    [Fact]
    public async Task ForwardsWindowAndQuitRequests()
    {
        await Send(HttpMethod.Post, "/api/window/close");
        await Send(HttpMethod.Post, "/api/quit-request");
        Assert.Equal((1, 1), (_host.Closed, _host.Quit));
    }

    [Fact]
    public async Task FallsBackWhenPortBusy()
    {
        var busy = new TcpListener(IPAddress.Loopback, 0);
        busy.Start();
        try
        {
            var port = ((IPEndPoint)busy.LocalEndpoint).Port;
            await using var other = await DetailServer.StartAsync(port, _sampling, _settings, _host);
            Assert.NotEqual(port, other.Port);
            Assert.NotEqual(_server.Token, other.Token);
        }
        finally { busy.Stop(); }
    }
}
