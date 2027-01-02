using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;
using ProjectV.Contracts;

namespace ProjectV.ModuleSdk;

/// <summary>Results of module tools. A tool without an undo can also return plain text.</summary>
public static class ToolResult
{
    public static CallToolResult Success(string text) => new() { Content = [new TextContentBlock { Text = text }] };

    public static CallToolResult Error(string text) => new() { Content = [new TextContentBlock { Text = text }], IsError = true };

    /// <param name="text">What was done.</param>
    /// <param name="undoArguments">Arguments for the undo tool named in module.json. The model does not see them.</param>
    public static CallToolResult Undoable(string text, object undoArguments) => WithUndo(Success(text), undoArguments);

    /// <summary>For a tool that failed halfway, so that the part already done can be undone.</summary>
    public static CallToolResult PartlyDone(string text, object undoArguments) => WithUndo(Error(text), undoArguments);

    /// <summary>For a tool that did nothing, because a tool of another module has to run first. The core runs that one and repeats the call once.</summary>
    /// <param name="text">What is wrong, for the case when the other tool does not help.</param>
    /// <param name="tool">A reversible or reading tool, named in "uses" in module.json.</param>
    public static CallToolResult NeedsFirst(string text, string tool, object arguments)
    {
        var result = Error(text);
        result.Meta = new JsonObject { [NeededTool.MetadataKey] = JsonSerializer.SerializeToNode(new { tool, arguments }, JsonSerializerOptions.Web) };
        return result;
    }

    /// <summary>For a tool named as "preview" in module.json.</summary>
    /// <param name="text">What would be done, for the user.</param>
    /// <param name="plan">Everything that would be done, without numbers that are new each time. A consent given in advance counts only for the same plan.</param>
    public static CallToolResult Preview(string text, object plan)
    {
        var result = Success(text);
        result.Meta = new JsonObject
        {
            [ToolManifest.FingerprintMetadataKey] = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(plan))),
        };
        return result;
    }

    /// <summary>For the tool named as "upcoming" in module.json.</summary>
    /// <param name="text">The same for the model.</param>
    public static CallToolResult WithUpcoming(string text, IEnumerable<Upcoming> upcoming)
    {
        var result = Success(text);
        result.Meta = new JsonObject { [Upcoming.MetadataKey] = JsonSerializer.SerializeToNode(upcoming, JsonSerializerOptions.Web) };
        return result;
    }

    /// <summary>For the tool named as "hints" in module.json.</summary>
    /// <param name="text">The answer for the model, also when there is nothing to propose.</param>
    public static CallToolResult WithHints(string text, IEnumerable<Hint> hints)
    {
        var result = Success(text);
        result.Meta = new JsonObject { [Hint.MetadataKey] = JsonSerializer.SerializeToNode(hints, JsonSerializerOptions.Web) };
        return result;
    }

    /// <summary>For the tool named as "running" in module.json. An unknown program is an error.</summary>
    /// <param name="text">The same for the model.</param>
    public static CallToolResult WithRunning(string text, bool running)
    {
        var result = Success(text);
        result.Meta = new JsonObject { [RunningProgram.MetadataKey] = running };
        return result;
    }

    /// <summary>For the tool named as "list" in "facts" in module.json.</summary>
    /// <param name="text">The same for the model.</param>
    public static CallToolResult WithFacts(string text, IEnumerable<Fact> facts)
    {
        var result = Success(text);
        result.Meta = new JsonObject { [Fact.MetadataKey] = JsonSerializer.SerializeToNode(facts, JsonSerializerOptions.Web) };
        return result;
    }

    private static CallToolResult WithUndo(CallToolResult result, object undoArguments)
    {
        result.Meta = new JsonObject
        {
            [ToolManifest.UndoMetadataKey] = JsonSerializer.SerializeToNode(undoArguments, JsonSerializerOptions.Web),
        };
        return result;
    }
}
