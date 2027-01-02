using Microsoft.Data.Sqlite;
using ProjectV.Core;
using ProjectV.Core.Chat;
using ProjectV.Core.Storage;

namespace ProjectV.Tests;

public sealed class CardHoldTests : IDisposable
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2027, 1, 2, 21, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    private readonly Clock _clock = new();
    private readonly CardHold _hold;

    private readonly string _folder = Directory.CreateTempSubdirectory("projectv-card-").FullName;

    public CardHoldTests() => _hold = new(_clock, new Database(Path.Combine(_folder, "v.db")));

    public void Dispose() => Repository.DeleteFolder(_folder, SqliteConnection.ClearAllPools);

    [Theory]
    [InlineData("22:30", 90)]
    [InlineData("6:00", 540)] // tomorrow
    [InlineData("90 min", 90)]
    [InlineData("2 godziny", 120)]
    [InlineData("1,5 h", 90)]
    public void Reads_a_time_or_a_length(string text, int minutes) => Assert.Equal(_clock.Now.AddMinutes(minutes), _hold.ReadTime(text));

    [Theory]
    [InlineData("Factorio")]
    [InlineData("7 Days to Die")]
    [InlineData("25:10")]
    public void Anything_else_is_a_program(string text) => Assert.Null(_hold.ReadTime(text));

    [Fact]
    public void Ends_at_the_time()
    {
        _hold.Start(CardMode.Off, _clock.Now.AddHours(1), null);
        Assert.Equal("do 22:00", _hold.Reason);
        _clock.Now = _clock.Now.AddHours(1);
        Assert.Null(_hold.Reason);
        Assert.False(_hold.End());
    }

    [Fact]
    public void Ends_when_the_program_is_closed_but_not_when_it_disappears_for_a_moment()
    {
        _hold.Start(CardMode.Off, null, "gra");
        for (var look = 0; look < 5; look++)
            _hold.Saw("gra", false); // it is still starting
        foreach (var running in new[] { true, false, false, true, false, false })
            _hold.Saw("gra", running);
        Assert.Equal("gra", _hold.App);
        _hold.Saw("inna", false);
        Assert.NotNull(_hold.App);
        _hold.Saw("gra", false);
        Assert.Null(_hold.Reason);
    }

    [Fact]
    public void Ends_when_the_program_never_starts()
    {
        _hold.Start(CardMode.Off, null, "gra");
        _clock.Now = _clock.Now.AddMinutes(11);
        _hold.Saw("gra", false);
        Assert.Null(_hold.Reason);
    }

    [Fact]
    public void Another_state_lasts_until_the_same_moment_and_is_remembered_for_the_program()
    {
        Assert.False(_hold.Change(CardMode.Lean));
        Assert.Equal(CardMode.Full, _hold.Mode);
        _hold.Start(CardMode.Off, null, "Factorio");
        Assert.Equal(CardMode.Off, _hold.ChosenFor("factorio"));
        Assert.True(_hold.Change(CardMode.Lean));
        Assert.Equal((CardMode.Lean, "do zamknięcia programu Factorio", null), (_hold.Mode, _hold.Until, _hold.Reason));
        _hold.End();
        Assert.Equal(CardMode.Full, _hold.Mode);

        var later = new CardHold(_clock, new Database(Path.Combine(_folder, "v.db")));
        Assert.Equal(CardMode.Lean, later.ChosenFor("FACTORIO"));
        Assert.Null(later.ChosenFor("inna"));
    }

    [Theory]
    [InlineData("oszczędny", CardMode.Lean)]
    [InlineData("Oszczedny ", CardMode.Lean)]
    [InlineData("bez modelu", CardMode.Off)]
    [InlineData("szybki", null)]
    public void Reads_a_state(string name, CardMode? mode) => Assert.Equal(mode, CardHold.ReadMode(name));

    [Fact]
    public void Lean_model_may_have_a_number_of_layers()
    {
        Assert.Equal(("gemma4:12b", 20), (LeanModel.Read("gemma4:12b@20").Model, LeanModel.Read("gemma4:12b@20").GpuLayers));
        Assert.Null(LeanModel.Read("gemma4:e4b").GpuLayers);
        Assert.Throws<InvalidOperationException>(() => LeanModel.Read("gemma4:12b@dużo"));
    }
}
