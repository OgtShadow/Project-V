using System.Text.Json;
using ProjectV.ModuleSdk;

namespace ProjectV.Modules.Files;

public enum PlanState { Ready, Applied, Undone }

/// <param name="Target">Folder name for the user.</param>
/// <param name="Size">Together with the time it shows if the file is still the same one.</param>
public sealed record Move(string From, string To, string Target, long Size, DateTime Modified);

/// <param name="Folder">Name of the folder that is tidied up, the same that the consent is given for.</param>
/// <param name="Left">How many files stay and why, in Polish.</param>
public sealed record Plan(int Id, string Folder, IReadOnlyList<Move> Moves, IReadOnlyDictionary<string, int> Left, DateTime Made, PlanState State = PlanState.Ready)
{
    /// <summary>Folders that did not exist before. The undo removes them when they are empty.</summary>
    public IReadOnlyList<string> NewFolders { get; init; } = [];
}

/// <summary>One file for each plan. An applied plan is everything that the undo needs, so it is kept.</summary>
public sealed class PlanStore(ModuleData data)
{
    private static readonly TimeSpan Forgotten = TimeSpan.FromDays(7);
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public Plan Add(string folder, IReadOnlyList<Move> moves, IReadOnlyDictionary<string, int> left)
    {
        var earlier = Directory.GetFiles(data.Folder, "plan-*.json").Select(f => Load(Path.GetFileName(f))!).ToList();
        foreach (var old in earlier.Where(p => p.State != PlanState.Applied && p.Made < DateTime.UtcNow - Forgotten && p.Id != earlier.Max(x => x.Id)))
            File.Delete(Path.Combine(data.Folder, Name(old.Id)));

        // The highest one always stays, so a number is never used again.
        var plan = new Plan(earlier.Select(p => p.Id).DefaultIfEmpty().Max() + 1, folder, moves, left, DateTime.UtcNow);
        Save(plan);
        return plan;
    }

    public Plan Get(int id) => Load(Name(id)) ?? throw new FilesException($"There is no plan {id}. Make a new one.");

    public void Save(Plan plan) => data.Write(Name(plan.Id), JsonSerializer.Serialize(plan, Json));

    private static string Name(int id) => $"plan-{id}.json";

    private Plan? Load(string file) => data.Read(file) is { } text ? JsonSerializer.Deserialize<Plan>(text, Json) : null;
}
