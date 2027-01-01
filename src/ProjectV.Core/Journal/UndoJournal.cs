using Microsoft.Data.Sqlite;
using ProjectV.Core.Storage;

namespace ProjectV.Core.Journal;

/// <summary>Stale: the module refused, because things have changed since.</summary>
public enum UndoState { Available, Running, Undone, Stale }

public sealed record UndoEntry(string ActionId, string GroupId, string Tool, string Arguments, UndoState State);

/// <summary>Separate list of actions that can be reversed, with everything needed to do it.</summary>
public sealed class UndoJournal(Database database)
{
    public void Add(string actionId, string groupId, string tool, string arguments) =>
        database.Execute(
            """
            INSERT INTO undo_entry (action_id, group_id, tool, arguments, state)
            VALUES ($action, $group, $tool, $arguments, $state)
            """,
            ("$action", actionId), ("$group", groupId), ("$tool", tool), ("$arguments", arguments), ("$state", nameof(UndoState.Available)));

    /// <summary>Entries that can still be undone, newest first. A group is undone in this order.</summary>
    public IReadOnlyList<UndoEntry> Available(string? groupId = null) =>
        database.Query(
            "SELECT * FROM undo_entry WHERE state = $state AND ($group IS NULL OR group_id = $group) ORDER BY number DESC",
            Read, ("$state", nameof(UndoState.Available)), ("$group", groupId));

    public UndoEntry? Find(string actionId) =>
        database.Query("SELECT * FROM undo_entry WHERE action_id = $action", Read, ("$action", actionId)).SingleOrDefault();

    /// <summary>Changes the state only if it is still <paramref name="from"/>, so two requests cannot undo the same action.</summary>
    public bool TryMove(string actionId, UndoState from, UndoState to) =>
        database.Execute("UPDATE undo_entry SET state = $to WHERE action_id = $action AND state = $from",
            ("$action", actionId), ("$from", from.ToString()), ("$to", to.ToString())) == 1;

    /// <summary>Call once at startup: an interrupted undo can be tried again, because modules check the state first.</summary>
    public void ReopenInterrupted() =>
        database.Execute("UPDATE undo_entry SET state = $to WHERE state = $from",
            ("$from", nameof(UndoState.Running)), ("$to", nameof(UndoState.Available)));

    private static UndoEntry Read(SqliteDataReader row) => new(
        (string)row["action_id"], (string)row["group_id"], (string)row["tool"], (string)row["arguments"],
        Enum.Parse<UndoState>((string)row["state"]));
}
