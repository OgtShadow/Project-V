using ProjectV.Core.Chat;

namespace ProjectV.Tests;

public class CardHoldTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2027, 1, 2, 21, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    private readonly Clock _clock = new();
    private readonly CardHold _hold;

    public CardHoldTests() => _hold = new(_clock);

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
        _hold.Start(_clock.Now.AddHours(1), null);
        Assert.Equal("do 22:00", _hold.Reason);
        _clock.Now = _clock.Now.AddHours(1);
        Assert.Null(_hold.Reason);
        Assert.False(_hold.End());
    }

    [Fact]
    public void Ends_when_the_program_is_closed_but_not_when_it_disappears_for_a_moment()
    {
        _hold.Start(null, "gra");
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
        _hold.Start(null, "gra");
        _clock.Now = _clock.Now.AddMinutes(11);
        _hold.Saw("gra", false);
        Assert.Null(_hold.Reason);
    }
}
