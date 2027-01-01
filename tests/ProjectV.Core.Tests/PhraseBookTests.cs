using System.Text.Json;
using ModelContextProtocol.Protocol;
using ProjectV.Contracts;
using ProjectV.Core.Chat;
using ProjectV.Core.Modules;

namespace ProjectV.Tests;

public class PhraseBookTests
{
    /// <summary>The phrases of the real modules, so that they do not get in each other's way.</summary>
    private sealed class Tools : IToolCatalog
    {
        private readonly Dictionary<string, ToolManifest> _tools = new[] { "media", "apps" }
            .SelectMany(m => ModuleManifest.Load(Path.Combine(Repository.Root, "modules", m, ModuleManifest.FileName)).Tools).ToDictionary();

        public ToolManifest? Find(string tool) => _tools.GetValueOrDefault(tool);

        public IEnumerable<Tool> List() => _tools.Keys.Select(name => new Tool
        {
            Name = name,
            InputSchema = JsonSerializer.Deserialize<JsonElement>(
                """{ "type": "object", "properties": { "name": { "type": "string" }, "percent": { "type": ["integer", "null"] }, "change": { "type": ["integer", "null"] } } }"""),
        });

        public Task<CallToolResult> CallAsync(string tool, IReadOnlyDictionary<string, object?> arguments, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private static readonly PhraseBook Phrases = new(new Tools());

    [Theory]
    [InlineData("pauza", false, "media_pause {}")]
    [InlineData("  Następny   kawałek. ", false, "media_next {}")]
    [InlineData("nastepny utwor", false, "media_next {}")]
    [InlineData("hej V, ciszej", false, "media_volume {\"change\":-20}")]
    [InlineData("głośność na 30%", false, "media_volume {\"percent\":30}")]
    [InlineData("muzyka na 45 procent", false, "media_volume {\"percent\":45}")]
    [InlineData("włącz muzykę", true, "media_play {}")]
    [InlineData("zamknij Visual Studio Code", true, "apps_close {\"name\":\"Visual Studio Code\"}")]
    [InlineData("zamknij spotify", false, null)]
    [InlineData("otwórz Spotify i puść muzykę", true, null)]
    [InlineData("otwórz Spotify, a potem Steam", true, null)]
    [InlineData("otwórz", true, null)]
    [InlineData("głośność na maksa", false, null)]
    [InlineData("nie pauza", true, null)]
    public void Finds_only_what_is_certain(string message, bool guess, string? expected)
    {
        var match = Phrases.Find(message, guess);
        Assert.Equal(expected, match is null ? null : $"{match.Tool} {JsonSerializer.Serialize(match.Arguments)}");
    }
}
