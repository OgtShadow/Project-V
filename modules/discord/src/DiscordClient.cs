using System.Text.Json.Nodes;

namespace ProjectV.Modules.Discord;

public sealed record VoiceChannel(string Id, string Name, string Server);

/// <param name="Names">The name on the server, the shown one and the one of the account.</param>
public sealed record Person(string Id, IReadOnlyList<string> Names, int Volume);

public sealed record Device(string Id, string Name);

/// <summary>The microphone or the speakers.</summary>
public sealed record Sound(int Volume, string DeviceId, IReadOnlyList<Device> Devices);

public sealed record VoiceSettings(bool Muted, bool Deaf, bool NoiseSuppression, Sound Input, Sound Output);

/// <summary>Something that the others in the channel can see. Discord does not describe these commands: https://docs.discord.food/topics/rpc</summary>
public sealed record Shared(string Switch, string Event, string Scope)
{
    public static readonly Shared Screen = new("TOGGLE_SCREENSHARE", "SCREENSHARE_STATE_UPDATE", DiscordAccount.ScreenScope);
    public static readonly Shared Camera = new("TOGGLE_VIDEO", "VIDEO_STATE_UPDATE", DiscordAccount.CameraScope);
}

public sealed class SwitchException(string message) : Exception(message);

/// <summary>V has no access to Discord, or Discord wants to ask the user again.</summary>
public sealed class NotConnectedException : Exception;

/// <summary>Discord is not open.</summary>
public sealed class NotOpenException : Exception;

/// <summary>What the module uses of Discord. The connection stays open, because Discord takes the changes of the microphone back when it ends.</summary>
/// <param name="prefix">Name of the pipe without its number.</param>
/// <param name="startLimit">How long a program that was just opened may take to be ready.</param>
/// <param name="switchLimit">How long the screen or the camera may take to start.</param>
public sealed class DiscordClient(DiscordAccount account, string prefix = "discord-ipc-", TimeSpan? startLimit = null, TimeSpan? switchLimit = null) : IAsyncDisposable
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

    /// <param name="only">The call makes sense only on this connection, so it is not repeated on a new one.</param>
    private async Task<JsonNode?> CallAsync(string command, JsonObject arguments, CancellationToken cancellationToken, string? about = null, DiscordPipe? only = null)
    {
        var client = account.ClientId ?? throw new NotConnectedException();
        await _turn.WaitAsync(cancellationToken);
        try
        {
            for (var again = false; ; again = true)
            {
                var fresh = _pipe is not { IsOpen: true };
                if (only is not null && (fresh || _pipe != only))
                    throw new IOException("the connection ended, so nothing was changed");
                if (fresh)
                    await CloseAsync();
                var pipe = fresh ? await OpenAsync(client, wait: IsRunning(), mayAsk: false, cancellationToken) : _pipe!;
                try
                {
                    return await pipe.CallAsync(command, arguments.DeepClone().AsObject(), cancellationToken, about);
                }
                catch (Exception ex) when (ex is IOException or InvalidDataException or DiscordException { Code: 0 } && !fresh && !again && only is null)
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

    /// <summary>
    /// Discord only has switches for the screen and the camera, and tells their state in events.
    /// Nothing is switched when the state is not known, because that could turn on what should be off.
    /// </summary>
    /// <param name="wanted">What to wait for. Null takes the first state that comes.</param>
    /// <returns>Null when Discord did not say anything.</returns>
    private async Task<(bool On, int? Process, DiscordPipe Pipe)?> StateAsync(Shared what, bool? wanted, TimeSpan limit, CancellationToken cancellationToken)
    {
        var end = DateTime.UtcNow + limit;
        while (true)
        {
            if (_pipe is null || !_pipe.IsOpen || !_pipe.Subscribed.Contains(what.Event))
            {
                await CallAsync("SUBSCRIBE", [], cancellationToken, what.Event);
                _pipe!.Subscribed.Add(what.Event);
            }
            await CallAsync("GET_SELECTED_VOICE_CHANNEL", [], cancellationToken); // reads the events from before its answer
            (bool On, int? Process, DiscordPipe Pipe)? state = _pipe is { } pipe && pipe.Events.GetValueOrDefault(what.Event) is { } data && (bool?)data["active"] is { } on
                ? (on, (int?)data["pid"], pipe) : null;
            if (state is not null && (wanted is null || state.Value.On == wanted) || DateTime.UtcNow > end)
                return state;
            await Task.Delay(100, cancellationToken);
        }
    }

    public async Task<bool?> IsOnAsync(Shared what, CancellationToken cancellationToken) =>
        Allows(what.Scope) ? (await StateAsync(what, null, TimeSpan.FromSeconds(1), cancellationToken))?.On : null;

    /// <param name="process">Shows only a window of this program. Null lets the user choose in Discord.</param>
    /// <returns>False when it already was so.</returns>
    /// <exception cref="SwitchException">The state is unknown, or it did not change.</exception>
    public async Task<bool> SwitchAsync(Shared what, bool on, int? process, CancellationToken cancellationToken)
    {
        await CurrentAsync(cancellationToken); // logs in, so that it is known what Discord allows
        if (!Allows(what.Scope))
            throw new SwitchException("Discord did not allow V to do this. The user can say \"połącz Discorda\" to ask again.");
        if (await StateAsync(what, null, TimeSpan.FromSeconds(3), cancellationToken) is not { } before)
            throw new SwitchException("Discord does not tell whether it is on now, so nothing was changed.");
        if (before.On == on)
            return false;
        await CallAsync(what.Switch, process is { } id ? new() { ["pid"] = id } : [], cancellationToken, only: before.Pipe);
        var after = await StateAsync(what, on, switchLimit ?? TimeSpan.FromSeconds(process is null && on ? 60 : 10), cancellationToken);
        if (after?.On != on)
            throw new SwitchException(process is null && on ? "Nothing was chosen in Discord." : "Discord did not change it.");
        // Another window than the user agreed to must not stay visible.
        if (process is not null && after.Value.Process is { } shown && shown != process)
        {
            await CallAsync(what.Switch, [], cancellationToken, only: after.Value.Pipe);
            throw new SwitchException("Discord started to show another program, so V stopped it.");
        }
        return true;
    }

    public async ValueTask DisposeAsync()
    {
        await CloseAsync();
        _turn.Dispose();
    }
}
