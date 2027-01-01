using System.Text.Encodings.Web;
using System.Text.Json;
using ModelContextProtocol.Protocol;
using ProjectV.Contracts;
using ProjectV.Core.Journal;
using ProjectV.ModuleHost;

namespace ProjectV.Core.Guard;

public enum Answer { Once, Always, No }

/// <summary>Shows the exact action to the user and waits for the answer. Only a client of the user implements it.</summary>
public interface IApprover
{
    Task<Answer> AskAsync(ActionEntry action, CancellationToken cancellationToken);
}

/// <param name="GroupId">Actions with the same group can be undone together. No value means a group of its own.</param>
public sealed record ActionRequest(string Tool, IReadOnlyDictionary<string, object?> Arguments, string Source, string? GroupId = null);

public sealed record ActionOutcome(string ActionId, ActionState State, string Text);

/// <summary>The only way to call a tool: checks the risk, asks the user when needed and writes both journals.</summary>
public sealed class ActionGuard(
    IToolSource tools, IApprover approver, GrantStore grants, ActionJournal journal, UndoJournal undo, TimeSpan? answerTimeout = null)
{
    /// <summary>Keeps Polish letters readable in the journal and in questions.</summary>
    public static readonly JsonSerializerOptions Json = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly TimeSpan _answerTimeout = answerTimeout ?? TimeSpan.FromMinutes(5);

    /// <param name="onWaiting">Called when the user has been asked and the action waits for the answer.</param>
    /// <param name="onStarted">Called when the action is allowed and begins.</param>
    public async Task<ActionOutcome> RunAsync(
        ActionRequest request, Action<ActionEntry>? onWaiting = null, CancellationToken cancellationToken = default, Action? onStarted = null)
    {
        var tool = tools.Find(request.Tool);
        var action = Record(request, tool);
        if (tool is null)
            return Finish(action, ActionState.Failed, $"Nie ma narzędzia „{request.Tool}”.");

        ActionDecision decision;
        try
        {
            decision = await DecideAsync(action, tool, request.Arguments, onWaiting, cancellationToken);
        }
        catch (PreviewException ex)
        {
            return Finish(action, ActionState.Failed, ex.Message);
        }

        if (decision is not (ActionDecision.Declined or ActionDecision.Expired))
            onStarted?.Invoke();
        return decision switch
        {
            ActionDecision.Declined => Finish(action, ActionState.Declined, "Użytkownik odmówił.", decision),
            ActionDecision.Expired => Finish(action, ActionState.Declined, "Brak odpowiedzi użytkownika.", decision),
            _ => (await CallAsync(action, tool, request.Arguments, decision, cancellationToken)).Outcome,
        };
    }

    /// <summary>Undoes the newest action that can still be undone. Call it only on the user's own command, because it does not ask.</summary>
    public async Task<ActionOutcome?> UndoLastAsync(CancellationToken cancellationToken = default) =>
        undo.Available().FirstOrDefault() is { } entry ? await UndoAsync(entry.ActionId, cancellationToken) : null;

    /// <summary>Undoes a whole group, from its last step. Steps that fail do not stop the rest.</summary>
    public async Task<IReadOnlyList<ActionOutcome>> UndoGroupAsync(string groupId, CancellationToken cancellationToken = default)
    {
        var outcomes = new List<ActionOutcome>();
        foreach (var entry in undo.Available(groupId))
        {
            if (await UndoAsync(entry.ActionId, cancellationToken) is { } outcome)
                outcomes.Add(outcome);
        }

        return outcomes;
    }

    /// <returns>Null when the action cannot be undone or was undone already.</returns>
    public async Task<ActionOutcome?> UndoAsync(string actionId, CancellationToken cancellationToken = default)
    {
        if (undo.Find(actionId) is not { } entry || !undo.TryMove(actionId, UndoState.Available, UndoState.Running))
            return null;

        var next = UndoState.Available;
        try
        {
            var arguments = JsonSerializer.Deserialize<Dictionary<string, object?>>(entry.Arguments)!;
            var request = new ActionRequest(entry.Tool, arguments, "undo", entry.GroupId);
            var tool = tools.Find(entry.Tool);
            var action = Record(request, tool);
            if (tool is null)
                return Finish(action, ActionState.Failed, $"Narzędzie „{entry.Tool}” jest teraz niedostępne.");

            var (outcome, answered) = await CallAsync(action, tool, arguments, ActionDecision.Undo, cancellationToken);
            // A refusal is final. A module that did not answer may work later.
            next = outcome.State == ActionState.Done ? UndoState.Undone : answered ? UndoState.Stale : UndoState.Available;
            return outcome;
        }
        finally
        {
            undo.TryMove(actionId, UndoState.Running, next);
        }
    }

    private ActionEntry Record(ActionRequest request, ToolManifest? tool) =>
        journal.Add(request.GroupId ?? Guid.CreateVersion7().ToString(), request.Source, request.Tool,
            JsonSerializer.Serialize(request.Arguments, Json), tool?.Risk ?? ToolManifest.HighestRisk);

    private sealed class PreviewException(string message) : Exception(message);

    /// <summary>An action that cannot be shown would not work either, so the user is not asked about it.</summary>
    private async Task<string> PreviewAsync(string tool, IReadOnlyDictionary<string, object?> arguments, CancellationToken cancellationToken)
    {
        try
        {
            var shown = await tools.CallAsync(tool, arguments, cancellationToken);
            var text = string.Join("\n", shown.Content.OfType<TextContentBlock>().Select(c => c.Text));
            return shown.IsError == true ? throw new PreviewException(text) : text;
        }
        catch (ModuleException ex)
        {
            throw new PreviewException(ex.Message);
        }
    }

    private async Task<ActionDecision> DecideAsync(
        ActionEntry action, ToolManifest tool, IReadOnlyDictionary<string, object?> arguments,
        Action<ActionEntry>? onWaiting, CancellationToken cancellationToken)
    {
        if (tool.Risk < ToolManifest.HighestRisk)
            return ActionDecision.NotNeeded;

        var scope = GrantStore.ScopeOf(tool, arguments);
        if (grants.Covers(action.Tool, scope))
            return ActionDecision.StandingGrant;

        if (tool.Preview is not null)
            action = action with { Preview = await PreviewAsync(tool.Preview, arguments, cancellationToken) };

        using var waiting = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        waiting.CancelAfter(_answerTimeout);
        Answer answer;
        try
        {
            var asking = approver.AskAsync(action, waiting.Token);
            onWaiting?.Invoke(action);
            answer = await asking.WaitAsync(waiting.Token);
        }
        catch (OperationCanceledException) when (waiting.IsCancellationRequested)
        {
            return ActionDecision.Expired;
        }
        catch
        {
            Finish(action, ActionState.Declined, "Nie udało się zapytać użytkownika.", ActionDecision.Expired);
            throw;
        }

        if (answer == Answer.Always)
            grants.Add(action.Tool, scope);

        return answer switch
        {
            Answer.Once => ActionDecision.Once,
            Answer.Always => ActionDecision.Always,
            _ => ActionDecision.Declined,
        };
    }

    /// <summary>Answered is false when the module did not respond, so it is not known whether anything was done.</summary>
    private async Task<(ActionOutcome Outcome, bool Answered)> CallAsync(
        ActionEntry action, ToolManifest tool, IReadOnlyDictionary<string, object?> arguments, ActionDecision decision, CancellationToken cancellationToken)
    {
        journal.Start(action.Id, decision);
        CallToolResult result;
        try
        {
            result = await tools.CallAsync(action.Tool, arguments, cancellationToken);
        }
        catch (ModuleException ex)
        {
            return (Finish(action, ActionState.Failed, ex.Message), false);
        }
        catch
        {
            Finish(action, ActionState.Failed, "Przerwano. Działanie mogło zostać wykonane.");
            throw;
        }

        // Also after an error: a tool that stopped halfway reports how to reverse what it has done.
        if (decision != ActionDecision.Undo && tool.Undo is { } undoTool && result.Meta?[ToolManifest.UndoMetadataKey] is { } undoArguments)
            undo.Add(action.Id, action.GroupId, undoTool, undoArguments.ToJsonString(Json));

        var text = string.Join('\n', result.Content.OfType<TextContentBlock>().Select(c => c.Text));
        return (Finish(action, result.IsError == true ? ActionState.Failed : ActionState.Done, text), true);
    }

    private ActionOutcome Finish(ActionEntry action, ActionState state, string text, ActionDecision? decision = null)
    {
        journal.Finish(action.Id, state, text, decision);
        return new ActionOutcome(action.Id, state, text);
    }
}
