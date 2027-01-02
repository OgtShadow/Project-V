using System.Text.Json;
using ModelContextProtocol.Protocol;
using ProjectV.Contracts;
using ProjectV.ModuleSdk;

namespace ProjectV.Modules.Memory.Tests;

public sealed class MemoryTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("projectv-memory-").FullName;
    private MemoryTools _tools;

    public MemoryTests() => _tools = Start();

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private MemoryTools Start() => new(new NoteStore(new ModuleData(_folder)), TimeProvider.System);

    private static string Text(CallToolResult result) => ((TextContentBlock)result.Content[0]).Text;

    private List<Fact> Facts() => _tools.List().Meta!["projectv/facts"].Deserialize<List<Fact>>(JsonSerializerOptions.Web)!;

    /// <summary>The same way as the core: the arguments go through JSON.</summary>
    private CallToolResult Undo(CallToolResult done)
    {
        var arguments = JsonSerializer.SerializeToElement(done.Meta!["projectv/undo"]);
        Note? Read(string name) => arguments.GetProperty(name).Deserialize<Note>(JsonSerializerOptions.Web);
        return _tools.Restore(arguments.GetProperty("id").GetInt32(), Read("before"), Read("after"));
    }

    [Fact]
    public void Facts_survive_a_restart_and_numbers_are_not_used_again()
    {
        Assert.Equal("Nothing is remembered yet.", Text(_tools.List()));
        _tools.Add("  Pies wabi się Reks. ");
        _tools.Delete(1);
        _tools = Start();
        Assert.Equal("Remembered. 2: Kot wabi się Mruczek.", Text(_tools.Add("Kot wabi się Mruczek.")));
        _tools = Start();
        Assert.Equal("2: Kot wabi się Mruczek.", Text(_tools.List()));
    }

    [Fact]
    public void Every_change_can_be_undone()
    {
        var added = _tools.Add("Pies wabi się Reks.");
        var changed = _tools.ChangeOne(1, "Pies wabi się Azor.");
        var deleted = _tools.Delete(1);
        Assert.Empty(Facts());
        Undo(deleted);
        Assert.Equal("1: Pies wabi się Azor.", Text(_tools.List()));
        Undo(changed);
        Assert.Equal("1: Pies wabi się Reks.", Text(_tools.List()));
        Undo(added);
        Assert.Empty(Facts());
    }

    [Fact]
    public void Undo_leaves_a_fact_that_has_changed_since()
    {
        var added = _tools.Add("Pies wabi się Reks.");
        _tools.ChangeOne(1, "Pies wabi się Azor.");
        Assert.True(Undo(added).IsError);
        Assert.Equal("1: Pies wabi się Azor.", Text(_tools.List()));
    }

    [Fact]
    public void The_same_fact_is_kept_once()
    {
        _tools.Add("Lubię jazz.");
        var again = _tools.Add("lubię JAZZ");
        Assert.Equal("Already remembered. 1: Lubię jazz.", Text(again));
        Assert.Null(again.Meta);
        Assert.Null(_tools.ChangeOne(1, "Lubię jazz.").Meta);
        Assert.Single(Facts());
    }

    [Fact]
    public void Newest_short_facts_are_at_hand_and_the_rest_is_found()
    {
        _tools.Add("Rozmiar buta to 43.");
        for (var number = 0; number < 12; number++)
            _tools.Add($"{number} {new string('a', 190)}");
        _tools.Add(new string('b', MemoryTools.LongestAtHand + 1));

        var atHand = Facts().Where(f => f.AtHand).ToList();
        Assert.Equal(10, atHand.Count);
        Assert.True(atHand.Sum(f => f.Text.Length) <= MemoryTools.RoomAtHand);
        Assert.Equal(13, atHand[^1].Id);
        Assert.Equal("1: Rozmiar buta to 43.", Text(_tools.Find("rozmiar butów")));
    }

    [Theory]
    [InlineData("ulubiona kawa", "2")]
    [InlineData("kawę", "2")]
    [InlineData("samochodem", "3")]
    [InlineData("SAMOCHÓD żony", "3")]
    [InlineData("na to", "")]
    [InlineData("rower", "")]
    public void Search_copes_with_inflection(string query, string expected)
    {
        _tools.Add("Mieszkam w Gdańsku na trzecim piętrze.");
        _tools.Add("Najlepsza kawa to flat white.");
        _tools.Add("Samochód żony ma przegląd w maju.");
        var found = Text(_tools.Find(query));
        Assert.Equal(expected, found.StartsWith("Nothing fits") ? "" : found.Split(':')[0]);
    }

    [Fact]
    public void Wrong_arguments_change_nothing()
    {
        _tools.Add("Lubię jazz.");
        Assert.True(_tools.Add(" ").IsError);
        Assert.True(_tools.Add(new string('a', MemoryTools.LongestText + 1)).IsError);
        Assert.True(_tools.ChangeOne(1, "").IsError);
        Assert.True(_tools.ChangeOne(7, "coś").IsError);
        Assert.True(_tools.Delete(7).IsError);
        Assert.Equal("1: Lubię jazz.", Text(_tools.List()));
    }
}
