using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ProjectV.ModuleSdk;

namespace ProjectV.Modules.Media;

/// <param name="startLimit">How long a program that was just opened may take to be ready.</param>
/// <param name="changeLimit">How long a command may take to be visible.</param>
[McpServerToolType]
public sealed class MediaTools(IPlayer player, TimeSpan? startLimit = null, TimeSpan? changeLimit = null)
{
    private readonly TimeSpan _startLimit = startLimit ?? TimeSpan.FromSeconds(12);
    private readonly TimeSpan _changeLimit = changeLimit ?? TimeSpan.FromSeconds(4);

    [McpServerTool(Name = "media_status"), Description("Tells which song is playing now and how loud it is. Use it also when the user asks what song this is: they mean the music in Spotify.")]
    public async Task<CallToolResult> Status()
    {
        if (await player.ReadAsync() is not { } state)
            return ToolResult.Success(player.IsOpen ? "Spotify is open but nothing is playing." : "Spotify is not open, so nothing is playing.");
        var volume = player.Volume is { } percent ? $" Volume {percent}%." : "";
        return ToolResult.Success($"{(state.Playing ? "Playing" : "Paused")}: {Name(state)}.{volume}");
    }

    [McpServerTool(Name = "media_play"), Description("Starts or resumes music in Spotify. Cannot choose a song, an artist or a playlist.")]
    public async Task<CallToolResult> Play(CancellationToken cancellationToken)
    {
        if (!player.IsOpen)
            return ToolResult.Error("Spotify is not open. Open the application spotify and then call media_play again.");
        if (await UntilAsync(s => s is not null, _startLimit, cancellationToken) is not { } state)
            return ToolResult.Error("Spotify is open but not ready. The user has to start some music there once.");
        if (state.Playing)
            return ToolResult.Success($"Already playing: {Name(state)}.");

        return await player.PlayAsync() && await UntilAsync(s => s is { Playing: true }, _changeLimit, cancellationToken) is { Playing: true } now
            ? ToolResult.Undoable($"Playing: {Name(now)}.", new { })
            : ToolResult.Error("Spotify did not start playing. Maybe no music is chosen there.");
    }

    [McpServerTool(Name = "media_pause"), Description("Pauses or stops the music in Spotify.")]
    public async Task<CallToolResult> Pause(CancellationToken cancellationToken)
    {
        if (await player.ReadAsync() is not { Playing: true })
            return ToolResult.Success("No music is playing.");
        return await player.PauseAsync() && await UntilAsync(s => s is not { Playing: true }, _changeLimit, cancellationToken) is not { Playing: true }
            ? ToolResult.Undoable("Paused.", new { })
            : ToolResult.Error("Spotify did not pause.");
    }

    [McpServerTool(Name = "media_next"), Description("Skips to the next song in Spotify.")]
    public Task<CallToolResult> Next(CancellationToken cancellationToken) => SkipAsync(player.NextAsync, back: false, cancellationToken);

    [McpServerTool(Name = "media_previous"), Description("Goes back to the previous song in Spotify.")]
    public Task<CallToolResult> Previous(CancellationToken cancellationToken) => SkipAsync(player.PreviousAsync, back: true, cancellationToken);

    [McpServerTool(Name = "media_restore"), Description("Used only by undo: brings back the volume or the song from before a change.")]
    public async Task<CallToolResult> Restore(
        [Description("Volume from before")] int? percent = null,
        [Description("Title of the song from before")] string? title = null,
        [Description("True when that song is the next one")] bool forward = false,
        CancellationToken cancellationToken = default)
    {
        if (percent is not null)
            return Volume(percent);
        if (await player.ReadAsync() is not { Track: { } track })
            return ToolResult.Error("Spotify is closed or nothing is chosen there.");
        if (track.Title == title)
            return ToolResult.Success($"Already on: {track}.");

        return await MoveAsync(forward ? player.NextAsync : player.PreviousAsync, track, back: !forward, cancellationToken) is { Track: { } now } && now.Title == title
            ? ToolResult.Success($"Back to: {now}.")
            : ToolResult.Error($"The song {title} is not next to the current one any more.");
    }

    [McpServerTool(Name = "media_volume"), Description("Sets how loud the music in Spotify is. Other programs keep their volume. Give percent or change, not both.")]
    public CallToolResult Volume(
        [Description("Volume from 0 to 100. 0 is silence.")] int? percent = null,
        [Description("Louder or quieter by this much, e.g. 20 or -20. Use 20 when the user only says louder or quieter.")] int? change = null)
    {
        if (percent is null == change is null)
            return ToolResult.Error("Give either percent or change.");
        if (percent is < 0 or > 100)
            return ToolResult.Error("The volume must be from 0 to 100.");
        if (player.Volume is not { } before)
            return ToolResult.Error("Spotify is not open or has not played anything yet, so its volume cannot be changed.");

        var target = percent ?? Math.Clamp(before + change!.Value, 0, 100);
        if (target == before)
            return ToolResult.Success($"The volume already is {before}%.");
        player.Volume = target;
        return ToolResult.Undoable($"Volume changed from {before}% to {target}%.", new { percent = before });
    }

    private async Task<CallToolResult> SkipAsync(Func<Task<bool>> move, bool back, CancellationToken cancellationToken)
    {
        if (await player.ReadAsync() is not { Track: { } before })
            return ToolResult.Error("No song is playing in Spotify.");
        return await MoveAsync(move, before, back, cancellationToken) is { Track: { } now } && now != before
            ? ToolResult.Undoable($"Now: {now}.", new { title = before.Title, forward = back })
            : ToolResult.Error(back ? $"There is no previous song. {before} plays from the beginning." : "Spotify did not change the song.");
    }

    /// <summary>In the middle of a song "previous" only goes to its beginning, so then it is pressed again.</summary>
    private async Task<PlayerState?> MoveAsync(Func<Task<bool>> move, Track before, bool back, CancellationToken cancellationToken)
    {
        PlayerState? now = null;
        for (var i = 0; i < (back ? 2 : 1); i++)
        {
            if (!await move())
                break;
            now = await UntilAsync(s => s?.Track is { } track && track != before, back && i == 0 ? _changeLimit / 2 : _changeLimit, cancellationToken);
            if (now?.Track is { } track && track != before)
                break;
        }

        return now;
    }

    /// <returns>The last state, also when the condition was not met in time.</returns>
    private async Task<PlayerState?> UntilAsync(Func<PlayerState?, bool> condition, TimeSpan limit, CancellationToken cancellationToken)
    {
        var end = DateTime.UtcNow + limit;
        while (true)
        {
            var state = await player.ReadAsync();
            if (condition(state) || DateTime.UtcNow > end)
                return state;
            await Task.Delay(100, cancellationToken);
        }
    }

    private static string Name(PlayerState state) => state.Track?.ToString() ?? "unknown song";
}
