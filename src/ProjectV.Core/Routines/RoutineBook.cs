using System.Text.Json;
using ProjectV.Contracts;
using ProjectV.Core.Chat;
using ProjectV.Core.Guard;
using ProjectV.Core.Journal;
using ProjectV.Core.Modules;
using ProjectV.Core.Storage;

namespace ProjectV.Core.Routines;

/// <summary>Checks what the user wants to keep as a routine.</summary>
public sealed class RoutineBook(RoutineStore store, IToolCatalog tools, GrantStore grants, ActionJournal journal, TimeProvider time)
{
    public const int MostSteps = 20;
    private const int MostRoutines = 50, MostPhrases = 10, LongestPhrase = 60;

    public Routine? Named(string message) => store.Named(message);

    public IReadOnlyList<Routine> All() => [.. store.All().Select(Complete)];

    /// <param name="id">Null for a new one.</param>
    /// <returns>The routine, or what is wrong with it. Both are null when there is no routine with this id.</returns>
    public (Routine? Routine, string? Problem) Save(RoutineDraft draft, string? id = null)
    {
        var old = id is null ? null : store.Find(id);
        if (id is not null && old is null)
            return (null, null);

        var name = draft.Name?.Trim() ?? "";
        var phrases = (draft.Phrases ?? []).Select(p => p?.Trim() ?? "").Where(p => p.Length > 0).DistinctBy(PhraseBook.Key).Where(p => PhraseBook.Key(p) != PhraseBook.Key(name)).ToList();
        var steps = (draft.Steps ?? []).Select(s => s with { Title = null, Arguments = s.Arguments ?? new Dictionary<string, JsonElement>() }).ToList();
        var schedule = draft.Schedule is { Days.Count: > 0 } chosen ? chosen with { Days = [.. chosen.Days.Distinct().Order()] } : null;
        if (Check(name, phrases, steps, id) is { } problem)
            return (null, problem);
        var next = schedule is null ? null : RoutineClock.NextAfter(schedule, time.GetUtcNow(), time.LocalTimeZone);
        if (schedule is not null && (next is null || schedule.Days.Any(d => d is < 1 or > 7)))
            return (null, "Pora rutyny musi mieć dni i godzinę, np. 8:00.");
        if (schedule is not null && RoutineStore.PlacesOf(steps).Any())
            return (null, "Rutyna, która potrzebuje słowa, nie może ruszać sama.");

        var routine = new Routine(id ?? Guid.CreateVersion7().ToString(), name, phrases, steps, Schedule: schedule, Next: next);
        store.Save(routine);
        if (old is not null && RoutineStore.ScopeOf(old) != RoutineStore.ScopeOf(routine))
            Revoke(old);
        return (Complete(routine), null);
    }

    /// <param name="schedule">Null when it should start only on a command.</param>
    public (Routine? Routine, string? Problem) Plan(Routine routine, RoutineSchedule? schedule) =>
        Save(new(routine.Name, routine.Phrases, routine.Steps, schedule), routine.Id);

