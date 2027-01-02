using System.Threading.Channels;
using ProjectV.Contracts;
using ProjectV.Core.Chat;
using ProjectV.Core.Guard;

namespace ProjectV.Core.Queue;

/// <summary>Does the waiting commands one by one. The windows see the progress in <see cref="CurrentTask"/>.</summary>
public sealed class QueueWorker(QueueStore queue, ChatService chat, ILogger<QueueWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // One signal is enough, because after it everything that waits is done.
        var changes = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });
        queue.Changed += _ => changes.Writer.TryWrite(true);
        changes.Writer.TryWrite(true);

        await foreach (var _ in changes.Reader.ReadAllAsync(stoppingToken))
        {
            while (queue.CanStart)
            {
                // The console of the user may talk to V beside the queue.
                await chat.UntilFreeAsync(stoppingToken);
                if (queue.Take() is { } taken)
                    await DoAsync(taken.Command, taken.Approvals, stoppingToken);
            }
        }
    }

    private async Task DoAsync(QueuedCommand command, IReadOnlyList<Approval> approvals, CancellationToken cancellationToken)
    {
        try
        {
            ChatReply? reply;
            while ((reply = await chat.SendAsync(command.Text, cancellationToken, approvals)) is null)
                await chat.UntilFreeAsync(cancellationToken);
            while (reply?.Question is not null)
                reply = await chat.NextAsync(cancellationToken);
            // Without the model all the others would fail too.
            if (reply is { ModelAvailable: false })
                queue.PauseWaiting();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogError(ex, "Polecenie z kolejki się nie udało");
            queue.PauseWaiting();
        }
    }
}
