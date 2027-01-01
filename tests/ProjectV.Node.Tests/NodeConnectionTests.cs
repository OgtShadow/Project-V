using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using ProjectV.Contracts;
using ProjectV.Core;
using ProjectV.ModuleHost;
using ProjectV.Node;

namespace ProjectV.Tests;

/// <summary>A real core and a real node with the sample module, connected over the local network interface.</summary>
public sealed class NodeConnectionTests : IAsyncLifetime
{
    private const string Token = "0123456789abcdef0123456789abcdef";

    private readonly string _folder = Directory.CreateTempSubdirectory("projectv-node-").FullName;
    private readonly string _url = $"http://127.0.0.1:{FreePort()}";
    private readonly StringWriter _output = new();
    private readonly CancellationTokenSource _stop = new();
    private readonly HttpClient _http = new();
    private ModuleRegistry _coreModules = null!;
    private ModuleRegistry _nodeModules = null!;
    private WebApplication _core = null!;
    private Task _node = null!;

    public async Task InitializeAsync()
    {
        _http.BaseAddress = new Uri(_url);
        _http.DefaultRequestHeaders.Authorization = new("Bearer", Token);
        Repository.CopySampleModule(Path.Combine(_folder, "modules", "sample"));
        _coreModules = await ModuleRegistry.LoadAsync(Path.Combine(_folder, "none"), RunsOn.Core);
        _nodeModules = await ModuleRegistry.LoadAsync(Path.Combine(_folder, "modules"), RunsOn.Desktop);

        // The node starts first, so it also has to wait for the core.
        _node = new NodeClient(new Uri(_url), Token, _nodeModules, TextWriter.Synchronized(_output)).RunAsync(_stop.Token);
        await StartCoreAsync();
        await WaitForNodeAsync();
    }

    public async Task DisposeAsync()
    {
        _stop.Cancel();
        await _node;
        await _core.StopAsync();
        await _core.DisposeAsync();
        await _nodeModules.DisposeAsync();
        await _coreModules.DisposeAsync();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_folder, recursive: true);
    }

    private async Task StartCoreAsync()
    {
        _core = CoreApp.Build(new(Token, Path.Combine(_folder, "data"), new Uri("http://127.0.0.1:9"), "none", false, 32768, _url), _coreModules);
        await _core.StartAsync();
    }

    private async Task WaitForNodeAsync()
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        while (!(await _http.GetFromJsonAsync<JsonElement>("/health", limit.Token)).GetProperty("node").GetBoolean())
            await Task.Delay(50, limit.Token);
    }

    private async Task<(HttpStatusCode Status, string State, string Text, string Id)> CallAsync(string path, object body)
    {
        using var response = await _http.PostAsJsonAsync(path, body);
        var outcome = await response.Content.ReadFromJsonAsync<JsonElement>();
        return (response.StatusCode, outcome.GetProperty("state").GetString()!, outcome.GetProperty("text").GetString()!,
            outcome.GetProperty("actionId").GetString()!);
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    [Fact]
    public async Task Tools_of_the_node_work_through_the_core_and_can_be_undone()
    {
        var modules = await _http.GetFromJsonAsync<JsonElement>("/modules");
        Assert.Equal("sample", modules.GetProperty("modules")[0].GetProperty("name").GetString());

        Assert.Equal((HttpStatusCode.OK, "done", "zażółć"), Without(await CallAsync("/tools/sample_echo", new { text = "zażółć" })));

        var set = await CallAsync("/tools/sample_set", new { value = "a" });
        Assert.Equal("a", (await CallAsync("/tools/sample_read", new { })).Text);
        Assert.Equal("done", (await CallAsync($"/undo/{set.Id}", new { })).State);
        Assert.Equal("", (await CallAsync("/tools/sample_read", new { })).Text);
    }

    [Fact]
    public async Task Action_waits_for_the_answer_of_the_user()
    {
        var asked = await CallAsync("/tools/sample_clear", new { reason = "test" });
        Assert.Equal((HttpStatusCode.Accepted, "waiting"), (asked.Status, asked.State));

        Assert.Equal("done", (await CallAsync($"/actions/{asked.Id}/decision", new { answer = "once" })).State);
        using var again = await _http.PostAsJsonAsync($"/actions/{asked.Id}/decision", new { answer = "once" });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task Node_comes_back_after_the_core_restarts()
    {
        await _core.StopAsync();
        await _core.DisposeAsync();
        await StartCoreAsync();
        await WaitForNodeAsync();

        Assert.Equal("a", (await CallAsync("/tools/sample_echo", new { text = "a" })).Text);
    }

    [Fact]
    public async Task Call_fails_with_a_clear_message_when_the_node_goes_away()
    {
        var slow = CallAsync("/tools/sample_wait", new { seconds = 60 });
        await Task.Delay(300);
        _stop.Cancel();

        var broken = await slow;
        Assert.Equal("failed", broken.State);
        Assert.Contains("zerwane", broken.Text);
        Assert.Contains("nie jest połączony", (await CallAsync("/tools/sample_echo", new { text = "a" })).Text);
    }

    [Fact]
    public async Task Slow_tool_does_not_hold_up_others()
    {
        var slow = CallAsync("/tools/sample_wait", new { seconds = 60 });
        var fast = CallAsync("/tools/sample_echo", new { text = "a" });

        Assert.Same(fast, await Task.WhenAny(slow, fast));
        Assert.Contains("2 s", (await slow).Text);
    }

    [Fact]
    public async Task Everything_except_health_needs_the_token()
    {
        var routes = _core.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Select(e => "/" + e.RoutePattern.RawText!.TrimStart('/')).Append("/missing").Distinct().ToList();
        Assert.Contains("/tools/{name}", routes);
        Assert.Contains(NodeProtocol.Path, routes);

        using var stranger = new HttpClient { BaseAddress = new Uri(_url) };
        stranger.DefaultRequestHeaders.Authorization = new("Bearer", Token + "x");
        foreach (var route in routes)
        {
            using var response = await stranger.GetAsync(route);
            Assert.Equal(route == "/health" ? HttpStatusCode.OK : HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }

    [Fact]
    public async Task Wrong_token_is_reported_once()
    {
        var output = new StringWriter();
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        await new NodeClient(new Uri(_url), "wrong", _nodeModules, output).RunAsync(stop.Token);

        Assert.Equal("Rdzeń odrzucił token. Próbuję dalej.", output.ToString().Trim());
    }

    [Fact]
    public async Task Token_is_never_sent_to_another_computer_without_encryption() =>
        await Assert.ThrowsAsync<ArgumentException>(() =>
            new NodeClient(new Uri("http://192.0.2.1:5780"), Token, _nodeModules, TextWriter.Null).RunAsync(default));

    private static (HttpStatusCode, string, string) Without((HttpStatusCode Status, string State, string Text, string Id) c) => (c.Status, c.State, c.Text);
}
