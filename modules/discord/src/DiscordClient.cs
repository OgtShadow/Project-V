using System.Text.Json.Nodes;

namespace ProjectV.Modules.Discord;

public sealed record VoiceChannel(string Id, string Name, string Server);

/// <param name="Names">The name on the server, the shown one and the one of the account.</param>
public sealed record Person(string Id, IReadOnlyList<string> Names, int Volume);

public sealed record Device(string Id, string Name);

/// <summary>The microphone or the speakers.</summary>
public sealed record Sound(int Volume, string DeviceId, IReadOnlyList<Device> Devices);

public sealed record VoiceSettings(bool Muted, bool Deaf, bool NoiseSuppression, Sound Input, Sound Output);

/// <summary>V has no access to Discord, or Discord wants to ask the user again.</summary>
public sealed class NotConnectedException : Exception;

/// <summary>Discord is not open.</summary>
public sealed class NotOpenException : Exception;

/// <summary>What the module uses of Discord. The connection stays open, because Discord takes the changes of the microphone back when it ends.</summary>
/// <param name="prefix">Name of the pipe without its number.</param>
/// <param name="startLimit">How long a program that was just opened may take to be ready.</param>
public sealed class DiscordClient(DiscordAccount account, string prefix = "discord-ipc-", TimeSpan? startLimit = null) : IAsyncDisposable
{
    private const int Voice = 2; // kind of a channel

    private readonly SemaphoreSlim _turn = new(1);
    private DiscordPipe? _pipe;

    public bool Allows(string scope) => account.Granted.Contains(scope);

    /// <summary>Remembers the application only when Discord accepts it.</summary>
    /// <param name="clientId">Null means the one from before.</param>
    public async Task ConnectAsync(string? clientId, CancellationToken cancellationToken)
    {
        clientId ??= account.ClientId ?? throw new NotConnectedException();
        await _turn.WaitAsync(cancellationToken);
        try
        {
            await CloseAsync();
            await OpenAsync(clientId, wait: IsRunning(), mayAsk: true, cancellationToken);
            account.ClientId = clientId;
        }
        finally
        {
            _turn.Release();
        }
    }

    /// <param name="wait">Discord may be starting, so it gets a moment.</param>
    private async Task<DiscordPipe> OpenAsync(string clientId, bool wait, bool mayAsk, CancellationToken cancellationToken)
    {
        var end = DateTime.UtcNow + (startLimit ?? TimeSpan.FromSeconds(20));
        while (true)
        {
            if (await DiscordPipe.OpenAsync(prefix, clientId, cancellationToken) is { } pipe)
            {
                try
                {
                    await account.LogInAsync(pipe, clientId, mayAsk, cancellationToken);
                    return _pipe = pipe;
                }
                catch
                {
                    await pipe.DisposeAsync();
                    throw;
                }
            }

            if (!wait || DateTime.UtcNow > end)
                throw new NotOpenException();
            await Task.Delay(500, cancellationToken);
        }
    }

    private async Task<JsonNode?> CallAsync(string command, JsonObject arguments, CancellationToken cancellationToken)
    {
        var client = account.ClientId ?? throw new NotConnectedException();
        await _turn.WaitAsync(cancellationToken);
        try
        {
            for (var again = false; ; again = true)
            {
                var fresh = _pipe is not { IsOpen: true };
                if (fresh)
                    await CloseAsync();
                var pipe = fresh ? await OpenAsync(client, wait: IsRunning(), mayAsk: false, cancellationToken) : _pipe!;
                try
                {
                    return await pipe.CallAsync(command, arguments.DeepClone().AsObject(), cancellationToken);
                }
                catch (Exception ex) when (ex is IOException or InvalidDataException or DiscordException { Code: 0 } && !fresh && !again)
                {
                    await CloseAsync(); // Discord was closed or restarted in the meantime
                }
                catch (Exception ex) when (ex is not DiscordException)
                {
                    await CloseAsync(); // an answer that comes late must not be taken for the next one
                    throw;
                }
            }
        }
        finally
        {
            _turn.Release();
        }
    }

