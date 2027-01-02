using System.ComponentModel;
using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ProjectV.ModuleSdk;

namespace ProjectV.Modules.Discord;

/// <summary>Voice channels and the microphone. Also the stream and the camera. It neither reads nor sends messages.</summary>
[McpServerToolType]
public sealed class DiscordTools(DiscordClient discord, IWindows windows)
{
    private const int MostChannels = 60;

    [McpServerTool(Name = "discord_connect"), Description("Gives V access to Discord, or renews it. The first time it needs the Client ID of the user's own application. The user then agrees in the window of Discord.")]
    public Task<CallToolResult> Connect([Description("Client ID from the panel of Discord, 17 to 20 digits. Leave it out to renew the access.")] string? clientId = null, CancellationToken cancellationToken = default) => RunAsync(async () =>
    {
        clientId = string.IsNullOrWhiteSpace(clientId) ? null : clientId.Trim();
        if (clientId is not null && (clientId.Length is < 17 or > 20 || !clientId.All(char.IsAsciiDigit)))
            return ToolResult.Error("The Client ID has 17 to 20 digits. It is in the panel of Discord, on the page OAuth2.");
        await discord.ConnectAsync(clientId, cancellationToken);
        return ToolResult.Success("V has access to Discord now." + (discord.Allows(DiscordAccount.ScreenScope) ? "" : " Discord did not allow to share the screen.")
            + (discord.Allows(DiscordAccount.CameraScope) ? "" : " Discord did not allow to use the camera."));
    });

    [McpServerTool(Name = "discord_status"), Description("Tells in which voice channel of Discord the user is and whether the microphone is muted.")]
    public Task<CallToolResult> Status(CancellationToken cancellationToken) => RunAsync(async () =>
    {
        var channel = await discord.CurrentAsync(cancellationToken);
        var settings = await discord.SettingsAsync(cancellationToken);
        return ToolResult.Success($"{(channel is { } now ? $"In the voice channel {now.Name}." : "In no voice channel.")} The microphone is {(settings.Muted ? "muted" : "on")}, the sound is {(settings.Deaf ? "off" : "on")}. "
            + $"Volume of the microphone {settings.Input.Volume}%, of the others {settings.Output.Volume}%. Noise suppression is {(settings.NoiseSuppression ? "on" : "off")}."
            + Shown("The user shares the screen.", await discord.IsOnAsync(Shared.Screen, cancellationToken)) + Shown("The camera is on.", await discord.IsOnAsync(Shared.Camera, cancellationToken)));

        static string Shown(string text, bool? on) => on == true ? " " + text : "";
    });

    [McpServerTool(Name = "discord_channels"), Description("Lists the voice channels of Discord that the user can join. Use it when the user asks about them or when discord_join does not know the channel.")]
    public Task<CallToolResult> Channels([Description("Name of one server. Leave it out for all of them.")] string? server = null, CancellationToken cancellationToken = default) => RunAsync(async () =>
    {
        var all = (await discord.ChannelsAsync(cancellationToken)).Where(c => Plain(c.Server).Contains(Plain(server ?? ""))).ToList();
        if (all.Count > MostChannels && string.IsNullOrWhiteSpace(server))
            return ToolResult.Success($"There are {all.Count} voice channels, too many for one list. Ask for one server:\n" + string.Join('\n', all.GroupBy(c => c.Server).Select(s => $"{s.Key}: {s.Count()}")));
        return ToolResult.Success(all.Count == 0 ? "There are no voice channels." : string.Join('\n', all.Take(MostChannels).Select(c => $"{c.Name} (server {c.Server})"))
            + (all.Count > MostChannels ? $"\nand {all.Count - MostChannels} more" : ""));
    });

