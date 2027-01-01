using Microsoft.Data.Sqlite;
using ProjectV.Core.Storage;

namespace ProjectV.Core.Journal;

public enum ActionState { Waiting, Running, Done, Failed, Declined }

/// <summary>Why the action was allowed or not. Null while the user has not answered.</summary>
public enum ActionDecision { NotNeeded, Once, Always, StandingGrant, Undo, Declined, Expired }

public sealed record ActionEntry(
    string Id, string GroupId, string Source, string Tool, string Arguments, int Risk,
    ActionState State, ActionDecision? Decision, string? Result, DateTimeOffset CreatedAt, DateTimeOffset? FinishedAt)
{
    /// <summary>Only while the user is asked. It is not kept in the journal.</summary>
    public string? Preview { get; init; }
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
    public IReadOnlyList<ActionEntry> Latest(int count) =>
        database.Query("SELECT * FROM action ORDER BY created_at DESC, rowid DESC LIMIT $count", Read, ("$count", count));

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
