using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.AI;
using ProjectV.Contracts;
using ProjectV.Core.Storage;

namespace ProjectV.Core.Chat;

/// <summary>What the model remembers of one question: the message of the user, calls of tools, their results and the answer.</summary>
/// <param name="Number">Number of the answer.</param>
public sealed record Turn(long Number, IReadOnlyList<ChatMessage> Messages);

/// <param name="Turns">Word for word, oldest first.</param>
/// <param name="Tokens">Size after the last answer. Null when nobody has counted it yet.</param>
public sealed record Memory(string? Summary, IReadOnlyList<Turn> Turns, int? Tokens);

/// <summary>The one conversation with the user. Everything stays readable, also what the model has already forgotten.</summary>
public sealed class MessageStore
{
    /// <summary>1 GB. Only conversations are deleted by themselves, the oldest first (decision 0029).</summary>
    public const long DefaultLimit = 1L << 30;

    private const string LimitSetting = "chat_limit";

    private readonly Database _database;
    private readonly TimeProvider _time;
    private readonly object _lock = new();
    private long _size;

    public MessageStore(Database database, TimeProvider time)
    {
        (_database, _time) = (database, time);
        _size = Count();
        Limit = database.Setting(LimitSetting) is { } limit ? long.Parse(limit, CultureInfo.InvariantCulture) : DefaultLimit;
    }

    /// <summary>Every new message, in order.</summary>
    public event Action<Message>? Added;

    /// <summary>How many characters the conversations may take.</summary>
    public long Limit { get; set; }

    public long Size { get { lock (_lock) return _size; } }

    /// <summary>A lower limit deletes the oldest messages at once, without a question (decision 0029).</summary>
    public void ChangeLimit(long limit)
    {
        bool deleted;
        lock (_lock)
        {
            _database.SetSetting(LimitSetting, limit.ToString(CultureInfo.InvariantCulture));
            Limit = limit;
            deleted = _size > limit;
            if (deleted)
                DeleteOldest();
        }
        if (deleted)
            _database.Shrink();
    }

    /// <param name="turn">Null when the model does not need to know about it.</param>
    /// <param name="covers">For a summary: the last message that it replaces.</param>
    public Message Add(MessageKind kind, string text, IReadOnlyList<ChatMessage>? turn = null, int? tokens = null, long? covers = null, string? group = null)
    {
        var memory = turn is null ? null : JsonSerializer.Serialize(turn, AIJsonUtilities.DefaultOptions);
        var size = text.Length + (memory?.Length ?? 0);
        lock (_lock)
        {
            var at = _time.GetUtcNow();
            var number = _database.Query(
                "INSERT INTO message (kind, text, at, turn, tokens, covers, size, group_id) VALUES ($kind, $text, $at, $turn, $tokens, $covers, $size, $group) RETURNING number",
                row => row.GetInt64(0),
                ("$kind", kind.ToString()), ("$text", text), ("$at", at.ToString("O")), ("$turn", memory),
                ("$tokens", tokens), ("$covers", covers), ("$size", size), ("$group", group))[0];
            _size += size;
            if (_size > Limit)
                DeleteOldest();
            var message = new Message(number, kind, text, at, group);
            Added?.Invoke(message);
            return message;
        }
    }

    /// <summary>Oldest first.</summary>
    /// <param name="before">Only messages with a lower number.</param>
    /// <param name="kind">Only messages of this kind.</param>
    /// <param name="search">Only messages with all of these words, in any form of Polish letters.</param>
    public IReadOnlyList<Message> Latest(int count, long? before = null, string? search = null, MessageKind? kind = null)
    {
        var words = Database.Fold(search ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(10).ToList();
        var conditions = string.Concat(words.Select((_, i) => $" AND instr(fold(text), $word{i}) > 0")) + (kind is null ? "" : " AND kind = $kind");
        return _database.Query(
            $"SELECT * FROM (SELECT number, kind, text, at, group_id FROM message WHERE number < $before{conditions} ORDER BY number DESC LIMIT $count) ORDER BY number",
            Read,
            [("$kind", kind?.ToString()), ("$before", before ?? long.MaxValue), ("$count", count), .. words.Select((word, i) => ($"$word{i}", (object?)word))]);
    }

    /// <summary>What the model gets before the next message.</summary>
    public Memory Remembered()
    {
        var start = _database.Query(
            "SELECT number, kind, text, covers FROM message WHERE kind IN ('Summary', 'Topic') ORDER BY number DESC LIMIT 1",
            row => (Number: row.GetInt64(0), Summary: row.GetString(1) == nameof(MessageKind.Summary) ? row.GetString(2) : null,
                From: row.IsDBNull(3) ? row.GetInt64(0) : row.GetInt64(3))).FirstOrDefault();
        var turns = _database.Query(
            "SELECT number, turn, tokens FROM message WHERE number > $from AND turn IS NOT NULL ORDER BY number",
            row => (Turn: new Turn(row.GetInt64(0), JsonSerializer.Deserialize<List<ChatMessage>>(row.GetString(1), AIJsonUtilities.DefaultOptions)!),
                Tokens: row.IsDBNull(2) ? (int?)null : row.GetInt32(2)),
            ("$from", start.From));
        // An answer from before the summary was counted together with what the summary has replaced.
        return new Memory(start.Summary, [.. turns.Select(t => t.Turn)], turns.Where(t => t.Turn.Number > start.Number).Select(t => t.Tokens).LastOrDefault(t => t is not null)); // what was done without the model has not been counted
    }

    private long Count() => _database.Query("SELECT coalesce(sum(size), 0) FROM message", row => row.GetInt64(0))[0];

    /// <summary>Makes some room at once, so that it is not needed after every message. SQLite uses the freed place again.</summary>
    private void DeleteOldest()
    {
        _database.Execute(
            """
            DELETE FROM message WHERE number <= (
                SELECT number FROM (SELECT number, sum(size) OVER (ORDER BY number DESC) AS newer FROM message)
                WHERE newer > $keep ORDER BY number DESC LIMIT 1)
            """, ("$keep", Limit / 20 * 19));
        _size = Count();
    }

    private static Message Read(SqliteDataReader row) => new(
        row.GetInt64(0), Enum.Parse<MessageKind>(row.GetString(1)), row.GetString(2),
        DateTimeOffset.Parse(row.GetString(3), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
        row.IsDBNull(4) ? null : row.GetString(4));
}