    [McpServerTool(Name = "discord_join"), Description("Joins a voice channel of Discord, also when the user is in another one.")]
    public Task<CallToolResult> Join(
        [Description("Name of the voice channel, in its base form")] string channel,
        [Description("Name of the server. Only when the user says it.")] string? server = null, CancellationToken cancellationToken = default) => RunAsync(async () =>
    {
        var wanted = Find(await discord.ChannelsAsync(cancellationToken), channel, server);
        if (wanted.Count == 0)
            return ToolResult.Error($"There is no voice channel {channel}. discord_channels tells which there are.");
        if (wanted.Count > 1)
            return ToolResult.Error("Several voice channels have such a name. Look at discord_channels and ask the user which server they mean.");

        var before = await discord.CurrentAsync(cancellationToken);
        if (before?.Id == wanted[0].Id)
            return ToolResult.Success($"Already in the channel {wanted[0].Name}.");
        await discord.SelectAsync(wanted[0].Id, cancellationToken);
        return ToolResult.Undoable($"Joined the channel {wanted[0].Name}.", new { what = Channel, value = before?.Id });
    });

    [McpServerTool(Name = "discord_leave"), Description("Leaves the voice channel of Discord, so it ends the call. Discord itself stays open.")]
    public Task<CallToolResult> Leave(CancellationToken cancellationToken) => RunAsync(async () =>
    {
        if (await discord.CurrentAsync(cancellationToken) is not { } before)
            return ToolResult.Success("The user is in no voice channel.");
        await discord.SelectAsync(null, cancellationToken);
        return ToolResult.Undoable($"Left the channel {before.Name}.", new { what = Channel, value = before.Id });
    });

    private const string Channel = "channel", Input = "input", Output = "output", PersonVolume = "person", Noise = "noise", InputDevice = "inputDevice", OutputDevice = "outputDevice";

    [McpServerTool(Name = "discord_restore"), Description("Used only by undo: brings back the channel or the setting from before.")]
    public Task<CallToolResult> Restore(
        [Description("What to bring back")] string what, [Description("The value from before")] string? value = null,
        [Description("Id of the person whose volume it is")] string? person = null, CancellationToken cancellationToken = default) => RunAsync(async () =>
    {
        if (what == Channel)
            await discord.SelectAsync(value, cancellationToken);
        else if (what == PersonVolume && person is not null && int.TryParse(value, out var volume))
            await discord.SetPersonAsync(person, volume, cancellationToken);
        else if (value is null || what is Input or Output && !int.TryParse(value, out _) || Change(what, value) is not { } change)
            return ToolResult.Error("There is nothing to bring back.");
        else
            await discord.ChangeAsync(change, cancellationToken);
        return ToolResult.Success("It is as it was before.");
    });

    private static JsonObject? Change(string what, string value) => what switch
    {
        Input or Output => new() { [what] = new JsonObject { ["volume"] = int.Parse(value, CultureInfo.InvariantCulture) } },
        InputDevice => new() { [Input] = new JsonObject { ["device_id"] = value } },
        OutputDevice => new() { [Output] = new JsonObject { ["device_id"] = value } },
        Noise => new() { ["noise_suppression"] = value == On },
        _ => null,
    };

    [McpServerTool(Name = "discord_mute"), Description("Mutes the microphone of the user in Discord, so that the others do not hear them.")]
    public Task<CallToolResult> Mute(CancellationToken cancellationToken) => SwitchAsync("mute", s => s.Muted, true, "The microphone is muted.", cancellationToken);

    [McpServerTool(Name = "discord_unmute"), Description("Turns the microphone of the user in Discord back on.")]
    public Task<CallToolResult> Unmute(CancellationToken cancellationToken) => SwitchAsync("mute", s => s.Muted, false, "The microphone is on.", cancellationToken);

    [McpServerTool(Name = "discord_deafen"), Description("Turns off the sound of Discord, so the user does not hear the others. Discord then mutes the microphone too.")]
    public Task<CallToolResult> Deafen(CancellationToken cancellationToken) => SwitchAsync("deaf", s => s.Deaf, true, "The sound of Discord is off.", cancellationToken);

    [McpServerTool(Name = "discord_undeafen"), Description("Turns the sound of Discord back on.")]
    public Task<CallToolResult> Undeafen(CancellationToken cancellationToken) => SwitchAsync("deaf", s => s.Deaf, false, "The sound of Discord is on.", cancellationToken);

