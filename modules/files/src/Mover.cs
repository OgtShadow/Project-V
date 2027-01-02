namespace ProjectV.Modules.Files;

/// <summary>Moves files exactly as planned. Nothing is ever overwritten or deleted.</summary>
public sealed class Mover(PlanStore plans, Folders folders)
{
    /// <returns>How many files were moved, and the problems with the others.</returns>
    public (int Moved, List<string> Problems) Apply(Plan plan)
    {
        // Another process or an old click: the same plan never runs twice.
        if (plan.State != PlanState.Ready)
            throw new FilesException($"Plan {plan.Id} was already used. Make a new one.");

        // Checked again, because a folder could have become a link or a repository since the plan was made.
        var targets = plan.Moves.Select(m => (m.Target, Path: Path.GetDirectoryName(m.To)!)).Distinct().ToList();
        if (targets.Any(t => folders.Resolve(t.Target, mayBeNew: true).Path != t.Path))
            throw new FilesException("The folders have changed since the plan was made. Make a new one.");
        var missing = targets.SelectMany(t => MissingFolders(t.Path)).Distinct().ToList();
        // First the record, so that even after a power failure everything can be put back.
        plans.Save(plan with { State = PlanState.Applied, NewFolders = missing });
        foreach (var (_, folder) in targets)
            Directory.CreateDirectory(folder);

        var result = MoveAll(plan.Moves.Select(m => (m.From, m.To, m)));
        RemoveEmpty(missing);
        return result;
    }

    public (int Moved, List<string> Problems) Undo(Plan plan)
    {
        if (plan.State != PlanState.Applied)
            throw new FilesException($"Plan {plan.Id} is not in use, so there is nothing to put back.");

        // A file that is still in its old place was not moved at all.
        var moved = plan.Moves.Where(m => !IsSame(m.From, m)).ToList();
        foreach (var folder in moved.Select(m => Path.GetDirectoryName(m.From)!).Distinct())
            Directory.CreateDirectory(folder);
        var result = MoveAll(moved.Select(m => (m.To, m.From, m)));

        RemoveEmpty(plan.NewFolders);
        if (result.Problems.Count == 0)
            plans.Save(plan with { State = PlanState.Undone });
        return result;
    }

    private static void RemoveEmpty(IEnumerable<string> created)
    {
        foreach (var folder in created.OrderByDescending(f => f.Length))
        {
            if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
                Directory.Delete(folder);
        }
    }

    private static (int Moved, List<string> Problems) MoveAll(IEnumerable<(string From, string To, Move Move)> moves)
    {
        var moved = 0;
        var problems = new List<string>();
        foreach (var (from, to, move) in moves)
        {
            var name = Path.GetFileName(from);
            try
            {
                if (!File.Exists(from))
                    problems.Add($"{name} is not there any more");
                else if (!IsSame(from, move))
                    problems.Add($"{name} was changed in the meantime");
                else if (Path.Exists(to))
                    problems.Add($"{name} stays, because there already is {Path.GetFileName(to)}");
                else
                {
                    File.Move(from, to, overwrite: false);
                    moved++;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                problems.Add($"{name} is in use or protected");
            }
        }

        return (moved, problems);
    }

    private static bool IsSame(string path, Move move) =>
        new FileInfo(path) is { Exists: true } file && file.Length == move.Size && file.LastWriteTimeUtc == move.Modified;

    private static IEnumerable<string> MissingFolders(string path)
    {
        for (var folder = path; folder is not null && !Directory.Exists(folder); folder = Path.GetDirectoryName(folder))
            yield return folder;
    }
}
