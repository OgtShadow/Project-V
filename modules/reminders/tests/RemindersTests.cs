using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol.Protocol;
using ProjectV.Contracts;
using ProjectV.ModuleSdk;

namespace ProjectV.Modules.Reminders.Tests;

public sealed class RemindersTests : IDisposable
{
    /// <summary>Friday 2027-01-01 20:00.</summary>
    private sealed class Clock : TimeProvider
    {
        public DateTime Now { get; set; } = new(2027, 1, 1, 20, 0, 0);
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
        public override DateTimeOffset GetUtcNow() => new(Now, TimeSpan.Zero);
    }

    private sealed class Heard : INotices
    {
        public List<ModuleNotice> All { get; } = [];
        public Task SendAsync(ModuleNotice notice, CancellationToken cancellationToken)
        {
            All.Add(notice);
            return Task.CompletedTask;
        }
    }

    private readonly string _folder = Directory.CreateTempSubdirectory("projectv-reminders-").FullName;
    private readonly Clock _clock = new();
    private readonly Heard _heard = new();
    private ReminderStore _store;
    private ReminderTools _tools;

    public RemindersTests() => Restart();

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [System.Diagnostics.CodeAnalysis.MemberNotNull(nameof(_store), nameof(_tools))]
    private void Restart()
    {
        _store = new ReminderStore(new ModuleData(_folder));
        _tools = new ReminderTools(_store, _clock);
    }

    private Task TickAsync() => new ReminderClock(_store, _heard, _clock, NullLogger<ReminderClock>.Instance).CheckAsync(default);

    private static string Text(CallToolResult result) => ((TextContentBlock)result.Content[0]).Text;

    /// <summary>The same way as the core: the arguments go through JSON.</summary>
    private CallToolResult Undo(CallToolResult done)
    {
        var arguments = JsonSerializer.SerializeToElement(done.Meta!["projectv/undo"]);
        Reminder? Read(string name) => arguments.GetProperty(name).Deserialize<Reminder>(JsonSerializerOptions.Web);
        return _tools.Restore(arguments.GetProperty("id").GetInt32(), Read("before"), Read("after"));
    }

    [Theory]
    [InlineData(null, null, 20, "2027-01-01 20:20")]
    [InlineData(null, "21:30", null, "2027-01-01 21:30")]
    [InlineData(null, "8:00", null, "2027-01-02 08:00")] // this hour has passed today
    [InlineData("tomorrow", "18:00", null, "2027-01-02 18:00")]
    [InlineData("jutro", "", null, "2027-01-02 09:00")]
    [InlineData("Monday", "7:15", null, "2027-01-04 07:15")]
    [InlineData("friday", "21:00", null, "2027-01-01 21:00")]
    [InlineData("piątek", "19:00", null, "2027-01-08 19:00")]
    [InlineData("2027-03-05", "18", null, "2027-03-05 18:00")]
    [InlineData("02-29", "10:00", null, "2028-02-29 10:00")]
    [InlineData("01-01", "10:00", null, "2028-01-01 10:00")]
    public void Terms_are_counted_from_now(string? date, string? time, int? minutes, string expected)
    {
        Assert.False(_tools.Add("test", date, time, minutes).IsError ?? false);
        Assert.Equal(expected, _store.All[0].Due.ToString("yyyy-MM-dd HH:mm"));
    }

    [Theory]
    [InlineData("test", "today", "19:00", null, "never", "has already passed")]
    [InlineData("test", "2026-12-31", null, null, "never", "has already passed")]
    [InlineData("test", "kiedyś", null, null, "never", "must be today")]
    [InlineData("test", "02-30", null, null, "never", "must be today")]
    [InlineData("test", null, "25:00", null, "never", "must look like")]
    [InlineData("test", null, null, null, "never", "ask")]
    [InlineData("test", null, null, 0, "never", "in_minutes")]
    [InlineData("test", "today", null, 5, "never", "not both")]
    [InlineData("test", null, null, 5, "hourly", "repeat")]
    [InlineData(" ", null, null, 5, "never", "text")]
    public void Wrong_arguments_are_explained(string text, string? date, string? time, int? minutes, string repeat, string expected)
    {
        var result = _tools.Add(text, date, time, minutes, repeat);
        Assert.True(result.IsError);
        Assert.Contains(expected, Text(result));
        Assert.Empty(_store.All);
    }

    [Fact]
    public async Task Reminder_survives_a_restart_and_comes_once()
    {
        _tools.Add("zadzwonić", in_minutes: 10);
        Restart();

        await TickAsync();
        Assert.Empty(_heard.All);
        _clock.Now = _clock.Now.AddMinutes(10);
        await TickAsync();
        await TickAsync();

        var notice = Assert.Single(_heard.All);
        Assert.Equal("zadzwonić", notice.Text);
        Assert.Empty(_store.All);
        Restart();
        Assert.Empty(_store.All);
    }