    private Task<CallToolResult> SwitchAsync(string setting, Func<VoiceSettings, bool> read, bool wanted, string done, CancellationToken cancellationToken) => RunAsync(async () =>
    {
        if (read(await discord.SettingsAsync(cancellationToken)) == wanted)
            return ToolResult.Success($"Already so: {done}");
        await discord.ChangeAsync(new() { [setting] = wanted }, cancellationToken);
        return ToolResult.Undoable(done, new { });
    });

    [McpServerTool(Name = "discord_volume"), Description("Sets how loud the others are in Discord: all of them, or one person from the channel. Music and games keep their volume. Give percent or change, not both.")]
    public Task<CallToolResult> Volume(
        [Description("Name of one person, in its base form. Leave it out for everybody.")] string? person = null,
        [Description("Volume from 0 to 200. 100 is normal, 0 is silence.")] int? percent = null,
        [Description("Louder or quieter by this much. Use 20 or -20 when the user only says louder or quieter.")] int? change = null, CancellationToken cancellationToken = default) => RunAsync(async () =>
    {
        if (Wrong(percent, change, 200) is { } problem)
            return ToolResult.Error(problem);
        if (string.IsNullOrWhiteSpace(person))
            return await SetAsync(Output, (await discord.SettingsAsync(cancellationToken)).Output.Volume, percent, change, 200, cancellationToken);

        var people = await discord.PeopleAsync(cancellationToken);
        var found = Best(people, p => p.Names, person);
        if (found.Count != 1)
            return ToolResult.Error(people.Count == 0 ? "The user is in no voice channel, so there is nobody to change." : found.Count == 0 ? $"There is no {person} in the channel." : $"Several people in the channel fit {person}.");
        var (one, target) = (found[0], percent ?? Math.Clamp(found[0].Volume + change!.Value, 0, 200));
        if (target == one.Volume)
            return ToolResult.Success($"The volume of {person} already is {target}%.");
        await discord.SetPersonAsync(one.Id, target, cancellationToken);
        return ToolResult.Undoable($"The volume of {person} changed from {one.Volume}% to {target}%.", new { what = PersonVolume, value = $"{one.Volume}", person = one.Id });
    });

    [McpServerTool(Name = "discord_microphone_volume"), Description("Sets how loud the microphone of the user is in Discord. Give percent or change, not both.")]
    public Task<CallToolResult> MicrophoneVolume(
        [Description("Volume from 0 to 100")] int? percent = null,
        [Description("Louder or quieter by this much. Use 20 or -20 when the user only says louder or quieter.")] int? change = null, CancellationToken cancellationToken = default) => RunAsync(async () =>
        Wrong(percent, change, 100) is { } problem ? ToolResult.Error(problem)
            : await SetAsync(Input, (await discord.SettingsAsync(cancellationToken)).Input.Volume, percent, change, 100, cancellationToken));

    private static string? Wrong(int? percent, int? change, int most) =>
        percent is null == change is null ? "Give either percent or change." : percent < 0 || percent > most ? $"The volume must be from 0 to {most}." : null;

    private async Task<CallToolResult> SetAsync(string what, int before, int? percent, int? change, int most, CancellationToken cancellationToken)
    {
        var target = percent ?? Math.Clamp(before + change!.Value, 0, most);
        if (target == before)
            return ToolResult.Success($"The volume already is {before}%.");
        await discord.ChangeAsync(Change(what, $"{target}")!, cancellationToken);
        return ToolResult.Undoable($"Volume changed from {before}% to {target}%.", new { what, value = $"{before}" });
    }

    private const string On = "włączone", Off = "wyłączone";

    [McpServerTool(Name = "discord_noise"), Description("Switches the noise suppression of the microphone in Discord.")]
    public Task<CallToolResult> SuppressNoise([Description($"\"{On}\" or \"{Off}\"")] string state, CancellationToken cancellationToken = default) => RunAsync(async () =>
    {
        if (state is not (On or Off))
            return ToolResult.Error($"The state must be \"{On}\" or \"{Off}\".");
        if ((await discord.SettingsAsync(cancellationToken)).NoiseSuppression == (state == On))
            return ToolResult.Success("It already is so.");
        await discord.ChangeAsync(Change(Noise, state)!, cancellationToken);
        return ToolResult.Undoable(state == On ? "Noise suppression is on." : "Noise suppression is off.", new { what = Noise, value = state == On ? Off : On });
    });

