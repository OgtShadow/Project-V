using ProjectV.Core.Guard;
using ProjectV.Core.Journal;

namespace ProjectV.Core.Chat;

/// <summary>Commands that work without the model. The model cannot use them, because they belong to the user.</summary>
public sealed class BasicCommands(ActionGuard guard, UndoJournal undo, ActionJournal journal, GrantStore grants)
{
    public const string Help = "„cofnij”, „cofnij wszystko” (całe ostatnie polecenie), „pokaż zgody”, „odwołaj zgodę 1”";

    /// <returns>The answer, or null when the message is not a basic command.</returns>
    public async Task<string?> TryRunAsync(string message, CancellationToken cancellationToken)
    {
        var words = message.ToLowerInvariant().Split([' ', '.', '!'], StringSplitOptions.RemoveEmptyEntries);
        return words switch
        {
            ["cofnij"] => await UndoAsync(all: false, cancellationToken),
            ["cofnij", "wszystko"] => await UndoAsync(all: true, cancellationToken),
            ["pokaż" or "pokaz", "zgody"] => ListGrants(),
            ["odwołaj" or "odwolaj", "zgodę" or "zgode", var number] => RevokeGrant(number),
            _ => null,
        };
    }

    private async Task<string> UndoAsync(bool all, CancellationToken cancellationToken)
    {
        var available = undo.Available();
        if (available.Count == 0)
            return "Nie ma nic do cofnięcia.";

        var lines = new List<string>();
        foreach (var entry in all ? undo.Available(available[0].GroupId) : [available[0]])
        {
            var action = journal.Find(entry.ActionId)!;
            var outcome = await guard.UndoAsync(entry.ActionId, cancellationToken);
            lines.Add(outcome switch
            {
                null => $"Już cofnięte: {action.Tool} {action.Arguments}",
                { State: ActionState.Done } => $"Cofnięte: {action.Tool} {action.Arguments}",
                _ => $"Nie udało się cofnąć {action.Tool} {action.Arguments}: {outcome.Text}",
            });
        }

        return string.Join('\n', lines);
    }

    private string ListGrants()
    {
        var active = grants.Active();
        return active.Count == 0
            ? "Nie ma stałych zgód."
            : string.Join('\n', active.Select((g, i) => $"{i + 1}. {g.Tool} {g.Scope}, od {g.GrantedAt.ToLocalTime():yyyy-MM-dd}"));
    }

    private string RevokeGrant(string number)
    {
        var active = grants.Active();
        if (!int.TryParse(number, out var index) || index < 1 || index > active.Count)
            return "Nie ma zgody o tym numerze. Listę pokazuje „pokaż zgody”.";

        var grant = active[index - 1];
        grants.Revoke(grant.Id);
        return $"Odwołana zgoda: {grant.Tool} {grant.Scope}";
    }
}
