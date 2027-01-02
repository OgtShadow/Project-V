using System.Text.Json;
using ModelContextProtocol.Protocol;
using ProjectV.Contracts;

namespace ProjectV.Modules.Media.Tests;

public class MediaToolsTests
{
    private sealed class FakePlayer : IPlayer
    {
        public List<Track> Songs { get; } = [new("Raz", "Ala"), new("Dwa", "Ola"), new("Trzy", "")];
        public int Song { get; set; }
        public bool InTheMiddle { get; set; }
        public bool Playing { get; set; }
        public bool Refuses { get; set; }
        public bool IsOpen { get; set; } = true;

        /// <summary>How many times the state is read before the program is ready.</summary>
        public int NotReady { get; set; }

        public int? Volume { get; set; } = 60;

        public Task<PlayerState?> ReadAsync() =>
            Task.FromResult(!IsOpen || NotReady-- > 0 ? null : new PlayerState(Playing, Song < Songs.Count ? Songs[Song] : null));

        public Task<bool> PlayAsync() => Do(() => Playing = true);
        public Task<bool> PauseAsync() => Do(() => Playing = false);
        public Task<bool> NextAsync() => Do(() => { Song = Math.Min(Song + 1, Songs.Count - 1); InTheMiddle = false; });
        public Task<bool> PreviousAsync() => Do(() => { Song = InTheMiddle ? Song : Math.Max(Song - 1, 0); InTheMiddle = false; });

        private Task<bool> Do(Action action)
        {
            if (!Refuses)
                action();
            return Task.FromResult(!Refuses);
        }
    }

    private readonly FakePlayer _player = new();
    private readonly MediaTools _tools;

    public MediaToolsTests() => _tools = new(_player, TimeSpan.FromMilliseconds(500), TimeSpan.FromMilliseconds(200));

    private static string Text(CallToolResult result) => ((TextContentBlock)result.Content[0]).Text;

    private static JsonElement Undo(CallToolResult result) =>
        JsonSerializer.SerializeToElement(result.Meta!).EnumerateObject().Single().Value;

    [Fact]
    public async Task Status_tells_the_song_and_the_volume()
    {
        _player.Playing = true;
        Assert.Equal("Playing: Raz by Ala. Volume 60%.", Text(await _tools.Status()));
        (_player.Playing, _player.Song, _player.Volume) = (false, 2, null);
        Assert.Equal("Paused: Trzy.", Text(await _tools.Status()));
        _player.NotReady = 1;
        Assert.Contains("open but nothing", Text(await _tools.Status()));
        _player.IsOpen = false;
        Assert.Contains("not open", Text(await _tools.Status()));
    }

    [Fact]
    public async Task Play_and_pause_undo_each_other_and_repeating_changes_nothing()
    {
        var played = await _tools.Play(default);
        Assert.Equal("Playing: Raz by Ala.", Text(played));
        Assert.NotNull(played.Meta);
        Assert.Null((await _tools.Play(default)).Meta);

        Assert.NotNull((await _tools.Pause(default)).Meta);
        Assert.False(_player.Playing);
        Assert.Null((await _tools.Pause(default)).Meta);
    }

    [Fact]
    public async Task Play_waits_for_a_program_that_was_just_opened()
    {
        _player.NotReady = 2;
        Assert.Equal("Playing: Raz by Ala.", Text(await _tools.Play(default)));
    }

    [Fact]
    public async Task Play_says_what_is_wrong()
    {
        _player.Refuses = true;
        var refused = await _tools.Play(default);
        Assert.True(refused.IsError);
        Assert.Contains("did not start", Text(refused));
        _player.NotReady = 1000;
        Assert.Contains("not ready", Text(await _tools.Play(default)));
        _player.IsOpen = false;
        var closed = await _tools.Play(default);
        Assert.Contains("not open", Text(closed));
        Assert.Equal("""{"tool":"apps_open","arguments":{"name":"spotify"}}""", closed.Meta![NeededTool.MetadataKey]!.ToJsonString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Next_song_can_be_undone_also_from_the_middle_of_the_new_one(bool middle)
    {
        var next = await _tools.Next(default);
        Assert.Equal("Now: Dwa by Ola.", Text(next));
        _player.InTheMiddle = middle;

        var undo = Undo(next);
        var back = await _tools.Restore(null, undo.GetProperty("title").GetString(), undo.GetProperty("forward").GetBoolean());

        Assert.False(back.IsError ?? false);
        Assert.Equal(0, _player.Song);
    }

    [Fact]
    public async Task Previous_song_can_be_undone()
    {
        (_player.Song, _player.InTheMiddle) = (2, true);
        var previous = await _tools.Previous(default);
        Assert.Equal("Now: Dwa by Ola.", Text(previous));

        var undo = Undo(previous);
        await _tools.Restore(null, undo.GetProperty("title").GetString(), undo.GetProperty("forward").GetBoolean());
        Assert.Equal(2, _player.Song);
    }

    [Fact]
    public async Task Skipping_at_the_end_and_undo_after_another_change_say_the_truth()
    {
        Assert.Contains("no previous song", Text(await _tools.Previous(default)));
        _player.Song = 2;
        Assert.True((await _tools.Next(default)).IsError);
        Assert.Contains("not next to", Text(await _tools.Restore(title: "Raz")));
        Assert.Contains("Already on", Text(await _tools.Restore(title: _player.Songs[_player.Song].Title)));
        _player.IsOpen = false;
        Assert.True((await _tools.Next(default)).IsError);
        Assert.True((await _tools.Restore(title: "Raz")).IsError);
    }

    [Theory]
    [InlineData(30, null, 30)]
    [InlineData(0, null, 0)]
    [InlineData(null, 20, 80)]
    [InlineData(null, -90, 0)]
    [InlineData(null, 90, 100)]
    public async Task Volume_changes_and_undo_restores_it(int? percent, int? change, int expected)
    {
        var changed = _tools.Volume(percent, change);
        Assert.Equal(expected, _player.Volume);

        await _tools.Restore(Undo(changed).GetProperty("percent").GetInt32());
        Assert.Equal(60, _player.Volume);
    }

    [Fact]
    public void Wrong_volume_changes_nothing()
    {
        Assert.True(_tools.Volume().IsError);
        Assert.True(_tools.Volume(50, 10).IsError);
        Assert.True(_tools.Volume(101).IsError);
        Assert.Null(_tools.Volume(60).Meta);
        Assert.Equal(60, _player.Volume);
        _player.Volume = null;
        Assert.True(_tools.Volume(50).IsError);
    }
}