    private const string Microphone = "mikrofon", Speakers = "głośniki";

    [McpServerTool(Name = "discord_device"), Description("Chooses the microphone or the speakers and headphones that Discord uses. Other programs keep theirs.")]
    public Task<CallToolResult> UseDevice(
        [Description($"\"{Microphone}\", or \"{Speakers}\" also for headphones")] string kind,
        [Description("A part of its name. \"?\" only tells which there are.")] string name, CancellationToken cancellationToken = default) => RunAsync(async () =>
    {
        if (kind is not (Microphone or Speakers))
            return ToolResult.Error($"The kind must be \"{Microphone}\" or \"{Speakers}\".");
        var settings = await discord.SettingsAsync(cancellationToken);
        var sound = kind == Microphone ? settings.Input : settings.Output;
        var found = Best(sound.Devices, d => [d.Name], name);
        if (found.Count != 1)
            return ToolResult.Error($"{(found.Count == 0 ? "No such device" : "Several devices fit")}. There are: {string.Join("; ", sound.Devices.Select(d => d.Name))}.");
        if (found[0].Id == sound.DeviceId)
            return ToolResult.Success($"Discord already uses {found[0].Name}.");
        var what = kind == Microphone ? InputDevice : OutputDevice;
        await discord.ChangeAsync(Change(what, found[0].Id)!, cancellationToken);
        return ToolResult.Undoable($"Discord uses {found[0].Name} now.", new { what, value = sound.DeviceId });
    });

    [McpServerTool(Name = "discord_share"), Description("Shows the window of one open program to the others in the voice channel, as a stream. It never shows the whole screen.")]
    public Task<CallToolResult> Share(
        [Description("Name of the program, in its base form")] string program,
        [Description("Name of the voice channel where the user is now. Look at discord_status first.")] string channel, CancellationToken cancellationToken = default) => RunAsync(async () =>
    {
        var (window, _, problem) = await ToShareAsync(program, channel, cancellationToken);
        if (problem is not null)
            return ToolResult.Error(problem);
        return await discord.SwitchAsync(Shared.Screen, true, window!.Process, cancellationToken)
            ? ToolResult.Undoable($"The others see the window of {window.Program} now.", new { })
            : ToolResult.Error("The user already shares something. First stop it with discord_share_stop.");
    });