    /// <summary>E.g. "w dni robocze o 08:00".</summary>
    public static string Describe(RoutineSchedule schedule) => $"{schedule.Days switch
    {
        [1, 2, 3, 4, 5, 6, 7] => "codziennie",
        [1, 2, 3, 4, 5] => "w dni robocze",
        [6, 7] => "w weekendy",
        var days => string.Join(", ", days.Select(d => new[] { "pn", "wt", "śr", "czw", "pt", "sob", "nd" }[d - 1])),
    }} o {schedule.Time}";

    public bool Delete(string id)
    {
        if (store.Find(id) is not { } routine)
            return false;
        Revoke(routine);
        return store.Delete(id);
    }

    /// <summary>What the newest command of the user has done, as steps.</summary>
    public IReadOnlyList<RoutineStep> OfLastCommand()
    {
        // What the core ran for a module has the source "uses" and happens again by itself.
        var done = journal.Latest(200).Where(a => a is { Source: "chat", State: ActionState.Done, Risk: > 0 } && a.Undo != UndoState.Undone && a.Tool != RoutineStore.Tool).ToList();
        return [.. done.Where(a => a.GroupId == done[0].GroupId).Reverse().Select(StepOf)];
    }

    /// <summary>What V has done lately and could do again, the newest first. This is how a routine is put together without writing.</summary>
    public IReadOnlyList<RoutineStep> Recent() =>
    [
        .. journal.Latest(500).Where(a => a is { Source: "chat", State: ActionState.Done, Risk: > 0 } && a.Tool != RoutineStore.Tool && tools.Find(a.Tool) is { Preview: null })
            .DistinctBy(a => (a.Tool, a.Arguments)).Take(MostSteps).Select(StepOf),
    ];

    /// <summary>At least two things that the user did together on at least three of the last 14 days, and that no routine has yet.</summary>
    public IReadOnlyList<RoutineStep>? Repeated()
    {
        var since = time.GetUtcNow().AddDays(-14);
        var known = tools.List().Select(t => t.Name).ToHashSet();
        var done = journal.Latest(2000).Where(a => a is { Source: "chat", State: ActionState.Done, Risk: > 0 } && a.Decision != ActionDecision.Routine && a.Undo != UndoState.Undone
            && a.CreatedAt > since && known.Contains(a.Tool) && tools.Find(a.Tool) is { Preview: null }).Reverse().ToList();

        // What came at most 10 minutes after the thing before was done together.
        var together = new List<(DateOnly Day, Dictionary<string, ActionEntry> Steps)>();
        DateTimeOffset? last = null;
        foreach (var action in done)
        {
            var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(action.CreatedAt, time.LocalTimeZone).DateTime);
            if (action.CreatedAt - last > TimeSpan.FromMinutes(10) || last is null || together[^1].Day != day)
                together.Add((day, []));
            together[^1].Steps.TryAdd(Database.Fold($"{action.Tool} {action.Arguments}"), action);
            last = action.CreatedAt;
        }

        var routines = store.All().Select(r => r.Steps.Select(s => KeyOf(s.Tool, s.Arguments)).ToHashSet()).ToList();
        var best = together.SelectMany((a, i) => together.Skip(i + 1).Where(b => b.Day != a.Day).Select(b => a.Steps.Keys.Intersect(b.Steps.Keys).ToHashSet()))
            .Where(s => s.Count is >= 2 and <= MostSteps)
            .Select(s => (Keys: s, Days: together.Where(t => s.IsSubsetOf(t.Steps.Keys)).Select(t => t.Day).Distinct().Count()))
            .Where(s => s.Days >= 3 && !routines.Any(s.Keys.IsSubsetOf))
            .OrderByDescending(s => s.Keys.Count).ThenByDescending(s => s.Days).FirstOrDefault();
        return best.Keys is null ? null
            : [.. together.Last(t => best.Keys.IsSubsetOf(t.Steps.Keys)).Steps.Where(s => best.Keys.Contains(s.Key)).Select(s => StepOf(s.Value))];
    }

    private static string KeyOf(string tool, IReadOnlyDictionary<string, JsonElement> arguments) => Database.Fold($"{tool} {JsonSerializer.Serialize(arguments, ActionGuard.Json)}");

    public string FreeName()
    {
        for (var number = 1; ; number++)
        {
            var name = number == 1 ? "mój zestaw" : $"mój zestaw {number}";
            if (store.Named(name) is null)
                return name;
        }
    }

    private RoutineStep StepOf(ActionEntry action)
    {
        var step = new RoutineStep(action.Tool, JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(action.Arguments)!);
        return step with { Title = TitleOf(tools, step) };
    }

    private void Revoke(Routine routine)
    {
        // One with a place to fill may have a grant for each word that was given.
        foreach (var grant in grants.Active().Where(g => g.Tool == RoutineStore.Tool && JsonDocument.Parse(g.Scope).RootElement.GetProperty("name").GetString() == routine.Name))
            grants.Revoke(grant.Id);
    }

    private Routine Complete(Routine routine) => routine with
    {
        Granted = grants.Covers(RoutineStore.Tool, RoutineStore.ScopeOf(routine)),
        Steps = [.. routine.Steps.Select(s => s with { Title = TitleOf(tools, s) })],
    };

    /// <summary>With everything that the title leaves out, because two steps may differ only in that.</summary>
    public static string TitleOf(ProjectV.ModuleHost.IToolSource tools, RoutineStep step)
    {
        var title = ActionText.Title(tools, step.Tool, JsonSerializer.Serialize(step.Arguments, ActionGuard.Json));
        var details = tools.Find(step.Tool) is { } tool ? ActionText.Details(tool, step.Arguments.ToDictionary(a => a.Key, object? (a) => a.Value)) : new Dictionary<string, string>();
        return details.Count == 0 ? title : $"{title} ({string.Join(", ", details.Select(d => $"{d.Key}: {d.Value}"))})";
    }

    private string? Check(string name, List<string> phrases, List<RoutineStep> steps, string? id)
    {
        if (name.Length == 0)
            return "Rutyna musi mieć nazwę.";
        if (phrases.Count > MostPhrases)
            return $"Rutyna może mieć najwyżej {MostPhrases} zdań.";
        foreach (var phrase in phrases.Prepend(name))
        {
            if (phrase.Length > LongestPhrase || phrase.Contains('\n'))
                return $"Nazwa i zdania mogą mieć najwyżej {LongestPhrase} znaków, w jednej linii.";
            if (PhraseBook.Key(phrase).Length < 3 || BasicCommands.IsReserved(phrase) || new PhraseBook(tools).Find(phrase, guess: false) is not null)
                return $"„{phrase}” ma już inne znaczenie albo jest za krótkie. Wybierz inne zdanie.";
            if (store.Named(phrase) is { } other && other.Id != id)
                return $"„{phrase}” uruchamia już rutynę „{other.Name}”.";
        }

        if (id is null && store.All().Count >= MostRoutines)
            return $"Jest już {MostRoutines} rutyn. Usuń którąś.";
        if (steps.Count is 0 or > MostSteps)
            return $"Rutyna musi mieć od 1 do {MostSteps} kroków.";
        if (RoutineStore.PlacesOf(steps).Count() > 1)
            return "Rutyna może mieć najwyżej jedno miejsce w klamrach.";
        foreach (var step in steps)
        {
            if (tools.Find(step.Tool ?? "") is not { } tool || step.Tool != CardHold.Tool && AllTools.IsOfCore(step.Tool!) || step.Tool is RoutineStore.StartTool or RoutineStore.KeepTool)
                return $"Nie ma narzędzia „{step.Tool}”.";
            var title = TitleOf(tools, step);
            if (tool.Risk == 0)
                return $"Krok „{title}” tylko odczytuje, więc w rutynie nic nie da.";
            if (tool.Preview is not null)
                return $"Krok „{title}” wykonuje plan, który za każdym razem jest inny, więc nie może być w rutynie.";
            if (tools.List().FirstOrDefault(t => t.Name == step.Tool) is { } known && known.InputSchema.TryGetProperty("required", out var required)
                && required.EnumerateArray().Select(r => r.GetString()!).FirstOrDefault(r => !step.Arguments.ContainsKey(r)) is { } missing)
                return $"Krok „{title}” nie ma argumentu {missing}.";
        }

        return null;
    }
}
