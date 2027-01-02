using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using ProjectV.Contracts;
using ProjectV.Core.Storage;

namespace ProjectV.Core.Notices;

/// <summary>What modules said by themselves. A notice waits here until the user has closed it, also when no window was open.</summary>
public sealed class NoticeStore(Database database, TimeProvider time)
{
    /// <summary>What V proposes has this before its topic in the place of the module.</summary>
    private const string OfHint = "hint:";

    /// <summary>At most one waits and at most one comes each day. A closed topic is silent for a week.</summary>
    public Notice? AddHint(IEnumerable<(string Module, Hint Hint)> hints)
    {
        var week = time.GetUtcNow().AddDays(-7).ToString("O");
        var silent = database.Query($"SELECT module FROM notice WHERE module LIKE '{OfHint}%' AND seen_at > $week", row => row.GetString(0), ("$week", week)).ToHashSet();
        return MayHint && hints.FirstOrDefault(h => !silent.Contains(OfHint + h.Hint.Topic)) is ({ } module, { } hint)
            ? Add(OfHint + hint.Topic, new(hint.Title, hint.Text, hint.Action is { } action && action.Tool.StartsWith(module + "_", StringComparison.Ordinal) ? [action] : []), mayUse: module)
            : null;
    }

    public bool MayHint
    {
        get
        {
            var today = time.GetLocalNow().Date;
            var midnight = new DateTimeOffset(today, time.LocalTimeZone.GetUtcOffset(today)).ToUniversalTime().ToString("O");
            return database.Query($"SELECT 1 FROM notice WHERE module LIKE '{OfHint}%' AND (seen_at IS NULL OR at > $midnight) LIMIT 1", row => row.GetInt32(0), ("$midnight", midnight)).Count == 0;
        }
    }

    public Notice Add(string module, ModuleNotice notice) => Add(module, notice, module);

    private Notice Add(string module, ModuleNotice notice, string mayUse)
    {
        // A button may only use the module that made it. The guard checks the call itself.
        var actions = (notice.Actions ?? []).Where(a => a.Tool.StartsWith(mayUse + "_", StringComparison.Ordinal)).ToList();
        var added = new Notice(Guid.CreateVersion7().ToString(), module, notice.Title, notice.Text, time.GetUtcNow(), actions, notice.Until?.ToUniversalTime());
        database.Execute(
            "INSERT INTO notice (id, module, title, text, actions, at, until) VALUES ($id, $module, $title, $text, $actions, $at, $until)",
            ("$id", added.Id), ("$module", module), ("$title", added.Title), ("$text", added.Text),
            ("$actions", JsonSerializer.Serialize(actions)), ("$at", added.At.ToString("O")), ("$until", added.Until?.ToString("O")));
        return added;
    }

    /// <summary>Oldest first.</summary>
    public IReadOnlyList<Notice> Unseen() =>
        database.Query("SELECT * FROM notice WHERE seen_at IS NULL AND (until IS NULL OR until > $now) ORDER BY number", Read, ("$now", time.GetUtcNow().ToString("O")));

    /// <returns>False when there is no such notice. Closing it again changes nothing.</returns>
    public bool MarkSeen(string id) =>
        database.Execute("UPDATE notice SET seen_at = COALESCE(seen_at, $now) WHERE id = $id", ("$id", id), ("$now", time.GetUtcNow().ToString("O"))) == 1;

    private static Notice Read(SqliteDataReader row) => new(
        (string)row["id"], (string)row["module"], (string)row["title"], (string)row["text"],
        DateTimeOffset.Parse((string)row["at"], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
        JsonSerializer.Deserialize<List<NoticeAction>>((string)row["actions"])!,
        row["until"] is string until ? DateTimeOffset.Parse(until, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind) : null);
}