    [McpServerTool(Name = "discord_share_look"), Description("Used only by the system: tells the user what discord_share would show and to whom.")]
    public Task<CallToolResult> LookAtShare([Description("Name of the program")] string program, [Description("Name of the voice channel")] string channel, CancellationToken cancellationToken = default) => RunAsync(async () =>
    {
        var (window, people, problem) = await ToShareAsync(program, channel, cancellationToken);
        if (problem is not null)
            return ToolResult.Error(problem);
        var title = string.Join(' ', window!.Title.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        title = title.Length > 80 ? title[..80] + "…" : title;
        return ToolResult.Preview($"Inni zobaczą okno „{title}” ({window.Program}). Osób na kanale razem z Tobą: {people}.", new { window.Process, people });
    });

    /// <summary>The channel comes with the call, because a standing consent is for one program in one channel.</summary>
    private async Task<(OpenWindow? Window, int People, string? Problem)> ToShareAsync(string program, string channel, CancellationToken cancellationToken)
    {
        if (await discord.CurrentAsync(cancellationToken) is not { } now)
            return (null, 0, "The user is in no voice channel, so nobody would see it.");
        if (Plain(channel).Length == 0 || !Plain(now.Name).Equals(Plain(channel)))
            return (null, 0, $"The user is in the channel \"{now.Name}\". Give exactly this name.");
        var found = Best(windows.Open(), w => w.Names, program);
        return found.Count switch
        {
            0 => (null, 0, $"{program} has no open window."),
            1 => (found[0], (await discord.PeopleAsync(cancellationToken)).Count, null),
            _ => (null, 0, $"{program} has several windows, and V cannot point to one of them. discord_share_choose lets the user choose it in Discord."),
        };
    }

    [McpServerTool(Name = "discord_share_choose"), Description("Opens the window of Discord in which the user chooses what to show to the others. Use it for the whole screen, or when the user does not name a program.")]
    public Task<CallToolResult> ChooseShare(CancellationToken cancellationToken) => RunAsync(async () =>
        await discord.CurrentAsync(cancellationToken) is null ? ToolResult.Error("The user is in no voice channel, so nobody would see it.")
            : await discord.SwitchAsync(Shared.Screen, true, null, cancellationToken) ? ToolResult.Undoable("The others see what the user has chosen.", new { })
            : ToolResult.Error("The user already shares something. First stop it with discord_share_stop."));

    [McpServerTool(Name = "discord_share_stop"), Description("Ends the stream: the others do not see the screen of the user any more.")]
    public Task<CallToolResult> StopShare(CancellationToken cancellationToken) => RunAsync(async () =>
        ToolResult.Success(await discord.SwitchAsync(Shared.Screen, false, null, cancellationToken) ? "The stream has ended." : "The user does not share anything."));

    [McpServerTool(Name = "discord_camera_on"), Description("Turns on the camera of the user, so the others in the voice channel see them.")]
    public Task<CallToolResult> CameraOn(CancellationToken cancellationToken) => RunAsync(async () =>
        await discord.CurrentAsync(cancellationToken) is null ? ToolResult.Error("The user is in no voice channel, so nobody would see it.")
            : await discord.SwitchAsync(Shared.Camera, true, null, cancellationToken) ? ToolResult.Undoable("The camera is on.", new { }) : ToolResult.Success("The camera already is on."));

    [McpServerTool(Name = "discord_camera_off"), Description("Turns off the camera of the user.")]
    public Task<CallToolResult> CameraOff(CancellationToken cancellationToken) => RunAsync(async () =>
        ToolResult.Success(await discord.SwitchAsync(Shared.Camera, false, null, cancellationToken) ? "The camera is off." : "The camera already is off."));

    private static List<VoiceChannel> Find(IReadOnlyList<VoiceChannel> all, string channel, string? server) =>
        Best([.. all.Where(c => Plain(c.Server).Contains(Plain(server ?? "")))], c => [c.Name], channel);

    /// <summary>The whole name counts more than a part of it. Emoji and marks around a name do not count.</summary>
    private static List<T> Best<T>(IReadOnlyList<T> all, Func<T, IEnumerable<string>> names, string wanted)
    {
        var name = Plain(wanted);
        if (name.Length == 0)
            return [];
        var exact = all.Where(x => names(x).Any(n => Plain(n) == name)).ToList();
        return exact.Count > 0 ? exact : [.. all.Where(x => names(x).Any(n => Plain(n).Contains(name)))];
    }

    private static string Plain(string text) => string.Concat(text.ToLowerInvariant().Replace('ł', 'l').Normalize(NormalizationForm.FormD).Where(char.IsLetterOrDigit)
        .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark));

    private static async Task<CallToolResult> RunAsync(Func<Task<CallToolResult>> work)
    {
        try
        {
            return await work();
        }
        catch (NotConnectedException)
        {
            return ToolResult.Error("V has no access to Discord now. The user has to say \"połącz Discorda\", the first time with the Client ID of their application from the panel of Discord. Do not do it unasked, because it opens a window.");
        }
        catch (SwitchException ex)
        {
            return ToolResult.Error(ex.Message);
        }
        catch (NotOpenException)
        {
            return ToolResult.NeedsFirst("Discord is not open.", "apps_open", new { name = "discord" });
        }
        catch (DiscordException ex)
        {
            return ToolResult.Error($"Discord refused: {ex.Message} ({ex.Code}).");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or HttpRequestException or InvalidDataException or System.Text.Json.JsonException)
        {
            return ToolResult.Error($"Discord did not answer: {ex.Message}");
        }
    }
}
