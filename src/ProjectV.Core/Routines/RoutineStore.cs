using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using ProjectV.Contracts;
using ProjectV.Core.Chat;
using ProjectV.Core.Guard;
using ProjectV.Core.Storage;

namespace ProjectV.Core.Routines;

/// <summary>Routines of the user. Only the user changes them, so there is no tool for it.</summary>
public sealed partial class RoutineStore(Database database)
{
    /// <summary>The consent to a whole routine is asked, kept and written in the journal as if it was a tool. The model never sees it.</summary>
    public const string Tool = "routine", ShowTool = "routine_show";

    /// <summary>The button of a notice about a routine that is late. It puts the routine in the queue, so consents work as always.</summary>
    public const string StartTool = "routine_start";

    /// <summary>The button of a hint. The steps are the ones that the hint has shown.</summary>
    public const string KeepTool = "routine_keep";

    public static readonly ToolManifest KeepManifest = new(1, Title: "Zapisanie rutyny „{name}”");

    public static readonly ToolManifest StartManifest = new(1, Title: "Uruchomienie rutyny „{name}”");

    /// <summary>With the steps in the scope a standing grant ends as soon as anything in them changes.</summary>
    public static readonly ToolManifest Manifest = new(ToolManifest.HighestRisk, Scope: ["name", "steps"], Title: "Rutyna „{name}”", Button: "Uruchom", Preview: ShowTool);

    public static readonly ToolManifest ShowManifest = new(0, Title: "Kroki rutyny „{name}”");

    public IReadOnlyList<Routine> All() => database.Query("SELECT id, name, phrases, steps, schedule, next_at FROM routine ORDER BY name COLLATE NOCASE", row => new Routine(
        row.GetString(0), row.GetString(1), JsonSerializer.Deserialize<List<string>>(row.GetString(2))!, JsonSerializer.Deserialize<List<RoutineStep>>(row.GetString(3))!,
        Schedule: row.IsDBNull(4) ? null : JsonSerializer.Deserialize<RoutineSchedule>(row.GetString(4)),
        Next: row.IsDBNull(5) ? null : DateTimeOffset.Parse(row.GetString(5), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)));

    public Routine? Find(string id) => All().FirstOrDefault(r => r.Id == id);

    /// <summary>The routine whose name or one of the phrases is the message, word for word.</summary>
    public Routine? Named(string message)
    {
        var key = PhraseBook.Key(message);
        return All().FirstOrDefault(r => r.Phrases.Prepend(r.Name).Any(p => PhraseBook.Key(p) == key));
    }

    /// <param name="Routine">With everything filled in.</param>
    /// <param name="Skip">Numbers of steps, from 1.</param>
    /// <param name="With">What was put in the place in braces.</param>
    /// <param name="Missing">Name of the place that nothing was given for, e.g. "gra".</param>
    public sealed record Request(Routine Routine, IReadOnlyCollection<int> Skip, string? With = null, string? Missing = null);

    /// <summary>The same, also with a value and with steps left out: "tryb gry Factorio bez 2 i 3".</summary>
    public Request? Asked(string message)
    {
        if (Find(message, []) is { } whole)
            return whole;
        if (Without().Match(message.Trim()) is not { Success: true } match)
            return null;
        // Other numbers are for the model, because they may mean something else.
        var skip = Numbers(match.Groups[2].Value);
        return Find(match.Groups[1].Value, skip) is { } part && skip.All(n => n >= 1 && n <= part.Routine.Steps.Count) && skip.Count < part.Routine.Steps.Count ? part : null;
    }

    private Request? Find(string message, IReadOnlyCollection<int> skip)
    {
        if (Named(message) is { } named)
            return Fill(named, null, skip);
        var words = message.Trim().TrimEnd('.', '!').Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        for (var count = words.Length - 1; count > 0; count--)
        {
            if (Named(string.Join(' ', words[..count])) is { } routine && PlaceOf(routine) is not null)
                return string.Join(' ', words[count..]) is { Length: <= 60 } value && !SeveralThings().IsMatch(value) ? Fill(routine, value, skip) : null;
        }
        return null;
    }

