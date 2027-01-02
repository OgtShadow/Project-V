using Microsoft.Data.Sqlite;
using ProjectV.Core.Storage;

namespace ProjectV.Core.Journal;

public enum ActionState { Waiting, Running, Done, Failed, Declined }

/// <summary>Why the action was allowed or not. Null while the user has not answered.</summary>
public enum ActionDecision { NotNeeded, Once, Always, StandingGrant, Routine, Undo, Declined, Expired }

public sealed record ActionEntry(
    string Id, string GroupId, string Source, string Tool, string Arguments, int Risk,
    ActionState State, ActionDecision? Decision, string? Result, DateTimeOffset CreatedAt, DateTimeOffset? FinishedAt)
{
    /// <summary>Only while the user is asked. It is not kept in the journal.</summary>
    public string? Preview { get; init; }

    /// <summary>Null when the action has nothing to undo. Only in <see cref="ActionJournal.Latest"/>.</summary>
    public UndoState? Undo { get; init; }
}

/// <summary>Every call of a tool, also declined and failed ones. Entries are written before the tool runs.</summary>
public sealed class ActionJournal(Database database, TimeProvider time)
{
    public ActionEntry Add(string groupId, string source, string tool, string arguments, int risk)
    {
        var entry = new ActionEntry(Guid.CreateVersion7().ToString(), groupId, source, tool, arguments, risk,
            ActionState.Waiting, null, null, time.GetUtcNow(), null);
        database.Execute(
            """
            INSERT INTO action (id, group_id, source, tool, arguments, risk, state, created_at)
            VALUES ($id, $group, $source, $tool, $arguments, $risk, $state, $created)
            """,
            ("$id", entry.Id), ("$group", groupId), ("$source", source), ("$tool", tool), ("$arguments", arguments),
            ("$risk", risk), ("$state", entry.State.ToString()), ("$created", entry.CreatedAt.ToString("O")));
        return entry;
    }

    public void Start(string id, ActionDecision decision) =>
        database.Execute("UPDATE action SET state = $state, decision = $decision WHERE id = $id",
            ("$id", id), ("$state", nameof(ActionState.Running)), ("$decision", decision.ToString()));

    public void Finish(string id, ActionState state, string result, ActionDecision? decision = null) =>
        database.Execute(
            """
            UPDATE action SET state = $state, result = $result, decision = coalesce($decision, decision), finished_at = $finished
            WHERE id = $id
            """,
            ("$id", id), ("$state", state.ToString()), ("$result", result), ("$decision", decision?.ToString()),
            ("$finished", time.GetUtcNow().ToString("O")));

    public ActionEntry? Find(string id) =>
        database.Query("SELECT * FROM action WHERE id = $id", Read, ("$id", id)).SingleOrDefault();

    /// <summary>Newest first.</summary>
    /// <param name="before">Only entries older than the one with this identifier.</param>
    /// <param name="undoable">Only what can still be undone.</param>
    public IReadOnlyList<ActionEntry> Latest(int count, string? before = null, bool undoable = false) =>
        database.Query(
            $"""
            SELECT action.*, undo_entry.state AS undo_state FROM action LEFT JOIN undo_entry ON action_id = id
            WHERE ($before IS NULL OR (created_at, action.rowid) < (SELECT created_at, rowid FROM action WHERE id = $before))
            {(undoable ? $"AND undo_entry.state = '{nameof(UndoState.Available)}'" : "")}
            ORDER BY created_at DESC, action.rowid DESC LIMIT $count
            """,
            row => Read(row) with { Undo = row["undo_state"] is string state ? Enum.Parse<UndoState>(state) : null },
            ("$count", count), ("$before", before));

    /// <summary>Call once at startup: closes entries left open when the core stopped.</summary>
    public void CloseInterrupted()
    {
        foreach (var entry in database.Query("SELECT * FROM action WHERE finished_at IS NULL", Read))
        {
            if (entry.State == ActionState.Waiting)
                Finish(entry.Id, ActionState.Declined, "Rdzeń zatrzymał się przed odpowiedzią.", ActionDecision.Expired);
            else
                Finish(entry.Id, ActionState.Failed, "Rdzeń zatrzymał się w trakcie. Działanie mogło zostać wykonane.");
        }
    }

    private static ActionEntry Read(SqliteDataReader row)
    {
        string? Text(string column) => row[column] as string;
        return new ActionEntry(
            Text("id")!, Text("group_id")!, Text("source")!, Text("tool")!, Text("arguments")!, Convert.ToInt32(row["risk"]),
            Enum.Parse<ActionState>(Text("state")!),
            Text("decision") is { } decision ? Enum.Parse<ActionDecision>(decision) : null,
            Text("result"),
            DateTimeOffset.Parse(Text("created_at")!),
            Text("finished_at") is { } finished ? DateTimeOffset.Parse(finished) : null);
    }
}
