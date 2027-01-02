using System.Threading.Channels;
using ProjectV.Contracts;
using ProjectV.Core.Chat;
using ProjectV.Core.Guard;

namespace ProjectV.Core.Queue;

/// <summary>
/// Looks at commands while they wait: the model plans them, but nothing is done.
/// A short command is then finished at once, and the others get their consents before the user goes away.
/// </summary>
public sealed class QueuePlanner(QueueStore queue, ChatService chat, CurrentTask task, WaitingActions actions, ILogger<QueuePlanner> log) : BackgroundService
{
    private readonly HashSet<long> _seen = [];

    /// <summary>An answer that did not wait for its turn.</summary>
    public event Action<ChatReply>? Answered;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var changes = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });
        queue.Changed += _ => changes.Writer.TryWrite(true);
        task.Changed += _ => changes.Writer.TryWrite(true); // V has just become busy

        await foreach (var _ in changes.Reader.ReadAllAsync(stoppingToken))
        {
            // When V is free, the first command starts right away and asks by itself. After a restart the user decides first.
            while (chat.Busy && queue.View.Commands.FirstOrDefault(c => !_seen.Contains(c.Number)) is { } command)
            {
                _seen.Add(command.Number);
                using var gone = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                void Watch(QueueView view)
                {
                    if (view.Commands.All(c => c.Number != command.Number))
                        gone.Cancel();
                }

                queue.Changed += Watch;
                try
                {
                    await PlanAsync(command, gone.Token);
                }
                catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
                {
                    // Its turn has come or the user has removed it.
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // The command still waits, and V asks when its turn comes.
                    log.LogWarning("Nie udało się zaplanować polecenia z kolejki: {Reason}", ex.Message);
                }
                finally
                {
                    queue.Changed -= Watch;
                }
            }
        }
    }

    private async Task PlanAsync(QueuedCommand command, CancellationToken cancellationToken)
    {
        if (BasicCommands.NeedsItsTurn(command.Text) || await chat.PlanAsync(command.Text, cancellationToken) is not { } plan)
            return;

        if (plan.Actions.Count == 0 || plan.Actions is [{ Risk: < 2 }])
        {
            // Only the one who takes the command out may do it.
            if (queue.Remove(command.Number))
                Answered?.Invoke(await chat.FinishPlannedAsync(command.Text, plan));
            return;
        }

        var approvals = new List<Approval>();
        foreach (var action in plan.Actions.Where(a => a.Risk == 2))
        {
            string? asked = null;
            await using var removed = cancellationToken.Register(() => { if (asked is not null) _ = actions.AnswerAsync(asked, Answer.No); });
            var (allowed, approval) = await actions.AskAheadAsync(new(action.Tool, action.Arguments, "queue", plan.Group), entry =>
            {
                asked = entry.Id;
                queue.SetConsent(command.Number, QueuedConsent.Asking, chat.Describe(entry, action.Arguments) with { For = command.Text });
            });
            if (!allowed)
            {
                if (queue.Remove(command.Number))
                    Answered?.Invoke(chat.Say($"Pomijam „{command.Text}”, bo nie było zgody."));
                return;
            }

            if (approval is not null)
                approvals.Add(approval);
        }

        queue.SetConsent(command.Number, approvals.Count > 0 ? QueuedConsent.Given : QueuedConsent.NotNeeded, approvals: approvals);
    }
}
