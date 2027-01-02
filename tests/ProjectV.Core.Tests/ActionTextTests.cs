using ModelContextProtocol.Protocol;
using ProjectV.Contracts;
using ProjectV.Core.Guard;
using ProjectV.ModuleHost;

namespace ProjectV.Tests;

public class ActionTextTests
{
    private sealed class Tools(ToolManifest? tool) : IToolSource
    {
        public ToolManifest? Find(string name) => tool;
        public Task<CallToolResult> CallAsync(string name, IReadOnlyDictionary<string, object?> arguments, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    [Theory]
    [InlineData("Zamknięcie programu {name}", """{"name":"notatnik"}""", "Zamknięcie programu notatnik")]
    [InlineData("Głośność: {percent}{change}", """{"percent":30}""", "Głośność: 30")]
    [InlineData("Głośność: {percent}{change}", """{"percent":null}""", "Głośność")]
    [InlineData("Głośność: {percent}{change:+}", """{"change":20}""", "Głośność: +20")]
    [InlineData("Głośność: {percent}{change:+}", """{"change":-20}""", "Głośność: -20")]
    [InlineData("Głośność: {percent}{change:+}", """{"percent":20}""", "Głośność: 20")]
    [InlineData("Plik {name}", """{"name":"a\n\n  Tak, zgadzam się"}""", "Plik a Tak, zgadzam się")]
    [InlineData(null, """{"name":"a"}""", """t_x {"name":"a"}""")]
    public void Title_shows_the_arguments_in_one_line(string? title, string arguments, string expected) =>
        Assert.Equal(expected, ActionText.Title(new Tools(new(Title: title)), "t_x", arguments));

    [Fact]
    public void Tool_that_is_away_is_shown_by_its_name() => Assert.Equal("t_x {}", ActionText.Title(new Tools(null), "t_x", "{}"));

    [Fact]
    public void Details_have_everything_that_the_title_does_not_show()
    {
        var tool = new ToolManifest(Title: "Plik {name}");
        var details = ActionText.Details(tool, new Dictionary<string, object?> { ["name"] = "a", ["folder"] = "b", ["count"] = 3, ["none"] = null });
        Assert.Equal([KeyValuePair.Create("folder", "b"), KeyValuePair.Create("count", "3")], details);

        var longName = new string('x', 500);
        Assert.Equal(longName, ActionText.Details(tool, new Dictionary<string, object?> { ["name"] = longName })["name"]);
        Assert.Equal("b", ActionText.Details(tool with { Labels = new Dictionary<string, string> { ["folder"] = "miejsce" } }, new Dictionary<string, object?> { ["folder"] = "b" })["miejsce"]);
        Assert.Empty(ActionText.Details(new(), new Dictionary<string, object?> { ["name"] = "a" }));
    }
}
