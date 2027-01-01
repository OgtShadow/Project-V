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

    private static CallToolResult WithUndo(CallToolResult result, object undoArguments)
    {
        result.Meta = new JsonObject
        {
            [ToolManifest.UndoMetadataKey] = JsonSerializer.SerializeToNode(undoArguments, JsonSerializerOptions.Web),
        };
        return result;
    }
}
