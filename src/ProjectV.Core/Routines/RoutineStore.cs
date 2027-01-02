using System.Security.Cryptography;
using System.Text.Json;
using ProjectV.Contracts;
using ProjectV.Core.Chat;
using ProjectV.Core.Guard;
using ProjectV.Core.Storage;

namespace ProjectV.Core.Routines;

/// <summary>Routines of the user. Only the user changes them, so there is no tool for it.</summary>
public sealed class RoutineStore(Database database)
{
    /// <summary>The consent to a whole routine is asked, kept and written in the journal as if it was a tool. The model never sees it.</summary>
    public const string Tool = "routine", ShowTool = "routine_show";

    /// <summary>With the steps in the scope a standing grant ends as soon as anything in them changes.</summary>
    public static readonly ToolManifest Manifest = new(ToolManifest.HighestRisk, Scope: ["name", "steps"], Title: "Rutyna „{name}”", Button: "Uruchom", Preview: ShowTool);

    public static readonly ToolManifest ShowManifest = new(0, Title: "Kroki rutyny „{name}”");

    public IReadOnlyList<Routine> All() => database.Query("SELECT id, name, phrases, steps FROM routine ORDER BY name COLLATE NOCASE", row => new Routine(
        row.GetString(0), row.GetString(1), JsonSerializer.Deserialize<List<string>>(row.GetString(2))!, JsonSerializer.Deserialize<List<RoutineStep>>(row.GetString(3))!));

    public Routine? Find(string id) => All().FirstOrDefault(r => r.Id == id);

    /// <summary>The routine whose name or one of the phrases is the message, word for word.</summary>
    public Routine? Named(string message)
    {
        var key = PhraseBook.Key(message);
        return All().FirstOrDefault(r => r.Phrases.Prepend(r.Name).Any(p => PhraseBook.Key(p) == key));
    }

    public void Save(Routine routine) => database.Execute(
        """
        INSERT INTO routine (id, name, phrases, steps) VALUES ($id, $name, $phrases, $steps)
        ON CONFLICT (id) DO UPDATE SET name = $name, phrases = $phrases, steps = $steps
        """,
        ("$id", routine.Id), ("$name", routine.Name), ("$phrases", JsonSerializer.Serialize(routine.Phrases, ActionGuard.Json)),
        ("$steps", JsonSerializer.Serialize(routine.Steps.Select(s => s with { Title = null }), ActionGuard.Json)));

    public bool Delete(string id) => database.Execute("DELETE FROM routine WHERE id = $id", ("$id", id)) == 1;

    /// <summary>Arguments of <see cref="Tool"/>.</summary>
    public static IReadOnlyDictionary<string, object?> ArgumentsOf(Routine routine) => new Dictionary<string, object?>
    {
        ["name"] = routine.Name,
        ["steps"] = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(routine.Steps.Select(s => s with { Title = null })))),
    };

    public static string ScopeOf(Routine routine) => GrantStore.ScopeOf(Manifest, ArgumentsOf(routine));
}
