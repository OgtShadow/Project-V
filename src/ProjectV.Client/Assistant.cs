using System.Threading.Channels;
using ProjectV.Contracts;

namespace ProjectV.Client;

public enum AssistantStatus { Ready, Working, Asking, NoModel, NoCore }

/// <param name="Number">Null for what only this program knows, e.g. that there is no connection.</param>
/// <param name="Group">What V did for this answer and can be undone together.</param>
public sealed record ChatLine(long? Number, MessageKind Kind, string Text, DateTimeOffset At, string? Group = null);

/// <summary>Everything that the quick bar, the notification and the window show. All of them get the same picture.</summary>
/// <param name="Lines">The newest part of the conversation. Earlier messages come from <see cref="Assistant.EarlierAsync"/>.</param>
/// <param name="Queue">Commands that V has not started yet. Null before the core has told it.</param>
/// <param name="Answer">The last thing V said since this program started.</param>
/// <param name="Notices">What modules said by themselves and the user has not closed yet, oldest first.</param>
/// <param name="Task">Steps of the newest command, also after it has ended.</param>
/// <param name="Question">Set when the status is <see cref="AssistantStatus.Asking"/>.</param>
public sealed record AssistantView(
    AssistantStatus Status, IReadOnlyList<ChatLine> Lines, QueueView? Queue, ChatQuestion? Question,
    ChatLine? Answer, IReadOnlyList<Notice> Notices, ContextUse? Context = null, TaskSteps? Task = null);

/// <summary>Null when the core does not answer, so what was known before stays.</summary>
public sealed record TypingHelp(IReadOnlyList<string>? History, IReadOnlyList<string>? Commands);

/// <summary>Talks to the core for the windows of V. Works on also when all of them are hidden.</summary>
public sealed class Assistant(CoreChat core) : IDisposable
{
    private const int MaxLines = 200;
    private static readonly TimeSpan CheckEvery = TimeSpan.FromSeconds(5);

    private readonly Channel<string> _commands = Channel.CreateUnbounded<string>();
    private readonly CancellationTokenSource _stop = new();
    private readonly HashSet<string> _known = [];
    private readonly object _lock = new();
    private string? _answered; // this question does not come back, even if an older picture still has it
    private AssistantView _view = new(AssistantStatus.NoCore, [], null, null, null, []);

    /// <summary>Comes from a background thread.</summary>
    public event Action<AssistantView>? Changed;

    public AssistantView View { get { lock (_lock) return _view; } }

    public void Start()
    {
        _ = TalkAsync();
        _ = WatchAsync();
        _ = ListenAsync();
    }

    public void Dispose() => _stop.Cancel();

    /// <summary>A command given while V is busy waits for its turn.</summary>
    public void Send(string command)
    {
        if (string.IsNullOrWhiteSpace(command))
            return;
        _commands.Writer.TryWrite(command.Trim());
    }

    public Task PauseQueueAsync(bool pause) => TryAsync(() => core.PauseQueueAsync(pause, _stop.Token));

    /// <param name="place">New place, counted from 0. Null removes the command.</param>
    public Task MoveInQueueAsync(long number, int? place) => TryAsync(() => core.MoveInQueueAsync(number, place, _stop.Token));

    private async Task TryAsync(Func<Task> change)
    {
        try
        {
            await change();
        }
        catch (HttpRequestException)
        {
            Say(NoConnection);
        }
        catch (OperationCanceledException)
        {
        }
    }

    /// <summary>Ends what V does now and pauses the commands that wait.</summary>
    public async Task StopAsync()
    {
        try
        {
            await core.StopAsync(_stop.Token);
        }
        catch (HttpRequestException)
        {
            Say(NoConnection, AssistantStatus.NoCore);
        }
        catch (OperationCanceledException)
        {
        }
    }

    /// <summary>Messages from before the given one, or those with the searched words. Empty when the core does not answer.</summary>
    public async Task<IReadOnlyList<ChatLine>> EarlierAsync(long? before, string? search)
    {
        try
        {
            return [.. (await core.MessagesAsync(before, search, _stop.Token)).Select(Line)];
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            return [];
        }
    }

    /// <summary>The newest actions that can be undone.</summary>
    public async Task<IReadOnlyList<DoneAction>> RecentAsync()
    {
        try
        {
            return await core.UndoableAsync(_stop.Token);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            return [];
        }
    }

    /// <summary>For the sections of the window.</summary>
    /// <returns>Null when the core does not answer.</returns>
    public async Task<object?> AskAsync(HttpMethod method, string path, object? body = null)
    {
        try
        {
            return await core.AskAsync(method, path, body, _stop.Token);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            return null;
        }
    }

    /// <summary>Undoes everything that was done for one answer. The result is the next thing that V says.</summary>
    public async Task UndoGroupAsync(string group)
    {
        try
        {
            var text = await core.UndoGroupAsync(group, _stop.Token);
            Change(v => v with { Answer = new ChatLine(null, MessageKind.V, text, DateTimeOffset.Now) });
        }
        catch (HttpRequestException)
        {
            Say(NoConnection);
        }
        catch (OperationCanceledException)
        {
        }
    }

