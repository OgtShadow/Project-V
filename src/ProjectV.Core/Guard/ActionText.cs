using System.Text.Json;
using ProjectV.Contracts;
using ProjectV.ModuleHost;

namespace ProjectV.Core.Guard;

/// <summary>Describes actions to the user in their language, with the title from module.json.</summary>
public static class ActionText
{
    private const int MaxValue = 200;

    /// <param name="arguments">JSON object.</param>
    public static string Title(IToolSource tools, string tool, string arguments)
    {
        // A module that is not connected now, or one without titles.
        if (tools.Find(tool)?.Title is not { } title)
            return $"{tool} {arguments}";
        var values = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(arguments)!;
        var text = ToolManifest.ArgumentPattern().Replace(title, m => values.TryGetValue(m.Groups[1].Value, out var value)
            ? (m.Groups[2].Success && value.ValueKind == JsonValueKind.Number && value.GetDouble() > 0 ? "+" : "") + Plain(value) : "");
        return string.Join(' ', text.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Trim(' ', ':'); // without the gap of an argument that was left out
    }

    /// <summary>Arguments that the title does not show, so that the user agrees to nothing unseen.</summary>
    public static IReadOnlyDictionary<string, string> Details(ToolManifest tool, IReadOnlyDictionary<string, object?> arguments)
    {
        if (tool.Title is null)
            return new Dictionary<string, string>(); // everything is in the raw form already
        var shown = tool.ShownArguments().ToHashSet();
        return arguments.Select(a => (a.Key, Value: JsonSerializer.SerializeToElement(a.Value)))
            .Where(a => a.Value.ValueKind != JsonValueKind.Null && (!shown.Contains(a.Key) || IsCut(a.Value)))
            .ToDictionary(a => tool.Labels?.GetValueOrDefault(a.Key) ?? a.Key, a => Whole(a.Value));
    }

    private static string Whole(JsonElement value) =>
        value.ValueKind == JsonValueKind.String ? value.GetString()! : JsonSerializer.Serialize(value, ActionGuard.Json);

    private static bool IsCut(JsonElement value) => Whole(value).Length > MaxValue;

    /// <summary>In one line, because the text may come from a model or a file and must not look like a part of the question.</summary>
    private static string Plain(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Null)
            return "";
        var text = string.Join(' ', Whole(value).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return text.Length > MaxValue ? text[..MaxValue] + "…" : text;
    }
}
