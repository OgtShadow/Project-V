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

/// <summary>Runs actions and lets a client of the user answer the questions.</summary>
public sealed class WaitingActions(ActionGuard guard, UserQuestions questions, IHostApplicationLifetime lifetime)
{
    private readonly ConcurrentDictionary<string, TaskCompletionSource<ActionOutcome>> _asked = new();

    /// <summary>For clients that do not want to hold a request open: returns when the action has finished or waits for the user.</summary>
    public async Task<ActionOutcome> RunAsync(ActionRequest request)
    {
        var waiting = new TaskCompletionSource<ActionOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);
        var run = RunToEndAsync(request, action =>
            waiting.TrySetResult(new ActionOutcome(action.Id, ActionState.Waiting, $"Działanie czeka na zgodę.\n{action.Preview}".Trim())));
        return await await Task.WhenAny(run, waiting.Task);
    }

    /// <param name="onWaiting">Called when the action waits for the user. From then on <see cref="AnswerAsync"/> accepts the answer.</param>
    /// <param name="onStarted">Called when the action is allowed and begins.</param>
    public async Task<ActionOutcome> RunToEndAsync(ActionRequest request, Action<ActionEntry> onWaiting, Action? onStarted = null)
    {
        string? asked = null;
        ActionOutcome? outcome = null;
        try
        {
            // A client that disconnects must not stop an action halfway.
            return outcome = await guard.RunAsync(request, action =>
            {
                asked = action.Id;
                _asked[asked] = new(TaskCreationOptions.RunContinuationsAsynchronously);
                onWaiting(action);
            }, lifetime.ApplicationStopping, onStarted);
        }
        finally
        {
            if (asked is not null && _asked.TryRemove(asked, out var finished))
            {
                if (outcome is null)
                    finished.TrySetCanceled();
                else
                    finished.TrySetResult(outcome);
            }
        }
    }

    /// <returns>The result of the action, or null when it does not wait for an answer.</returns>
    public async Task<ActionOutcome?> AnswerAsync(string actionId, Answer answer) =>
        _asked.TryGetValue(actionId, out var finished) && questions.TryAnswer(actionId, answer) ? await finished.Task : null;
}