    /// <returns>True when it is undone. Otherwise V says why not.</returns>
    public async Task<object?> UndoAsync(string actionId)
    {
        try
        {
            if (await core.UndoAsync(actionId, _stop.Token) is not { } problem)
                return true;
            Say($"Nie udało się cofnąć: {problem}");
        }
        catch (HttpRequestException)
        {
            Say(NoConnection);
        }
        catch (OperationCanceledException)
        {
        }
        return false;
    }

    /// <summary>What the field for typing can suggest: earlier commands, the newest first, and the names of the basic ones and of the routines.</summary>
    public async Task<TypingHelp> TypingAsync()
    {
        try
        {
            var said = await core.SaidAsync(_stop.Token);
            return new([.. said.Select(m => m.Text).Where(t => !t.Contains('\n')).Reverse().Distinct()], [
                .. (await CommandsAsync()).Select(c => c.Name),
                .. (await core.AskAsync(HttpMethod.Get, "/routines", null, _stop.Token))?.EnumerateArray().Select(r => r.GetProperty("name").GetString()!) ?? [],
            ]);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            return new(null, null);
        }
    }

    /// <summary>Empty when the core does not answer.</summary>
    public async Task<IReadOnlyList<ChatCommand>> CommandsAsync()
    {
        try
        {
            return await core.CommandsAsync(_stop.Token);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            return [];
        }
    }

    /// <summary>The result of the action comes as the next line of V.</summary>
    public async Task AnswerAsync(string actionId, ConsentAnswer answer)
    {
        // At once, because the core answers only when the action has ended.
        Change(v =>
        {
            _answered = actionId;
            return Current(v);
        });
        try
        {
            // The window may still show an older question, so the identifier decides.
            if (!await core.AnswerAsync(actionId, answer, _stop.Token))
                Say("To pytanie już wygasło.");
        }
        catch (HttpRequestException)
        {
            Say(NoConnection, AssistantStatus.NoCore);
        }
        catch (OperationCanceledException)
        {
        }
    }

    /// <param name="action">Button under the notice. Null only closes it.</param>
    public async Task CloseNoticeAsync(string id, int? action = null)
    {
        if (View.Notices.FirstOrDefault(n => n.Id == id) is not { } notice)
            return;
        Change(v => v with { Notices = [.. v.Notices.Where(n => n.Id != id)] });
        try
        {
            // First the action, so that a failure between the two shows the notice again instead of losing it.
            if (action is { } index && await core.RunToolAsync(notice.Actions[index].Tool, notice.Actions[index].Arguments, _stop.Token) is { } problem)
                Say($"„{notice.Actions[index].Label}” się nie udało: {problem}");
            await core.CloseNoticeAsync(id, _stop.Token);
        }
        catch (HttpRequestException)
        {
            Change(v => v with { Notices = [notice, .. v.Notices] });
            Say(NoConnection);
        }
        catch (OperationCanceledException)
        {
        }
    }

    /// <summary>Tells if the core is only not ready yet, e.g. after the start of the computer.</summary>
    public Func<bool>? CoreStarting { get; init; }

    private string NoConnection => CoreStarting?.Invoke() == true
        ? "Docker jeszcze się uruchamia. Połączę się sam, spróbuj za chwilę."
        : "Nie mam połączenia z rdzeniem. Sprawdź, czy Docker działa.";