    public static Request Fill(Routine routine, string? value, IReadOnlyCollection<int> skip)
    {
        if (PlaceOf(routine) is not { } place)
            return new(routine, skip);
        return string.IsNullOrWhiteSpace(value) ? new(routine, skip, Missing: place)
            : new(routine with { Steps = [.. routine.Steps.Select(s => s with { Arguments = s.Arguments.ToDictionary(a => a.Key, a => a.Value.ValueKind == JsonValueKind.String
                ? JsonSerializer.SerializeToElement(a.Value.GetString()!.Replace($"{{{place}}}", value.Trim())) : a.Value) })] }, skip, value.Trim());
    }

    /// <summary>A routine may have one place for a word given at the start, e.g. "{gra}".</summary>
    public static string? PlaceOf(Routine routine) => PlacesOf(routine.Steps).FirstOrDefault();

    public static IEnumerable<string> PlacesOf(IEnumerable<RoutineStep> steps) => steps.SelectMany(s => s.Arguments.Values).Where(v => v.ValueKind == JsonValueKind.String)
        .SelectMany(v => Place().Matches(v.GetString()!)).Select(m => m.Groups[1].Value).Distinct();

    [GeneratedRegex(@"\{(\w+)\}")] private static partial Regex Place();
    [GeneratedRegex(@"[,;]|(^| )(ale|bez|i|oraz|potem)( |$)", RegexOptions.IgnoreCase)] private static partial Regex SeveralThings();
    [GeneratedRegex(@"^(.+?),? bez (?:kroku |kroków |krokow )?(\d{1,2}(?:(?:, ?| i | oraz )\d{1,2})*)[.!]?$", RegexOptions.IgnoreCase)] private static partial Regex Without();
    [GeneratedRegex(@"\d{1,2}")] private static partial Regex Number();

    private static HashSet<int> Numbers(string text) => [.. Number().Matches(text).Select(m => int.Parse(m.Value))];

    public void Save(Routine routine) => database.Execute(
        """
        INSERT INTO routine (id, name, phrases, steps, schedule, next_at) VALUES ($id, $name, $phrases, $steps, $schedule, $next)
        ON CONFLICT (id) DO UPDATE SET name = $name, phrases = $phrases, steps = $steps, schedule = $schedule, next_at = $next
        """,
        ("$id", routine.Id), ("$name", routine.Name), ("$phrases", JsonSerializer.Serialize(routine.Phrases, ActionGuard.Json)),
        ("$steps", JsonSerializer.Serialize(routine.Steps.Select(s => s with { Title = null }), ActionGuard.Json)),
        ("$schedule", routine.Schedule is null ? null : JsonSerializer.Serialize(routine.Schedule)), ("$next", routine.Next?.ToString("O")));

    /// <summary>Routines that every user gets once. Later they are like any other, so they can be changed and deleted.</summary>
    public void AddStarter()
    {
        const string done = "starter_routines";
        if (database.Setting(done) is not null)
            return;
        foreach (var draft in Starter().Where(d => Named(d.Name!) is null))
            Save(new(Guid.CreateVersion7().ToString(), draft.Name!, [.. draft.Phrases!.Where(p => Named(p) is null)], draft.Steps!));
        database.SetSetting(done, "1");
    }

    public static IReadOnlyList<RoutineDraft> Starter()
    {
        using var file = typeof(RoutineStore).Assembly.GetManifestResourceStream("starter.json")!;
        return JsonSerializer.Deserialize<List<RoutineDraft>>(file, JsonSerializerOptions.Web)!;
    }

    public bool Delete(string id) => database.Execute("DELETE FROM routine WHERE id = $id", ("$id", id)) == 1;

    /// <summary>Arguments of <see cref="Tool"/>.</summary>
    public static IReadOnlyDictionary<string, object?> ArgumentsOf(Routine routine, IReadOnlyCollection<int>? skip = null, string? with = null)
    {
        var arguments = new Dictionary<string, object?>
        {
            ["name"] = routine.Name,
            ["steps"] = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(routine.Steps.Select(s => s with { Title = null })))),
        };
        // Not a part of the scope: who agreed to the whole, agreed to less.
        if (skip is { Count: > 0 })
            arguments["skip"] = string.Join(", ", skip.Order());
        if (with is not null)
            arguments["with"] = with;
        return arguments;
    }

    public static IReadOnlyCollection<int> SkipOf(IReadOnlyDictionary<string, object?> arguments) => Numbers(arguments.GetValueOrDefault("skip")?.ToString() ?? "");

    public static string ScopeOf(Routine routine) => GrantStore.ScopeOf(Manifest, ArgumentsOf(routine));
}
