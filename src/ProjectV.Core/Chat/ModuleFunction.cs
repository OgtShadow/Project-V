using System.Text.Json;
using Microsoft.Extensions.AI;
using ProjectV.Core.Guard;
using ProjectV.Core.Journal;
using Tool = ModelContextProtocol.Protocol.Tool;

namespace ProjectV.Core.Chat;

/// <summary>A module tool as the model sees it. Every call goes through the guard.</summary>
public sealed class ModuleFunction(Tool tool, Func<string, IReadOnlyDictionary<string, object?>, Task<ActionOutcome>> run) : AIFunction
{
    public override string Name => tool.Name;
    public override string Description => tool.Description ?? "";
    public override JsonElement JsonSchema => tool.InputSchema;

    protected override async ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments, CancellationToken cancellationToken)
    {
        return ForModel(await run(Name, arguments.ToDictionary(a => a.Key, a => a.Value)));
    }

    /// <summary>Beginning of the result of an action that the user did not agree to.</summary>
    public const string Refused = "Not done: the user did not agree.";

    public static string ForModel(ActionOutcome outcome) => outcome.State switch
    {
        ActionState.Done => outcome.Text,
        ActionState.Declined => Refused + " Do not try again now. When the user asks for it again in a new message, call the tool again.",
        _ => $"Failed: {outcome.Text}",
    };
}
