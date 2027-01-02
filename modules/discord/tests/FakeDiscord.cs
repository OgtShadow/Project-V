using System.Buffers.Binary;
using System.IO.Pipes;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Web;

namespace ProjectV.Modules.Discord.Tests;

/// <summary>Talks like the Discord program, over a real pipe, and gives keys like its server.</summary>
internal sealed class FakeDiscord : HttpMessageHandler
{
    private readonly CancellationTokenSource _stop = new();
    private Task _work = Task.CompletedTask;
    private NamedPipeServerStream? _server;

    public string Prefix { get; } = $"v-test-{Guid.NewGuid():N}-";
    public List<string> Commands { get; } = [];
    public List<Dictionary<string, string?>> TokenRequests { get; } = [];
    public string? Channel { get; set; }
    public bool Muted { get; set; }

    /// <summary>The user has agreed before, so the quiet question is enough.</summary>
    public bool Agreed { get; set; }
    public string Key { get; set; } = "key";
    public bool Refuses { get; set; }

    public void Open() => _work = Task.Run(ServeAsync);

    public void Break() => _server?.Dispose();

    private async Task ServeAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            await using var server = _server = new NamedPipeServerStream(Prefix + "0", PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
            try
            {
                await server.WaitForConnectionAsync(_stop.Token);
                var loggedIn = false;
                await ReadAsync(server);
                await WriteAsync(server, 1, new JsonObject { ["cmd"] = "DISPATCH", ["evt"] = "READY" });
                while (true)
                {
                    var (_, asked) = await ReadAsync(server);
                    var command = (string)asked["cmd"]!;
                    Commands.Add(command);
                    await WriteAsync(server, 3, new JsonObject { ["beat"] = 1 }); // a ping in the middle
                    Assert.Equal(4, (await ReadAsync(server)).Kind);
                    var arguments = asked["args"]!;
                    if (command == "AUTHENTICATE")
                        loggedIn = (string?)arguments["access_token"] == Key;
                    var answer = command == "AUTHORIZE" ? Authorize(arguments) : loggedIn ? Answer(command, arguments) : Error(4006, "Not authenticated");
                    answer["nonce"] = (string)asked["nonce"]!;
                    await WriteAsync(server, 1, answer);
                }
            }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException or OperationCanceledException)
            {
            }
        }
    }

    private JsonObject Authorize(JsonNode arguments)
    {
        if (Refuses || (string?)arguments["prompt"] == "none" && !Agreed)
            return Error(5000, "User cancelled");
        Agreed = true;
        return new() { ["data"] = new JsonObject { ["code"] = (string)arguments["code_challenge"]! } };
    }

    private JsonObject Answer(string command, JsonNode arguments)
    {
        switch (command)
        {
            case "SELECT_VOICE_CHANNEL": Channel = (string?)arguments["channel_id"]; break;
            case "SET_VOICE_SETTINGS": Muted = (bool)arguments["mute"]!; break;
        }
        JsonNode? data = command switch
        {
            "GET_GUILDS" => JsonNode.Parse("""{"guilds":[{"id":"1","name":"Gracze"},{"id":"2","name":"Praca"}]}"""),
            "GET_CHANNELS" => JsonNode.Parse((string?)arguments["guild_id"] == "1"
                ? """{"channels":[{"id":"10","name":"tekst","type":0},{"id":"11","name":"🎮 Ogólny","type":2},{"id":"12","name":"Factorio nocą","type":2}]}"""
                : """{"channels":[{"id":"21","name":"Ogólny","type":2}]}"""),
            "GET_SELECTED_VOICE_CHANNEL" => Channel is null ? null : new JsonObject { ["id"] = Channel, ["name"] = "kanał " + Channel },
            "GET_VOICE_SETTINGS" => new JsonObject { ["mute"] = Muted },
            _ => new JsonObject(),
        };
        return new() { ["data"] = data };
    }

    private static JsonObject Error(int code, string message) => new() { ["evt"] = "ERROR", ["data"] = new JsonObject { ["code"] = code, ["message"] = message } };

    private static async Task<(int Kind, JsonNode Content)> ReadAsync(Stream stream)
    {
        var head = new byte[8];
        await stream.ReadExactlyAsync(head);
        var body = new byte[BinaryPrimitives.ReadInt32LittleEndian(head.AsSpan(4))];
        await stream.ReadExactlyAsync(body);
        return (BinaryPrimitives.ReadInt32LittleEndian(head), JsonNode.Parse(body)!);
    }

    private static async Task WriteAsync(Stream stream, int kind, JsonNode content)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(content);
        var head = new byte[8];
        BinaryPrimitives.WriteInt32LittleEndian(head, kind);
        BinaryPrimitives.WriteInt32LittleEndian(head.AsSpan(4), body.Length);
        await stream.WriteAsync(head);
        await stream.WriteAsync(body);
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Assert.Equal("https://discord.com/api/oauth2/token", request.RequestUri!.ToString());
        var form = HttpUtility.ParseQueryString(await request.Content!.ReadAsStringAsync(cancellationToken));
        TokenRequests.Add(form.AllKeys.ToDictionary(k => k!, k => form[k]));
        return new(HttpStatusCode.OK) { Content = new StringContent($$"""{"access_token":"{{Key}}","expires_in":604800}""") };
    }

    protected override void Dispose(bool disposing)
    {
        _stop.Cancel();
        Break();
        _work.Wait(5000);
        base.Dispose(disposing);
    }
}
