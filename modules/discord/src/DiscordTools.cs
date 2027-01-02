using System.ComponentModel;
using System.Globalization;
using System.Text;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ProjectV.ModuleSdk;

namespace ProjectV.Modules.Discord;

/// <summary>Voice channels and the microphone. It neither reads nor sends messages.</summary>
[McpServerToolType]
public sealed class DiscordTools(DiscordClient discord)
{
    private const int MostChannels = 60;

    [McpServerTool(Name = "discord_connect"), Description("Gives V access to Discord, or renews it. The first time it needs the Client ID of the user's own application. The user then agrees in the window of Discord.")]
    public Task<CallToolResult> Connect([Description("Client ID from the panel of Discord, 17 to 20 digits. Leave it out to renew the access.")] string? clientId = null, CancellationToken cancellationToken = default) => RunAsync(async () =>
    {
        clientId = string.IsNullOrWhiteSpace(clientId) ? null : clientId.Trim();
        if (clientId is not null && (clientId.Length is < 17 or > 20 || !clientId.All(char.IsAsciiDigit)))
            return ToolResult.Error("The Client ID has 17 to 20 digits. It is in the panel of Discord, on the page OAuth2.");
        await discord.ConnectAsync(clientId, cancellationToken);
        return ToolResult.Success("V has access to Discord now.");
    });

    [McpServerTool(Name = "discord_status"), Description("Tells in which voice channel of Discord the user is and whether the microphone is muted.")]
    public Task<CallToolResult> Status(CancellationToken cancellationToken) => RunAsync(async () =>
    {
        var channel = await discord.CurrentAsync(cancellationToken);
        var muted = await discord.IsMutedAsync(cancellationToken);
        return ToolResult.Success($"{(channel is { } now ? $"In the voice channel {now.Name}." : "In no voice channel.")} The microphone is {(muted ? "muted" : "on")}.");
    });

    [McpServerTool(Name = "discord_channels"), Description("Lists the voice channels of Discord that the user can join. Use it when the user asks about them or when discord_join does not know the channel.")]
    public Task<CallToolResult> Channels(CancellationToken cancellationToken) => RunAsync(async () =>
    {
        var all = await discord.ChannelsAsync(cancellationToken);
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
        return ToolResult.Undoable($"Joined the channel {wanted[0].Name}.", new { channelId = before?.Id });
    });

    [McpServerTool(Name = "discord_leave"), Description("Leaves the voice channel of Discord, so it ends the call. Discord itself stays open.")]
    public Task<CallToolResult> Leave(CancellationToken cancellationToken) => RunAsync(async () =>
    {
        if (await discord.CurrentAsync(cancellationToken) is not { } before)
            return ToolResult.Success("The user is in no voice channel.");
        await discord.SelectAsync(null, cancellationToken);
        return ToolResult.Undoable($"Left the channel {before.Name}.", new { channelId = before.Id });
    });

    [McpServerTool(Name = "discord_restore"), Description("Used only by undo: goes back to the voice channel from before.")]
    public Task<CallToolResult> Restore([Description("The channel from before. Empty when there was none.")] string? channelId = null, CancellationToken cancellationToken = default) => RunAsync(async () =>
    {
        await discord.SelectAsync(channelId, cancellationToken);
        return ToolResult.Success(channelId is null ? "Left the channel." : "Back in the previous channel.");
    });

    [McpServerTool(Name = "discord_mute"), Description("Mutes the microphone of the user in Discord.")]
    public Task<CallToolResult> Mute(CancellationToken cancellationToken) => SetMuteAsync(true, cancellationToken);

    [McpServerTool(Name = "discord_unmute"), Description("Turns the microphone of the user in Discord back on.")]
    public Task<CallToolResult> Unmute(CancellationToken cancellationToken) => SetMuteAsync(false, cancellationToken);

    private Task<CallToolResult> SetMuteAsync(bool mute, CancellationToken cancellationToken) => RunAsync(async () =>
    {
        if (await discord.IsMutedAsync(cancellationToken) == mute)
            return ToolResult.Success(mute ? "The microphone already is muted." : "The microphone already is on.");
        await discord.MuteAsync(mute, cancellationToken);
        return ToolResult.Undoable(mute ? "The microphone is muted." : "The microphone is on.", new { });
    });

    /// <summary>The whole name counts more than a part of it. Emoji and marks around a name do not count.</summary>
    private static List<VoiceChannel> Find(IReadOnlyList<VoiceChannel> all, string channel, string? server)
    {
        var (name, place) = (Plain(channel), Plain(server ?? ""));
        var there = all.Where(c => Plain(c.Server).Contains(place)).ToList();
        if (name.Length == 0)
            return [];
        var exact = there.Where(c => Plain(c.Name) == name).ToList();
        return exact.Count > 0 ? exact : there.Where(c => Plain(c.Name).Contains(name)).ToList();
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