    private async Task TalkAsync()
    {
        try
        {
            await foreach (var command in _commands.Reader.ReadAllAsync(_stop.Token))
            {
                try
                {
                    // The text itself comes with the messages of the conversation.
                    if (await core.QueueAsync(command, _stop.Token) is { } answer)
                        Change(v => v with { Answer = new ChatLine(null, MessageKind.V, answer, DateTimeOffset.Now) });
                }
                catch (Exception ex) when (ex is HttpRequestException or IOException)
                {
                    Change(v => v with { Lines = [.. v.Lines, new ChatLine(null, MessageKind.User, command, DateTimeOffset.Now)] });
                    Say(NoConnection, AssistantStatus.NoCore);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    /// <summary>Keeps the icon true when nobody talks to V.</summary>
    private async Task WatchAsync()
    {
        try
        {
            while (true)
            {
                var health = await core.CheckAsync(_stop.Token);
                var status = health is null ? AssistantStatus.NoCore : health.Model ? AssistantStatus.Ready : AssistantStatus.NoModel;
                if (health is not null && View.Context is null)
                    await CountAsync();
                Change(v => v.Status is AssistantStatus.Working or AssistantStatus.Asking ? v : v with { Status = status });
                await Task.Delay(CheckEvery, _stop.Token);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task CountAsync()
    {
        try
        {
            var context = await core.ContextAsync(_stop.Token);
            Change(v => v with { Context = context });
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
        }
    }

    private async Task ListenAsync()
    {
        try
        {
            while (true)
            {
                try
                {
                    await core.ListenAsync(Add, AddMessage, SetTask, SetQueue, SetAnswer, _stop.Token);
                }
                catch (Exception) when (!_stop.IsCancellationRequested)
                {
                    // The icon already shows that the core does not answer.
                }

                if (View.Status is AssistantStatus.Working or AssistantStatus.Asking)
                    Say(NoConnection, AssistantStatus.NoCore);

                await Task.Delay(TimeSpan.FromSeconds(1), _stop.Token);
            }
        }
        catch (OperationCanceledException)
        {
        }

        void AddMessage(Message message) => Change(v =>
        {
            if (v.Lines.Any(l => l.Number == message.Number))
                return v;
            var place = v.Lines.Count;
            while (place > 0 && !(v.Lines[place - 1].Number < message.Number))
                place--;
            if (place == 0 && v.Lines.Count > 0 && v.Lines.All(l => l.Number is null))
                place = v.Lines.Count;
            List<ChatLine> lines = [.. v.Lines];
            lines.Insert(place, Line(message));
            return v with
            {
                Lines = [.. lines.TakeLast(MaxLines)],
                // V has just forgotten a part, and the new size is known after the next answer.
                Context = message.Kind is MessageKind.Summary or MessageKind.Topic ? null : v.Context,
            };
        });

        void SetQueue(QueueView queue) => Change(v => v.Queue is null || v.Queue.Version < queue.Version ? Current(v with { Queue = queue }) : v);

        void SetAnswer(ChatReply answer) => Change(v => v with { Answer = new ChatLine(null, MessageKind.V, answer.Text ?? "", DateTimeOffset.Now, answer.Group) });

        void SetTask(TaskSteps? task, bool live)
        {
            Change(v =>
            {
                if (task is null)
                    return Current(v with { Task = null });
                if (v.Task is not null && v.Task.Number >= task.Number)
                    return v;
                if (!task.Ended)
                    return Current(v with { Task = task });
                // An answer from before this program started must not jump out again.
                var seen = live || (v.Task is { Ended: false } before && before.Group == task.Group);
                return Current(v with
                {
                    Task = task,
                    Status = task.Answer!.ModelAvailable ? AssistantStatus.Ready : AssistantStatus.NoModel,
                    Answer = seen ? new ChatLine(null, MessageKind.V, task.Answer.Text ?? "", DateTimeOffset.Now, task.Answer.Group) : v.Answer,
                });
            });
            if (task is { Ended: true })
                _ = CountAsync();
        }

        void Add(Notice notice)
        {
            Change(v => _known.Add(notice.Id) ? v with { Notices = [.. v.Notices, notice] } : v);
            if (notice.Until is { } until)
                _ = ForgetAsync(notice.Id, until - DateTimeOffset.Now);
        }
    }

    private async Task ForgetAsync(string id, TimeSpan after)
    {
        try
        {
            await Task.Delay(after > TimeSpan.Zero ? after : TimeSpan.Zero, _stop.Token);
            Change(v => v with { Notices = [.. v.Notices.Where(n => n.Id != id)] });
        }
        catch (OperationCanceledException)
        {
        }
    }

    /// <summary>The status and the question follow from what V does and what waits. The current task asks first.</summary>
    private AssistantView Current(AssistantView view)
    {
        var question = new[] { view.Task?.Question }.Concat(view.Queue?.Commands.Select(c => c.Question) ?? [])
            .FirstOrDefault(q => q is not null && q.ActionId != _answered);
        var status = question is not null ? AssistantStatus.Asking
            : view.Task is { Ended: false } ? AssistantStatus.Working
            : view.Status is AssistantStatus.Working or AssistantStatus.Asking ? AssistantStatus.Ready
            : view.Status;
        return view with { Question = question, Status = status };
    }

    private static ChatLine Line(Message message) => new(message.Number, message.Kind, message.Text, message.At, message.Group);

    /// <summary>After other data was put in the place of the old one. The rest comes with the new connection.</summary>
    public void Forget()
    {
        lock (_lock)
        {
            _known.Clear();
            Change(_ => new(AssistantStatus.NoCore, [], null, null, null, []));
        }
    }

    /// <summary>Something that only this program knows.</summary>
    private void Say(string text, AssistantStatus? status = null)
    {
        var line = new ChatLine(null, MessageKind.V, text, DateTimeOffset.Now);
        Change(v => v with
        {
            Lines = [.. v.Lines, line],
            Answer = line,
            Status = status ?? v.Status,
            Question = status is null ? v.Question : null,
        });
    }

    private void Change(Func<AssistantView, AssistantView> change)
    {
        lock (_lock)
        {
            var next = change(_view);
            if (next == _view)
                return;
            _view = next;
            // Inside the lock, so that the windows get the changes in order.
            Changed?.Invoke(next);
        }
    }
}
