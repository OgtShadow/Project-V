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
    public JsonObject Settings { get; } = JsonNode.Parse("""
        {"mute":false,"deaf":false,"noise_suppression":true,
         "input":{"device_id":"m1","volume":49.8,"available_devices":[{"id":"m1","name":"Mikrofon (Solum)"},{"id":"m2","name":"Mikrofon (Kamera)"}]},
         "output":{"device_id":"s1","volume":100,"available_devices":[{"id":"s1","name":"Głośniki"},{"id":"s2","name":"Słuchawki"}]}}
        """)!.AsObject();
    public int Volume { get; private set; } = 100;

    /// <summary>Discord does not have to give what it does not describe.</summary>
    public bool OnlyBasic { get; set; }
    private JsonArray _scopes = [];

    /// <summary>The user has taken the access back in the settings of Discord.</summary>
    public bool TakenBack { get; set; }
    public string Key { get; set; } = "key";
    public bool Refuses { get; set; }

    /// <summary>What the others see, with the process that Discord tells.</summary>
    public Dictionary<Shared, int?> On { get; } = [];
    public bool Silent { get; set; }
    public bool Ignores { get; set; }
    public int? Shows { get; set; }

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
                    Shared? changed = command is "TOGGLE_SCREENSHARE" or "SUBSCRIBE" && Is(Shared.Screen) ? Shared.Screen : command is "TOGGLE_VIDEO" or "SUBSCRIBE" && Is(Shared.Camera) ? Shared.Camera : null;
                    bool Is(Shared shared) => command != "SUBSCRIBE" || (string?)asked["evt"] == shared.Event;
                    var answer = command == "AUTHORIZE" ? Authorize(arguments) : loggedIn ? Answer(command, arguments) : Error(4006, "Not authenticated");
                    answer["nonce"] = (string)asked["nonce"]!;
                    await WriteAsync(server, 1, answer);
                    if (changed is null || Silent)
                        continue;
                    if (command != "SUBSCRIBE" && !Ignores)
                        On[changed] = On.ContainsKey(changed) ? null : Shows ?? (int?)arguments["pid"] ?? 0;
                    if (On.GetValueOrDefault(changed) is null)
                        On.Remove(changed);
                    await WriteAsync(server, 1, new JsonObject { ["cmd"] = "DISPATCH", ["evt"] = changed.Event,
                        ["data"] = new JsonObject { ["active"] = On.ContainsKey(changed), ["pid"] = On.GetValueOrDefault(changed) } });
                }
            }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException or OperationCanceledException)
            {
            }
        }
    }

    private JsonObject Authorize(JsonNode arguments)
    {
        if (OnlyBasic && arguments["scopes"]!.AsArray().Count > 3)
            return Error(5000, "OAuth2 Error: invalid_scope");
        if (Refuses)
            return Error(5000, "User cancelled");
        _scopes = arguments["scopes"]!.DeepClone().AsArray();
        return new() { ["data"] = new JsonObject { ["code"] = (string)arguments["code_challenge"]! } };
    }

    private JsonObject Answer(string command, JsonNode arguments)
    {
        switch (command)
        {
            case "SELECT_VOICE_CHANNEL": Channel = (string?)arguments["channel_id"]; break;
            case "SET_VOICE_SETTINGS": Merge(Settings, arguments.AsObject()); break;
            case "SET_USER_VOICE_SETTINGS": Volume = (int)arguments["volume"]!; break;
        }
        JsonNode? data = command switch
        {
            "GET_GUILDS" => JsonNode.Parse("""{"guilds":[{"id":"1","name":"Gracze"},{"id":"2","name":"Praca"}]}"""),
            "GET_CHANNELS" => JsonNode.Parse((string?)arguments["guild_id"] == "1"
                ? """{"channels":[{"id":"10","name":"tekst","type":0},{"id":"11","name":"🎮 Ogólny","type":2},{"id":"12","name":"Factorio nocą","type":2}]}"""
                : """{"channels":[{"id":"21","name":"Ogólny","type":2}]}"""),
            "GET_SELECTED_VOICE_CHANNEL" => Channel is null ? null : new JsonObject { ["id"] = Channel, ["name"] = "kanał " + Channel,
                ["voice_states"] = new JsonArray(new JsonObject { ["nick"] = "Kuba 🎧", ["volume"] = Volume, ["user"] = new JsonObject { ["id"] = "7", ["username"] = "jakub99" } },
                    new JsonObject { ["nick"] = "Ola", ["volume"] = 100, ["user"] = new JsonObject { ["id"] = "8", ["username"] = "ola" } }) },
            "GET_VOICE_SETTINGS" => Settings.DeepClone(),
            "AUTHENTICATE" => new JsonObject { ["scopes"] = _scopes.DeepClone() },
            _ => new JsonObject(),
        };
        return new() { ["data"] = data };
    }

    private static void Merge(JsonObject into, JsonObject changes)
    {
        foreach (var (name, value) in changes)
        {
            if (value is JsonObject inner)
                Merge(into[name]!.AsObject(), inner);
            else
                into[name] = value?.DeepClone();
        }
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
        return form["grant_type"] == "refresh_token" && (TakenBack || form["refresh_token"] != "again")
            ? new(HttpStatusCode.BadRequest) { Content = new StringContent("""{"error":"invalid_grant"}""") }
            : new(HttpStatusCode.OK) { Content = new StringContent($$"""{"access_token":"{{Key}}","expires_in":604800,"refresh_token":"again"}""") };
    }

    protected override void Dispose(bool disposing)
    {
        _stop.Cancel();
        Break();
        _work.Wait(5000);
        base.Dispose(disposing);
    }
}
