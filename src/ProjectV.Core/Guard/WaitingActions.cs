using System.Collections.Concurrent;
using ProjectV.Core.Journal;

namespace ProjectV.Core.Guard;

/// <summary>Questions that wait for an answer sent by a client of the user.</summary>
public sealed class UserQuestions : IApprover
{
    private readonly ConcurrentDictionary<string, TaskCompletionSource<Answer>> _questions = new();

    public Task<Answer> AskAsync(ActionEntry action, CancellationToken cancellationToken)
    {
        var question = new TaskCompletionSource<Answer>(TaskCreationOptions.RunContinuationsAsynchronously);
        _questions[action.Id] = question;
        cancellationToken.Register(() => _questions.TryRemove(action.Id, out _));
        return question.Task;
    }

    /// <summary>False when nothing waits for this answer, also when it was given before.</summary>
    public bool TryAnswer(string actionId, Answer answer) =>
        _questions.TryRemove(actionId, out var question) && question.TrySetResult(answer);
}

/// <summary>Runs actions for clients that do not want to hold a request open while the user thinks.</summary>
public sealed class WaitingActions(ActionGuard guard, UserQuestions questions, IHostApplicationLifetime lifetime)
{
    private readonly ConcurrentDictionary<string, Task<ActionOutcome>> _running = new();

    /// <summary>Returns when the action has finished or when it waits for the user.</summary>
    public async Task<ActionOutcome> RunAsync(ActionRequest request)
    {
        var waiting = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        // A client that disconnects must not stop an action halfway.
        var run = guard.RunAsync(request, action => waiting.TrySetResult(action.Id), lifetime.ApplicationStopping);
        if (await Task.WhenAny(run, waiting.Task) == run)
            return await run;

        var id = await waiting.Task;
        _running[id] = run;
        _ = run.ContinueWith(_ => _running.TryRemove(id, out Task<ActionOutcome>? _), TaskScheduler.Default);
        return new ActionOutcome(id, ActionState.Waiting, "Działanie czeka na zgodę.");
    }

    /// <returns>The result of the action, or null when it does not wait for an answer.</returns>
    public async Task<ActionOutcome?> AnswerAsync(string actionId, Answer answer)
    {
        _running.TryGetValue(actionId, out var run);
        return run is not null && questions.TryAnswer(actionId, answer) ? await run : null;
    }
}
