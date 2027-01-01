using ProjectV.Contracts;
using ProjectV.Core.Guard;
using ProjectV.Core.Journal;

namespace ProjectV.Core.Chat;

/// <summary>Commands that work without the model. The model cannot use them, because they belong to the user.</summary>
public sealed class BasicCommands(ActionGuard guard, UndoJournal undo, ActionJournal journal, GrantStore grants, GraphicsCard card)
{
    public const string NewTopic = "/nowy", Summarize = "/streść", Search = "/szukaj";

    public static readonly IReadOnlyList<ChatCommand> All =
    [
        new("/cofnij", "cofa ostatnie działanie, a „/cofnij wszystko” całe ostatnie polecenie"),
        new(NewTopic, "zaczyna nowy temat, bez pamiętania poprzedniego"),
        new(Summarize, "skraca to, co V pamięta z rozmowy"),
        new(Search, "szuka w rozmowie, np. „/szukaj dentysta”"),
        new("/zgody", "pokazuje stałe zgody, a „/odwołaj 1” odwołuje pierwszą"),
        new("/dziennik", "pokazuje ostatnie działania"),
        new("/karta", "zwalnia pamięć karty graficznej, np. przed grą"),
    ];

    public static readonly string Help = string.Join(", ", All.Where(c => c.Name != Summarize).Select(c => c.Name));

    /// <returns>The answer, or null when the message is not a command.</returns>
    public async Task<string?> TryRunAsync(string message, CancellationToken cancellationToken)
    {
        var words = message.ToLowerInvariant().Split([' ', '.', '!'], StringSplitOptions.RemoveEmptyEntries);
        return words switch
        {
            ["cofnij" or "/cofnij"] => await UndoAsync(all: false, cancellationToken),
            ["cofnij" or "/cofnij", "wszystko"] => await UndoAsync(all: true, cancellationToken),
            ["pokaż" or "pokaz", "zgody"] or ["/zgody"] => ListGrants(),
            ["odwołaj" or "odwolaj", "zgodę" or "zgode", var number] => RevokeGrant(number),
            ["/odwołaj" or "/odwolaj", var number] => RevokeGrant(number),
            ["/dziennik"] => ListActions(),
            ["/karta"] => await card.ReleaseAsync(cancellationToken),
            [['/', ..] unknown, ..] => $"Nie znam komendy {unknown}. Są: {Help}, {Summarize}.",
            _ => null,
        };
    }

    private string ListActions()
    {
        var latest = journal.Latest(10);
        return latest.Count == 0 ? "Dziennik jest pusty." : string.Join('\n', latest.Select(a =>
            $"{a.CreatedAt.ToLocalTime():dd.MM HH:mm}  {a.Tool} {a.Arguments}: {Describe(a.State)}"));
    }

    private static string Describe(ActionState state) => state switch
    {
        ActionState.Done => "zrobione",
        ActionState.Failed => "nie udało się",
        ActionState.Declined => "bez zgody",
        ActionState.Waiting => "czeka na zgodę",
        _ => "w toku",
    };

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
            return "Nie ma zgody o tym numerze. Listę pokazuje /zgody.";

        var grant = active[index - 1];
        grants.Revoke(grant.Id);
        return $"Odwołana zgoda: {grant.Tool} {grant.Scope}";
    }
}
