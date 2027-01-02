using System.Collections.Concurrent;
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
/// <param name="Approved">Consents given in advance. Each of them is used once.</param>
/// <param name="InRoutine">A step of a routine that the user has agreed to as a whole.</param>
/// <param name="AlwaysAsk">A step that the user wants to be asked about each time, no matter what was agreed.</param>
public sealed record ActionRequest(
    string Tool, IReadOnlyDictionary<string, object?> Arguments, string Source, string? GroupId = null, ICollection<Approval>? Approved = null,
    bool InRoutine = false, bool AlwaysAsk = false);

/// <summary>A consent for an action that will run later. It counts only for the same thing that the user saw.</summary>
public sealed record Approval(string Tool, string What);

public sealed record ActionOutcome(string ActionId, ActionState State, string Text);

/// <summary>The only way to call a tool: checks the risk, asks the user when needed and writes both journals.</summary>
public sealed class ActionGuard(
    IToolSource tools, IApprover approver, GrantStore grants, ActionJournal journal, UndoJournal undo, TimeSpan? answerTimeout = null)
{
    /// <summary>Keeps Polish letters readable in the journal and in questions.</summary>
    public static readonly JsonSerializerOptions Json = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>Groups of actions in which the model has read a text of somebody else. They end with their message, so nothing has to survive a restart.</summary>
    private readonly ConcurrentDictionary<string, bool> _foreign = new();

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
        // The user may look after the data of a module also when V does not use it.
        if (request.Source != "window" && tools.SwitchedOff(request.Tool) is { } module)
            return Finish(action, ActionState.Failed, $"Moduł „{module}” jest wyłączony w Ustawieniach.");

        ActionDecision decision;
        try
        {
            decision = (await DecideAsync(action, tool, request, onWaiting, cancellationToken)).Decision;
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

    /// <summary>Asks the user about an action that will run later. Nothing is done, so only a refusal is written in the journal.</summary>
    /// <returns>The approval is null when none is needed.</returns>
    public async Task<(bool Allowed, Approval? Approval)> AskAheadAsync(
        ActionRequest request, Action<ActionEntry> onWaiting, CancellationToken cancellationToken = default)
    {
        if (tools.Find(request.Tool) is not { } tool || tools.SwitchedOff(request.Tool) is not null)
            return (true, null); // the action itself will say what is wrong
        var action = new ActionEntry(Guid.CreateVersion7().ToString(), request.GroupId ?? "", request.Source, request.Tool,
            JsonSerializer.Serialize(request.Arguments, Json), tool.Risk, ActionState.Waiting, null, null, default, null);
        try
        {
            var (decision, approval) = await DecideAsync(action, tool, request, onWaiting, cancellationToken);
            if (decision is not (ActionDecision.Declined or ActionDecision.Expired))
                return (true, decision == ActionDecision.Once ? approval : null);
            Finish(Record(request, tool), ActionState.Declined, "Brak zgody na działanie z kolejki.", decision);
            return (false, null);
        }
        catch (PreviewException)
        {
            return (true, null);
        }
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

    /// <summary>True when the user is asked only because of a text of somebody else.</summary>
    public bool AsksAfterForeign(ActionEntry action, string scope) =>
        _foreign.ContainsKey(action.GroupId) && (action.Risk < ToolManifest.HighestRisk || grants.Covers(action.Tool, scope));

    /// <summary>Something that the user can undo needs no consent, unless a text of somebody else could plant it in the memory of V.</summary>
    public bool NeedsConsent(string tool, int risk, string? groupId) =>
        risk == ToolManifest.HighestRisk || risk > 0 && groupId is not null && _foreign.ContainsKey(groupId) && tools.Remembers(tool);

    private ActionEntry Record(ActionRequest request, ToolManifest? tool) =>
        journal.Add(request.GroupId ?? Guid.CreateVersion7().ToString(), request.Source, request.Tool,
            JsonSerializer.Serialize(request.Arguments, Json), tool?.Risk ?? ToolManifest.HighestRisk);

    private sealed class PreviewException(string message) : Exception(message);

    /// <summary>An action that cannot be shown would not work either, so the user is not asked about it.</summary>
    private async Task<(string Text, string? Fingerprint)> PreviewAsync(string tool, IReadOnlyDictionary<string, object?> arguments, CancellationToken cancellationToken)
    {
        try
        {
            var shown = await tools.CallAsync(tool, arguments, cancellationToken);
            var text = string.Join("\n", shown.Content.OfType<TextContentBlock>().Select(c => c.Text));
            return shown.IsError == true ? throw new PreviewException(text) : (text, (string?)shown.Meta?[ToolManifest.FingerprintMetadataKey]);
        }
        catch (ModuleException ex)
        {
            throw new PreviewException(ex.Message);
        }
    }

    private async Task<(ActionDecision Decision, Approval? Approval)> DecideAsync(
        ActionEntry action, ToolManifest tool, ActionRequest request,
        Action<ActionEntry>? onWaiting, CancellationToken cancellationToken)
    {
        var alwaysAsk = request.AlwaysAsk || tool.AlwaysAsk;
        if (!alwaysAsk && !NeedsConsent(action.Tool, tool.Risk, action.GroupId))
            return (ActionDecision.NotNeeded, null);
        if (request.InRoutine && !alwaysAsk)
            return (ActionDecision.Routine, null);

        var arguments = request.Arguments;
        var scope = GrantStore.ScopeOf(tool, arguments);
        if (!alwaysAsk && grants.Covers(action.Tool, scope) && !_foreign.ContainsKey(action.GroupId))
            return (ActionDecision.StandingGrant, null);

        string? fingerprint = null;
        if (tool.Preview is not null)
        {
            (var text, fingerprint) = await PreviewAsync(tool.Preview, arguments, cancellationToken);
            action = action with { Preview = text };
        }

        // The number of a plan is new each time, and the text may hide a difference, so a module can give a fingerprint of the whole plan.
        var approval = new Approval(action.Tool, fingerprint is null ? $"{action.Arguments}\n{action.Preview}" : $"{scope}\n{fingerprint}");
        if (request.Approved?.Remove(approval) == true)
            return (ActionDecision.Once, approval);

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
            return (ActionDecision.Expired, null);
        }
        catch
        {
            Finish(action, ActionState.Declined, "Nie udało się zapytać użytkownika.", ActionDecision.Expired);
            throw;
        }

        if (answer == Answer.Always && (alwaysAsk || tool.Risk < ToolManifest.HighestRisk))
            answer = Answer.Once; // the next time there is nothing to ask about
        if (answer == Answer.Always)
            grants.Add(action.Tool, scope);

        return answer switch
        {
            Answer.Once => (ActionDecision.Once, approval),
            Answer.Always => (ActionDecision.Always, null),
            _ => (ActionDecision.Declined, null),
        };
    }

    /// <summary>Answered is false when the module did not respond, so it is not known whether anything was done.</summary>
    private async Task<(ActionOutcome Outcome, bool Answered)> CallAsync(
        ActionEntry action, ToolManifest tool, IReadOnlyDictionary<string, object?> arguments, ActionDecision decision, CancellationToken cancellationToken,
        bool mayNeed = true)
    {
        if (tool.Foreign)
            _foreign[action.GroupId] = true;
        journal.Start(action.Id, decision);
        CallToolResult result;
        var problem = "";
        try
        {
            result = await tools.CallAsync(action.Tool, arguments, cancellationToken);
            if (mayNeed && NeededBy(action, result) is { } needed)
            {
                var first = await RunNeededAsync(action, needed, cancellationToken);
                if (first.State == ActionState.Done)
                    result = await tools.CallAsync(action.Tool, arguments, cancellationToken);
                else
                    problem = $"\n{first.Text}";
            }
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

        var text = string.Join('\n', result.Content.OfType<TextContentBlock>().Select(c => c.Text)) + problem;
        return (Finish(action, result.IsError == true ? ActionState.Failed : ActionState.Done, text), true);
    }

    /// <summary>A module may ask only for what its module.json names. Nothing that needs a consent, because the user agreed to something else.</summary>
    private NeededTool? NeededBy(ActionEntry action, CallToolResult result)
    {
        if (result.IsError != true || result.Meta?[NeededTool.MetadataKey] is not { } meta)
            return null;
        var needed = meta.Deserialize<NeededTool>(JsonSerializerOptions.Web);
        return needed is not null && tools.MayUse(action.Tool, needed.Tool) && tools.SwitchedOff(needed.Tool) is null && tools.Find(needed.Tool) is { Risk: < ToolManifest.HighestRisk } ? needed : null;
    }

    /// <summary>An entry of its own in both journals, in the same group. What this tool needs is not run, so modules cannot call each other in a circle.</summary>
    private async Task<ActionOutcome> RunNeededAsync(ActionEntry action, NeededTool needed, CancellationToken cancellationToken)
    {
        var arguments = needed.Arguments.ToDictionary(a => a.Key, object? (a) => a.Value);
        var tool = tools.Find(needed.Tool)!;
        var first = Record(new(needed.Tool, arguments, "uses", action.GroupId), tool);
        return (await CallAsync(first, tool, arguments, ActionDecision.NotNeeded, cancellationToken, mayNeed: false)).Outcome;
    }

    private ActionOutcome Finish(ActionEntry action, ActionState state, string text, ActionDecision? decision = null)
    {
        journal.Finish(action.Id, state, text, decision);
        return new ActionOutcome(action.Id, state, text);
    }
}