    private static bool IsRunning()
    {
        var found = System.Diagnostics.Process.GetProcessesByName("Discord");
        foreach (var process in found)
            process.Dispose();
        return found.Length > 0;
    }

    private async Task CloseAsync()
    {
        if (_pipe is { } old)
            await old.DisposeAsync();
        _pipe = null;
    }

    /// <summary>All voice channels of all servers of the user.</summary>
    public async Task<IReadOnlyList<VoiceChannel>> ChannelsAsync(CancellationToken cancellationToken)
    {
        var all = new List<VoiceChannel>();
        foreach (var server in (await CallAsync("GET_GUILDS", [], cancellationToken))?["guilds"]?.AsArray() ?? [])
        {
            var channels = (await CallAsync("GET_CHANNELS", new() { ["guild_id"] = (string?)server!["id"] }, cancellationToken))?["channels"]?.AsArray() ?? [];
            all.AddRange(channels.Where(c => (int?)c!["type"] == Voice).Select(c => new VoiceChannel((string)c!["id"]!, (string?)c["name"] ?? "", (string?)server["name"] ?? "")));
        }
        return all;
    }

    /// <returns>Null when the user is in no voice channel.</returns>
    public async Task<(string Id, string Name)?> CurrentAsync(CancellationToken cancellationToken) =>
        await CallAsync("GET_SELECTED_VOICE_CHANNEL", [], cancellationToken) is JsonObject channel && (string?)channel["id"] is { } id ? (id, (string?)channel["name"] ?? "") : null;

    /// <param name="channel">Null leaves the current one.</param>
    public Task SelectAsync(string? channel, CancellationToken cancellationToken) =>
        CallAsync("SELECT_VOICE_CHANNEL", new() { ["channel_id"] = channel, ["force"] = true }, cancellationToken);

    /// <summary>Who is in the channel of the user.</summary>
    public async Task<IReadOnlyList<Person>> PeopleAsync(CancellationToken cancellationToken) =>
        [.. ((await CallAsync("GET_SELECTED_VOICE_CHANNEL", [], cancellationToken))?["voice_states"]?.AsArray() ?? []).Select(s => new Person(
            (string)s!["user"]!["id"]!, [.. new[] { s["nick"], s["user"]!["global_name"], s["user"]!["username"] }.Select(n => (string?)n).OfType<string>()], Round(s["volume"])))];

    public async Task<VoiceSettings> SettingsAsync(CancellationToken cancellationToken)
    {
        var settings = await CallAsync("GET_VOICE_SETTINGS", [], cancellationToken);
        return new((bool?)settings?["mute"] ?? false, (bool?)settings?["deaf"] ?? false, (bool?)settings?["noise_suppression"] ?? false, Read("input"), Read("output"));

        Sound Read(string kind) => new(Round(settings?[kind]?["volume"]), (string?)settings?[kind]?["device_id"] ?? "",
            [.. (settings?[kind]?["available_devices"]?.AsArray() ?? []).Select(d => new Device((string?)d!["id"] ?? "", (string?)d["name"] ?? ""))]);
    }

    private static int Round(JsonNode? volume) => (int)Math.Round((double?)volume ?? 100);

    /// <param name="changes">Only what should change.</param>
    public Task ChangeAsync(JsonObject changes, CancellationToken cancellationToken) => CallAsync("SET_VOICE_SETTINGS", changes, cancellationToken);

    /// <summary>Changes how loud somebody is for the user. The others hear them as before.</summary>
    public Task SetPersonAsync(string id, int volume, CancellationToken cancellationToken) =>
        CallAsync("SET_USER_VOICE_SETTINGS", new() { ["user_id"] = id, ["volume"] = volume }, cancellationToken);

    public async ValueTask DisposeAsync()
    {
        await CloseAsync();
        _turn.Dispose();
    }
}
