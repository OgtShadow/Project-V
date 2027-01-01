using System.Globalization;
using ProjectV.Contracts;
using ProjectV.Core.Storage;

namespace ProjectV.Core.Queue;

/// <summary>Commands that wait for their turn. They survive a restart, but then wait until the user resumes them.</summary>
public sealed class QueueStore
{
    private const int MostCommands = 50;

    private readonly Database _database;
    private readonly TimeProvider _time;
    private readonly object _lock = new();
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
    /// <returns>Null when nothing waits or the queue is paused.</returns>
    public QueuedCommand? Take()
    {
        lock (_lock)
        {
            if (_view.Paused || _view.Commands is not [var first, ..])
                return null;
            Remove(first.Number);
            return first;
        }
    }

    /// <returns>False when the command does not wait any more.</returns>
    public bool Remove(long number)
    {
        lock (_lock)
        {
            if (_database.Execute("DELETE FROM queue WHERE number = $number", ("$number", number)) == 0)
                return false;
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
        row => new QueuedCommand(row.GetInt64(0), row.GetString(1), DateTimeOffset.Parse(row.GetString(2), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)));
}
