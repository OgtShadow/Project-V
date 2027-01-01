using System.Threading.Channels;
using ProjectV.Contracts;

namespace ProjectV.Client;

public enum AssistantStatus { Ready, Working, Asking, NoModel, NoCore }

/// <param name="FromUser">False for what V says.</param>
public sealed record ChatLine(int Id, bool FromUser, string Text);

/// <summary>Everything that the quick bar, the notification and the window show. All of them get the same picture.</summary>
/// <param name="Notices">What modules said by themselves and the user has not closed yet, oldest first.</param>
/// <param name="Question">Set when the status is <see cref="AssistantStatus.Asking"/>.</param>
public sealed record AssistantView(AssistantStatus Status, IReadOnlyList<ChatLine> Lines, ChatQuestion? Question, IReadOnlyList<Notice> Notices);

/// <summary>Talks to the core for the windows of V. Works on also when all of them are hidden.</summary>
public sealed class Assistant(CoreChat core) : IDisposable
{
    private static readonly TimeSpan CheckEvery = TimeSpan.FromSeconds(5);

    private readonly Channel<string> _commands = Channel.CreateUnbounded<string>();
    private readonly CancellationTokenSource _stop = new();
    private readonly HashSet<string> _known = [];
    private readonly object _lock = new();
    private AssistantView _view = new(AssistantStatus.NoCore, [], null, []);

    /// <summary>Comes from a background thread.</summary>
    public event Action<AssistantView>? Changed;

    public AssistantView View { get { lock (_lock) return _view; } }

    /// <summary>Commands that V has not started yet. They are kept only here, so they are lost when the program ends.</summary>
    public int Waiting => _commands.Reader.Count;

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
        Say(command.Trim(), fromUser: true);
        _commands.Writer.TryWrite(command.Trim());
    }

    /// <summary>The result of the action comes as the next line of V.</summary>
    public async Task AnswerAsync(string actionId, ConsentAnswer answer)
    {
        try
        {
            // The window may still show an older question, so the identifier decides.
            if (!await core.AnswerAsync(actionId, answer, _stop.Token))
                Say("To pytanie już wygasło.");
        }
        catch (HttpRequestException)
        {
            Say(NoConnection, status: AssistantStatus.NoCore);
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

    private const string NoConnection = "Nie mam połączenia z rdzeniem. Sprawdź, czy Docker działa.";

    private async Task TalkAsync()
    {
        try
        {
            await foreach (var command in _commands.Reader.ReadAllAsync(_stop.Token))
            {
                Change(v => v with { Status = AssistantStatus.Working });
                try
                {
                    var reply = await core.SendAsync(command, _stop.Token);
                    while (reply.Question is { } question)
                    {
                        Change(v => v with { Status = AssistantStatus.Asking, Question = question });
                        reply = await core.NextAsync(_stop.Token);
                        Change(v => v with { Status = AssistantStatus.Working, Question = null });
                    }

                    Say(reply.Text ?? "", status: reply.ModelAvailable ? AssistantStatus.Ready : AssistantStatus.NoModel);
                }
                catch (Exception ex) when (ex is HttpRequestException or IOException)
                {
                    Say(NoConnection, status: AssistantStatus.NoCore);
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
                Change(v => v.Status is AssistantStatus.Working or AssistantStatus.Asking ? v : v with { Status = status });
                await Task.Delay(CheckEvery, _stop.Token);
            }
        }
        catch (OperationCanceledException)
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
                    await core.ListenAsync(Add, _stop.Token);
                }
                catch (Exception) when (!_stop.IsCancellationRequested)
                {
                    // The icon already shows that the core does not answer.
                }

                await Task.Delay(TimeSpan.FromSeconds(1), _stop.Token);
            }
        }
        catch (OperationCanceledException)
        {
        }

        void Add(Notice notice) => Change(v => _known.Add(notice.Id) ? v with { Notices = [.. v.Notices, notice] } : v);
    }

    private void Say(string text, bool fromUser = false, AssistantStatus? status = null) => Change(v => v with
    {
        Lines = [.. v.Lines, new ChatLine(v.Lines.Count + 1, fromUser, text)],
        Status = status ?? v.Status,
        Question = status is null ? v.Question : null,
    });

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
