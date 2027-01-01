using System.Globalization;
using ProjectV.Contracts;
using ProjectV.Core.Guard;
using ProjectV.Core.Storage;

namespace ProjectV.Core.Queue;

/// <summary>Commands that wait for their turn. They survive a restart, but then wait until the user resumes them.</summary>
public sealed class QueueStore
{
    private const int MostCommands = 50;

    private readonly Database _database;
    private readonly TimeProvider _time;
    private readonly object _lock = new();

    /// <summary>Not kept after a restart, because the world may have changed and the user is there to resume the queue.</summary>
    private readonly Dictionary<long, (QueuedConsent Consent, ChatQuestion? Question, IReadOnlyList<Approval> Approvals)> _consents = [];
    private QueueView _view;

    public QueueStore(Database database, TimeProvider time)
    {
        (_database, _time) = (database, time);
        var waiting = Read();
        // Starts from the clock, so that the versions grow also after a restart.
        _view = new(time.GetUtcNow().ToUnixTimeMilliseconds(), Paused: waiting.Count > 0, waiting);
    }

    /// <summary>Called inside a lock, so the pictures come in order.</summary>
    public event Action<QueueView>? Changed;

    public QueueView View { get { lock (_lock) return _view; } }

    /// <returns>Null when too many commands wait already.</returns>
    public QueuedCommand? Add(string text)
    {
        lock (_lock)
        {
            if (_view.Commands.Count >= MostCommands)
                return null;
            _database.Execute(
                "INSERT INTO queue (text, at, place) VALUES ($text, $at, (SELECT COALESCE(MAX(place), 0) + 1 FROM queue))",
                ("$text", text), ("$at", _time.GetUtcNow().ToString("O")));
            Change(_view.Paused);
            return _view.Commands[^1];
        }
    }

    /// <summary>Takes the first command out. From now on it never starts again by itself, because a part of it may be done already.</summary>
    /// <returns>Null when nothing can start now.</returns>
    public (QueuedCommand Command, IReadOnlyList<Approval> Approvals)? Take()
    {
        lock (_lock)
        {
            if (Next is not { } next)
                return null;
            var approvals = _consents.GetValueOrDefault(next.Number).Approvals ?? [];
            Remove(next.Number);
            return (next, approvals);
        }
    }

    public bool CanStart { get { lock (_lock) return Next is not null; } }

    /// <summary>A command that waits for the answer of the user lets the others go first.</summary>
    private QueuedCommand? Next => _view.Paused ? null : _view.Commands.FirstOrDefault(c => c.Consent != QueuedConsent.Asking);

    public void SetConsent(long number, QueuedConsent consent, ChatQuestion? question = null, IReadOnlyList<Approval>? approvals = null)
    {
        lock (_lock)
        {
            if (_view.Commands.All(c => c.Number != number))
                return;
            _consents[number] = (consent, question, approvals ?? []);
            Change(_view.Paused);
        }
    }

    /// <returns>False when the command does not wait any more.</returns>
    public bool Remove(long number)
    {
        lock (_lock)
        {
            if (_database.Execute("DELETE FROM queue WHERE number = $number", ("$number", number)) == 0)
                return false;
            _consents.Remove(number);
            Change(_view.Paused);
            return true;
        }
    }

    /// <returns>False when the command does not wait any more.</returns>
    public bool Move(long number, int place)
    {
        lock (_lock)
        {
            var order = _view.Commands.Select(c => c.Number).ToList();
            if (!order.Remove(number))
                return false;
            order.Insert(Math.Clamp(place, 0, order.Count), number);
            _database.Execute(
                $"UPDATE queue SET place = CASE number {string.Concat(order.Select((n, i) => $"WHEN {n} THEN {i} "))}ELSE place END");
            Change(_view.Paused);
            return true;
        }
    }

    public void SetPaused(bool paused)
    {
        lock (_lock)
        {
            if (_view.Paused != paused)
                Change(paused);
        }
    }

    /// <summary>After something went wrong. An empty queue is not paused, because the next command is about something new.</summary>
    /// <returns>True when it was running.</returns>
    public bool PauseWaiting()
    {
        lock (_lock)
        {
            if (_view.Paused || _view.Commands.Count == 0)
                return false;
            Change(paused: true);
            return true;
        }
    }

    private void Change(bool paused)
    {
        _view = new(_view.Version + 1, paused, Read());
        Changed?.Invoke(_view);
    }

    private List<QueuedCommand> Read() => _database.Query(
        "SELECT number, text, at FROM queue ORDER BY place, number",
        row => new QueuedCommand(row.GetInt64(0), row.GetString(1), DateTimeOffset.Parse(row.GetString(2), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)))
        .ConvertAll(c => _consents.TryGetValue(c.Number, out var known) ? c with { Consent = known.Consent, Question = known.Question } : c);
}
