using System.Text.RegularExpressions;
using ProjectV.Contracts;
using ProjectV.Core.Guard;
using ProjectV.Core.Journal;
using ProjectV.Core.Queue;
using ProjectV.Core.Routines;
using ProjectV.ModuleHost;

namespace ProjectV.Core.Chat;

/// <summary>Commands that work without the model. The model cannot use them, because they belong to the user.</summary>
public sealed partial class BasicCommands(ActionGuard guard, UndoJournal undo, ActionJournal journal, GrantStore grants, GraphicsCard card, CardHold hold, IToolSource tools, QueueStore queue, RoutineBook routines, TimeProvider time)
{
    public const string NewTopic = "/nowy", Summarize = "/streść", Search = "/szukaj";

    /// <summary>These change what the model remembers or look at the last command, so the order matters.</summary>
    public static bool NeedsItsTurn(string message) => message.ToLowerInvariant().Split(' ')[0] is NewTopic or Summarize or "/stresc" || SavedAs(message) is not null;

    public static readonly IReadOnlyList<ChatCommand> All =
    [
        new("/cofnij", "cofa ostatnie działanie, a „/cofnij wszystko” całe ostatnie polecenie"),
        new(NewTopic, "zaczyna nowy temat, bez pamiętania poprzedniego"),
        new(Summarize, "skraca to, co V pamięta z rozmowy"),
        new(Search, "szuka w rozmowie, np. „/szukaj dentysta”"),
        new("/zgody", "pokazuje stałe zgody, a „/odwołaj 1” odwołuje pierwszą"),
        new("/rutyny", "pokazuje rutyny; „zapisz to jako rutynę tryb pracy” zapisuje ostatnie polecenie"),
        new("/dziennik", "pokazuje ostatnie działania"),
        new("/kolejka", "pokazuje, co czeka; „/kolejka stop” wstrzymuje, „/kolejka start” wznawia"),
        new("/karta", "zwalnia kartę graficzną; „zwolnij kartę do zamknięcia Factorio” trzyma ją wolną, „tryb oszczędny” zostawia mniejszy model, a „koniec grania” to kończy"),
    ];

    public static readonly string Help = string.Join(", ", All.Where(c => c.Name != Summarize).Select(c => c.Name));

    /// <summary>A routine with such a name would never start.</summary>
    public static bool IsReserved(string message) => message.StartsWith('/') || SavedAs(message) is not null || Words(message) is ["cofnij", ..] or ["pokaż" or "pokaz", "zgody"]
        or ["odwołaj" or "odwolaj", ..] or ["która" or "ktora", ..] or ["jaki", ..] or ["koniec", "grania" or "gry"];

    /// <returns>The name from "zapisz to jako rutynę tryb pracy". Null when the message is something else.</returns>
    public static string? SavedAs(string message) => SaveRoutine().Match(message.Trim()) is { Success: true } match ? match.Groups[1].Value.Trim(' ', '.', '!', '„', '”', '"') : null;

    /// <summary>"W dni robocze o 8 tryb pracy" and "nie uruchamiaj sam tryb pracy". Without such a routine the message may be about a reminder, so it is for the model.</summary>
    private string? Plan(string message)
    {
        if (Unplanned().Match(message.Trim()) is { Success: true } off && routines.Named(off.Groups[1].Value) is { } stopped)
            return routines.Plan(stopped, null).Problem ?? $"Rutyna „{stopped.Name}” rusza już tylko na polecenie.";
        if (Planned().Match(message.Trim()) is not { Success: true } match || routines.Named(match.Groups["name"].Value) is not { } routine)
            return null;
        var when = Storage.Database.Fold(match.Groups["days"].Value);
        int[] days = when switch
        {
            "codziennie" => [1, 2, 3, 4, 5, 6, 7],
            "w dni robocze" => [1, 2, 3, 4, 5],
            "w weekendy" or "w weekend" => [6, 7],
            _ => [Array.FindIndex(["poniedzial", "wtor", "srod", "czwart", "piat", "sobot", "niedziel"], d => when.Contains(d)) + 1],
        };
        var minutes = match.Groups["minute"] is { Success: true } minute ? minute.Value : "00";
        var (saved, problem) = routines.Plan(routine, new(days, $"{match.Groups["hour"].Value.PadLeft(2, '0')}:{minutes}"));
        return saved is null ? problem : $"Rutyna „{saved.Name}” będzie ruszać {RoutineBook.Describe(saved.Schedule!)}."
            + (saved.Granted || !saved.Steps.Any(s => tools.Find(s.Tool)?.Risk == ToolManifest.HighestRisk) ? "" : " Zapytam przedtem o zgodę, dopóki nie dasz jej na stałe.");
    }