    [Fact]
    public async Task Late_reminder_says_when_it_should_have_come()
    {
        _tools.Add("zadzwonić", time: "21:00");
        _clock.Now = new DateTime(2027, 1, 1, 22, 0, 0);
        await TickAsync();
        Assert.Contains("Miało być o 21:00", _heard.All[0].Text);

        _tools.Add("śmieci", date: "tomorrow", time: "7:00");
        _clock.Now = new DateTime(2027, 1, 4, 9, 0, 0);
        await TickAsync();
        Assert.Contains("Miało być 2.01.2027 o 7:00", _heard.All[1].Text);
    }

    [Theory]
    [InlineData("daily", "2027-01-04 07:00")]
    [InlineData("weekdays", "2027-01-04 07:00")]
    [InlineData("weekly", "2027-01-09 07:00")]
    [InlineData("monthly", "2027-02-02 07:00")]
    [InlineData("yearly", "2028-01-02 07:00")]
    public async Task Repeated_reminder_comes_once_after_a_break_and_goes_on(string repeat, string next)
    {
        _tools.Add("leki", date: "tomorrow", time: "7:00", repeat: repeat); // Saturday
        _clock.Now = new DateTime(2027, 1, 3, 12, 0, 0);
        await TickAsync();

        Assert.Equal(repeat == "weekdays" ? 0 : 1, _heard.All.Count);
        Assert.Equal(next, _store.All[0].Due.ToString("yyyy-MM-dd HH:mm"));
    }

    [Fact]
    public async Task End_of_month_comes_back_after_a_shorter_month()
    {
        _tools.Add("czynsz", date: "01-31", time: "9:00", repeat: "monthly");
        foreach (var expected in new[] { "2027-02-28", "2027-03-31" })
        {
            _clock.Now = _store.All[0].Due;
            await TickAsync();
            Assert.Equal(expected, _store.All[0].Due.ToString("yyyy-MM-dd"));
        }
    }

    [Fact]
    public void Everything_can_be_undone()
    {
        var added = _tools.Add("dentysta", date: "monday", time: "10:00");
        var original = _store.All[0];

        var changed = _tools.ChangeOne(original.Id, time: "12:30", repeat: "weekly");
        Assert.Equal(new DateTime(2027, 1, 4, 12, 30, 0), _store.All[0].Due);
        Assert.Equal("dentysta", _store.All[0].Text);

        var deleted = _tools.Delete(original.Id);
        Assert.Empty(_store.All);

        Undo(deleted);
        Undo(changed);
        Assert.Equal(original, _store.All[0]);
        Undo(added);
        Assert.Empty(_store.All);
    }

    [Fact]
    public async Task Undo_changes_nothing_when_things_have_moved_on()
    {
        var added = _tools.Add("dentysta", in_minutes: 5);
        _tools.ChangeOne(1, text: "ortodonta");
        Assert.True(Undo(added).IsError);
        Assert.Equal("ortodonta", _store.All[0].Text);

        var deleted = _tools.Delete(1);
        _clock.Now = _clock.Now.AddHours(1);
        Assert.True(Undo(deleted).IsError); // its time has passed
        await TickAsync();
        Assert.Empty(_heard.All);

        _tools.Add("nowe", in_minutes: 5);
        Assert.Equal(2, _store.All[0].Id); // the number of a deleted reminder is not used again
    }

    [Fact]
    public void Missing_reminder_and_empty_change_are_explained()
    {
        Assert.Contains("no reminder 7", Text(_tools.Delete(7)));
        Assert.Contains("no reminder 7", Text(_tools.ChangeOne(7, text: "x")));
        Assert.Contains("no reminders", Text(_tools.List()));
        _tools.Add("dentysta", in_minutes: 5);
        var same = _tools.ChangeOne(1);
        Assert.Contains("Nothing to change", Text(same));
        Assert.Null(same.Meta);
        Assert.Equal("1: dentysta, Friday 2027-01-01 20:05", Text(_tools.List()));
        var upcoming = Assert.Single(_tools.List().Meta![Upcoming.MetadataKey].Deserialize<List<Upcoming>>(JsonSerializerOptions.Web)!);
        Assert.Equal(("dentysta", new DateTime(2027, 1, 1, 20, 5, 0)), (upcoming.Title, upcoming.At.DateTime));
    }

    [Fact]
    public async Task Button_sets_the_same_reminder_in_an_hour()
    {
        _tools.Add("zadzwonić", in_minutes: 1);
        _clock.Now = _clock.Now.AddMinutes(1);
        await TickAsync();

        var button = Assert.Single(_heard.All[0].Actions!);
        Assert.Equal("reminders_add", button.Tool);
        _tools.Add(button.Arguments.GetProperty("text").GetString()!, in_minutes: button.Arguments.GetProperty("in_minutes").GetInt32());
        Assert.Equal(new DateTime(2027, 1, 1, 21, 1, 0), _store.All[0].Due);
    }
}