    [GeneratedRegex(@"^(?:uruchamiaj )?(?<days>codziennie|w dni robocze|w weekendy?|w(?:e)? (?:poniedział(?:ki|ek)|wtor(?:ki|ek)|środ[yęe]|czwart(?:ki|ek)|piąt(?:ki|ek)|sobot[yęe]|niedziel[eęa])) o (?<hour>[01]?\d|2[0-3])(?:[:.](?<minute>[0-5]\d))?,? (?:uruchamiaj |włączaj )?(?:rutynę )?(?<name>.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex Planned();

    [GeneratedRegex(@"^nie uruchamiaj (?:już |sam |sama |rutyny |rutynę )*(.+)$", RegexOptions.IgnoreCase)] private static partial Regex Unplanned();

    [GeneratedRegex(@"^(?:zapisz|zapamiętaj|zapamietaj)(?: to)? jako rutyn[ęea]\s+(\S.*)$", RegexOptions.IgnoreCase)] private static partial Regex SaveRoutine();

    private static string[] Words(string message) => message.ToLowerInvariant().Split([' ', '.', '!', '?'], StringSplitOptions.RemoveEmptyEntries);

    /// <returns>The answer, or null when the message is not a command.</returns>
    public async Task<string?> TryRunAsync(string message, CancellationToken cancellationToken)
    {
        var words = Words(message);
        return words switch
        {
            ["cofnij" or "/cofnij"] => await UndoAsync(all: false, cancellationToken),
            ["cofnij" or "/cofnij", "wszystko"] => await UndoAsync(all: true, cancellationToken),
            ["pokaż" or "pokaz", "zgody"] or ["/zgody"] => ListGrants(),
            ["odwołaj" or "odwolaj", "zgodę" or "zgode", var number] => RevokeGrant(number),
            ["/odwołaj" or "/odwolaj", var number] => RevokeGrant(number),
            ["która" or "ktora", "godzina"] or ["która" or "ktora", "jest", "godzina"] or ["jaki", "dziś" or "dzis" or "dzisiaj", "dzień" or "dzien"]
                or ["jaki", "jest", "dziś" or "dzis" or "dzisiaj", "dzień" or "dzien"] => TellTime(time.GetLocalNow()),
            ["/rutyny"] => ListRoutines(),
            ["/dziennik"] => ListActions(),
            ["/kolejka"] => ListQueue(),
            ["/kolejka", "stop" or "start"] => PauseQueue(words[1] == "stop"),
            ["/karta"] => $"{await card.ReleaseAsync(cancellationToken)}{(hold.Until is not { } until ? "" : hold.Mode == CardMode.Off ? $" Ma być wolna {until}." : $" V działa w trybie oszczędnym {until}.")}",
            ["koniec", "grania" or "gry"] or ["skończyłem" or "skończyłam" or "skonczylem" or "skonczylam", "grać" or "grac"] => hold.End()
                ? "V może znów używać całej karty. Model wczyta się przy następnym poleceniu." : "Karta nie była zarezerwowana.",
            [['/', ..] unknown, ..] => $"Nie znam komendy {unknown}. Są: {Help}, {Summarize}.",
            _ => Plan(message),
        };
    }

    // Written here, because the container has no Polish names.
    private static readonly string[] Days = ["niedziela", "poniedziałek", "wtorek", "środa", "czwartek", "piątek", "sobota"];
    private static readonly string[] Months =
        ["stycznia", "lutego", "marca", "kwietnia", "maja", "czerwca", "lipca", "sierpnia", "września", "października", "listopada", "grudnia"];

    /// <summary>The model does not know the time.</summary>
    private static string TellTime(DateTimeOffset now) => $"Jest {now:HH:mm}, {Days[(int)now.DayOfWeek]}, {now.Day} {Months[now.Month - 1]} {now.Year}.";

    private string Title(string tool, string arguments) => ActionText.Title(tools, tool, arguments);

    private string ListActions()
    {
        var latest = journal.Latest(10);
        return latest.Count == 0 ? "Dziennik jest pusty." : string.Join('\n', latest.Select(a =>
            $"{a.CreatedAt.ToLocalTime():dd.MM HH:mm}  {Title(a.Tool, a.Arguments)}: {Describe(a.State)}"));
    }

    private static string Describe(ActionState state) => state switch
    {
        ActionState.Done => "zrobione",
        ActionState.Failed => "nie udało się",
        ActionState.Declined => "bez zgody",
        ActionState.Waiting => "czeka na zgodę",
        _ => "w toku",
    };

    public bool CanUndo(string group) => undo.Available(group).Count > 0;

    private async Task<string> UndoAsync(bool all, CancellationToken cancellationToken)
    {
        var available = undo.Available();
        return available.Count == 0 ? "Nie ma nic do cofnięcia."
            : all ? await UndoGroupAsync(available[0].GroupId, cancellationToken)
            : await UndoAsync([available[0]], cancellationToken);
    }

    /// <summary>Everything that was done for one message, from the last step.</summary>
    public async Task<string> UndoGroupAsync(string group, CancellationToken cancellationToken)
    {
        var final = journal.Latest(200).Where(a => a.GroupId == group && a is { State: ActionState.Done, Risk: > 0, Undo: null, Source: not "undo" } && a.Tool != RoutineStore.Tool)
            .Reverse().Select(a => Title(a.Tool, a.Arguments)).ToList();
        var text = await UndoAsync(undo.Available(group), cancellationToken);
        return final.Count == 0 ? text : $"{text}\nTego nie da się cofnąć: {string.Join(", ", final)}";
    }

    private async Task<string> UndoAsync(IReadOnlyList<UndoEntry> entries, CancellationToken cancellationToken)
    {
        var lines = new List<string>();
        foreach (var entry in entries)
        {
            var action = journal.Find(entry.ActionId)!;
            var title = Title(action.Tool, action.Arguments);
            var outcome = await guard.UndoAsync(entry.ActionId, cancellationToken);
            lines.Add(outcome switch
            {
                null => $"Już cofnięte: {title}",
                { State: ActionState.Done } => $"Cofnięte: {title}",
                _ => $"Nie udało się cofnąć: {title}. {outcome.Text}",
            });
        }

        return string.Join('\n', lines);
    }

    private string ListRoutines() => routines.All() is { Count: > 0 } all
        ? string.Join('\n', all.Select(r => $"{r.Name}{(r.Schedule is { } planned ? $" ({RoutineBook.Describe(planned)})" : "")}: {string.Join(", ", r.Steps.Select(s => s.Title))}"))
        : "Nie ma jeszcze rutyn. Wydaj polecenie, a potem napisz np. „zapisz to jako rutynę tryb pracy”.";

    /// <summary>Keeps what the last command did.</summary>
    public string SaveLast(string name)
    {
        var steps = routines.OfLastCommand();
        if (steps.Count == 0)
            return "Nie mam z czego zrobić rutyny. Najpierw wydaj polecenie, które coś robi.";
        var (routine, problem) = routines.Save(new(name, [], steps));
        return routine is null ? problem! : $"Rutyna „{routine.Name}” jest zapisana. Uruchomi ją samo zdanie „{routine.Name}”. Kroki:\n{string.Join('\n', routine.Steps.Select((s, i) => $"{i + 1}. {s.Title}"))}";
    }

    private string ListQueue() => queue.View is { Commands.Count: > 0 } view
        ? $"{(view.Paused ? "Kolejka jest wstrzymana:" : "W kolejce:")}\n{string.Join('\n', view.Commands.Select((c, i) => $"{i + 1}. {c.Text}"))}"
        : "Kolejka jest pusta.";

    private string PauseQueue(bool pause)
    {
        queue.SetPaused(pause);
        return pause ? "Kolejka jest wstrzymana. Bieżące zadanie dokończę." : "Kolejka działa.";
    }

    private string ListGrants()
    {
        var active = grants.Active();
        return active.Count == 0
            ? "Nie ma stałych zgód."
            : string.Join('\n', active.Select((g, i) => $"{i + 1}. {Title(g.Tool, g.Scope)}, od {g.GrantedAt.ToLocalTime():yyyy-MM-dd}"));
    }

    private string RevokeGrant(string number)
    {
        var active = grants.Active();
        if (!int.TryParse(number, out var index) || index < 1 || index > active.Count)
            return "Nie ma zgody o tym numerze. Listę pokazuje /zgody.";

        var grant = active[index - 1];
        grants.Revoke(grant.Id);
        return $"Odwołana zgoda: {Title(grant.Tool, grant.Scope)}";
    }
}
