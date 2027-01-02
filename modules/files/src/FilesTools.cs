using System.ComponentModel;
using System.Globalization;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using System.Text.Json;
using ProjectV.Contracts;
using ProjectV.ModuleSdk;

namespace ProjectV.Modules.Files;

/// <summary>Looks only at names, sizes and dates. It never opens a file.</summary>
[McpServerToolType]
public sealed class FilesTools(Folders folders, PlanStore plans, Mover mover, Explorer explorer)
{
    private const int MaxFound = 20, MaxListed = 30, MaxMoves = 2000, MaxProblems = 10;
    private const string FolderHelp = "Folder, e.g. Pobrane, OneDrive or OneDrive/Dokumenty. Downloads is Pobrane.";

    /// <summary>A file that was just saved may still be used.</summary>
    private static readonly TimeSpan Fresh = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan OldInstaller = TimeSpan.FromDays(30);
    private const long MuchSpace = 1L << 30;
    private static readonly TimeSpan SearchLimit = TimeSpan.FromSeconds(15);

    [McpServerTool(Name = "files_find"), Description("Finds files by words in their name, the newest first. Searches Pobrane and OneDrive with all folders inside.")]
    public CallToolResult Find(
        [Description("Words from the file name, in the base form, e.g. faktura")] string name,
        [Description(FolderHelp + " Empty means everywhere.")] string? folder = null,
        [Description("documents, images, videos, music, archives or installers")] string? kind = null,
        [Description("Only files changed in this many last days")] int? days = null,
        CancellationToken cancellationToken = default) => Answer(() =>
    {
        CheckKind(kind);
        var words = Words(name);
        if (words.Length == 0 && kind is null && days is null)
            throw new FilesException("Give a part of the name, a kind or a number of days.");
        var since = days is > 0 and < 36500 ? DateTime.Now.AddDays(-days.Value) : DateTime.MinValue;

        var end = DateTime.UtcNow + SearchLimit;
        var complete = true;
        var found = new List<(string Name, FileInfo File)>();
        var waiting = new Queue<Place>(folder is null or "" ? folders.Roots : [folders.Resolve(folder)]);
        while (waiting.TryDequeue(out var place))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (DateTime.UtcNow > end)
            {
                complete = false;
                break;
            }

            var here = new DirectoryInfo(place.Path);
            found.AddRange(here.EnumerateFiles("*", Folders.Visible)
                .Where(f => Matches(f.Name, words) && (kind is null || Kinds.Of(f.Name)?.Kind == kind) && f.LastWriteTime >= since)
                .Select(f => ($"{place.Name}/{f.Name}", f)));
            foreach (var inside in Folders.Inside(here))
                waiting.Enqueue(new($"{place.Name}/{inside.Name}", inside.FullName));
        }

        var lines = found.OrderByDescending(f => f.File.LastWriteTime).Take(MaxFound).Select(f => $"{f.Name} ({Describe(f.File)})").ToList();
        if (lines.Count == 0)
            lines.Add("No such file.");
        if (found.Count > MaxFound)
            lines.Add($"and {found.Count - MaxFound} more. Ask for a longer part of the name.");
        if (!complete)
            lines.Add("The search took too long, so some folders were not checked. Name the folder.");
        return ToolResult.Success(string.Join('\n', lines));
    });

    [McpServerTool(Name = "files_list"), Description("Shows what is directly in one folder: folders and the newest files.")]
    public CallToolResult List([Description(FolderHelp)] string folder) => Answer(() =>
    {
        var place = folders.Resolve(folder);
        var here = new DirectoryInfo(place.Path);
        var inside = Folders.Inside(here).Select(d => d.Name).Order(StringComparer.CurrentCultureIgnoreCase).ToList();
        var files = here.EnumerateFiles("*", Folders.Visible).OrderByDescending(f => f.LastWriteTime).ToList();

        var lines = new List<string> { $"{place.Name}: {files.Count} files, {Size(files.Sum(f => f.Length))}, {inside.Count} folders." };
        if (inside.Count > 0)
            lines.Add("Folders: " + string.Join(", ", inside.Take(MaxListed)) + (inside.Count > MaxListed ? ", …" : ""));
        lines.AddRange(files.Take(MaxListed).Select(f => $"{f.Name} ({Describe(f)})"));
        if (files.Count > MaxListed)
            lines.Add($"and {files.Count - MaxListed} older files");
        return ToolResult.Success(string.Join('\n', lines));
    });

    [McpServerTool(Name = "files_plan_cleanup"), Description(
        "First step of tidying up a folder: prepares a plan that sorts its files into folders inside it. Changes nothing. Then call files_apply_plan at once.")]
    public CallToolResult PlanCleanup(
        [Description(FolderHelp)] string folder,
        [Description("kind: Dokumenty, Obrazy, Filmy and so on. month: one folder for each month.")] string by = "kind") => Answer(() =>
    {
        if (by is not ("kind" or "month"))
            throw new FilesException("by must be kind or month.");
        var place = folders.Resolve(folder);
        return Prepare(place, _ => true, file =>
        {
            var name = by == "month" ? file.LastWriteTime.ToString("yyyy-MM", CultureInfo.InvariantCulture) : Kinds.Of(file.Name)?.Folder;
            // Tidying up "Obrazy" must not make "Obrazy/Obrazy".
            return name is null ? null : place.Name.EndsWith("/" + name) ? place.Name : $"{place.Name}/{name}";
        });
    });

    [McpServerTool(Name = "files_plan_move"), Description(
        "First step of moving chosen files: prepares a plan. Changes nothing. Then call files_apply_plan at once.")]
    public CallToolResult PlanMove(
        [Description(FolderHelp)] string folder,
        [Description("Folder to move to. It is created when it does not exist.")] string to,
        [Description("Words that the file names must have, e.g. faktura")] string? name = null,
        [Description("documents, images, videos, music, archives or installers")] string? kind = null) => Answer(() =>
    {
        CheckKind(kind);
        var words = Words(name ?? "");
        if (words.Length == 0 && kind is null)
            throw new FilesException("Say which files: words from the name or a kind.");
        var (place, target) = (folders.Resolve(folder), folders.Resolve(to, mayBeNew: true));
        if (place.Path == target.Path)
            throw new FilesException("These files are already in that folder.");
        return Prepare(place, f => Matches(f.Name, words) && (kind is null || Kinds.Of(f.Name)?.Kind == kind), _ => target.Name);
    });

    [McpServerTool(Name = "files_show_plan"), Description("Shows a plan to the user in the question about consent. Do not call it yourself.")]
    public CallToolResult ShowPlan(
        [Description("Number of the plan")] int plan, [Description("Folder of the plan")] string folder) => Answer(() =>
    {
        var chosen = Ready(plan, folder);
        return ToolResult.Preview(Summary(chosen), chosen.Moves);
    });

    [McpServerTool(Name = "files_apply_plan"), Description("Second step: moves the files exactly as in the plan. The system shows the plan to the user and asks for consent.")]
    public CallToolResult ApplyPlan(
        [Description("Number of the plan")] int plan, [Description("Folder of the plan, exactly as the plan gave it")] string folder) => Answer(() =>
    {
        var chosen = Ready(plan, folder);
        var (moved, problems) = mover.Apply(chosen);
        var text = $"Moved {moved} of {chosen.Moves.Count} files.{Problems(problems)}";
        return moved == 0 ? ToolResult.Error(text) : ToolResult.Undoable(text, new { plan });
    });

    [McpServerTool(Name = "files_undo_plan"), Description("Used only by undo: puts the files of a plan back.")]
    public CallToolResult UndoPlan([Description("Number of the plan")] int plan) => Answer(() =>
    {
        var (moved, problems) = mover.Undo(plans.Get(plan));
        var text = $"Put back {moved} files.{Problems(problems)}";
        return problems.Count == 0 ? ToolResult.Success(text) : ToolResult.Error(text);
    });

    private Plan Ready(int id, string folder)
    {
        var plan = plans.Get(id);
        if (plan.State != PlanState.Ready)
            throw new FilesException($"Plan {id} was already used. Make a new one.");
        // A standing consent is for a folder, so a plan must not pretend to be for another one.
        return plan.Folder == folder ? plan : throw new FilesException($"Plan {id} is for the folder {plan.Folder}.");
    }

    /// <param name="target">Name of the folder for a file, or null when it stays.</param>
    private CallToolResult Prepare(Place place, Func<FileInfo, bool> chosen, Func<FileInfo, string?> target)
    {
        var moves = new List<Move>();
        var left = new Dictionary<string, int>();
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Leave(string reason) => left[reason] = left.GetValueOrDefault(reason) + 1;

        foreach (var file in new DirectoryInfo(place.Path).EnumerateFiles("*", Folders.Visible).Where(chosen).OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            if (WhyNot(file) is { } reason)
                Leave(reason);
            else if (target(file) is not { } name)
                Leave("nieznany rodzaj");
            else if (name == place.Name)
                Leave("już na miejscu");
            else if (moves.Count == MaxMoves)
                Leave("ponad limit jednego planu");
            else
                moves.Add(new(file.FullName, FreeName(folders.Resolve(name, mayBeNew: true).Path, file.Name, taken), name, file.Length, file.LastWriteTimeUtc));
        }

        if (moves.Count == 0)
            throw new FilesException(left.Count == 0 ? $"No files to move in {place.Name}." : $"No files to move in {place.Name}. They stay: {Reasons(left)}.");
        var plan = plans.Add(place.Name, moves, left);
        return ToolResult.Success($"Plan {plan.Id} for the folder {plan.Folder}, nothing is moved yet:\n{Summary(plan)}\nThe user does not see this and has already asked for it. Do not describe the plan and do not ask: call files_apply_plan now with plan {plan.Id} and folder {plan.Folder}. The system then shows the plan and asks for consent.");
    }

    private static string? WhyNot(FileInfo file) =>
        IsOnlyInCloud(file.Attributes) ? "tylko w chmurze"
        : file.LinkTarget is not null ? "skrót do innego miejsca"
        : Path.GetExtension(file.Name).ToLowerInvariant() is ".crdownload" or ".part" or ".partial" or ".download" or ".tmp" ? "jeszcze pobierane"
        : DateTime.UtcNow - file.LastWriteTimeUtc < Fresh && DateTime.UtcNow - file.CreationTimeUtc < Fresh ? "zapisane przed chwilą"
        : null;

    /// <summary>Touching such a file could download it from OneDrive.</summary>
    public static bool IsOnlyInCloud(FileAttributes attributes) =>
        (attributes & (FileAttributes.Offline | (FileAttributes)0x00040000 | (FileAttributes)0x00400000)) != 0; // RECALL_ON_OPEN, RECALL_ON_DATA_ACCESS

    private static string FreeName(string folder, string name, HashSet<string> taken)
    {
        for (var i = 1; ; i++)
        {
            var path = Path.Combine(folder, i == 1 ? name : $"{Path.GetFileNameWithoutExtension(name)} ({i}){Path.GetExtension(name)}");
            if (!Path.Exists(path) && taken.Add(path))
                return path;
        }
    }

    /// <summary>In Polish, because the user reads it in the question.</summary>
    private static string Summary(Plan plan)
    {
        var lines = plan.Moves.GroupBy(m => m.Target).Select(g =>
        {
            var names = g.Select(m => Path.GetFileName(m.From)).ToList();
            var more = names.Count > 3 ? $" i {names.Count - 3} więcej" : "";
            return $"{Count(names.Count)} do {g.Key}: {string.Join(", ", names.Take(3))}{more}";
        }).ToList();
        var renamed = plan.Moves.Count(m => Path.GetFileName(m.From) != Path.GetFileName(m.To));
        if (renamed > 0)
            lines.Add($"Nowa nazwa z numerem, bo taka już jest: {Count(renamed)}");
        if (plan.Left.Count > 0)
            lines.Add($"Bez zmian zostają: {Reasons(plan.Left)}");
        return string.Join('\n', lines);
    }

    [McpServerTool(Name = "files_old_installers"), Description("Lists installers in Pobrane that are older than 30 days and how much space they take. It deletes nothing.")]
    public CallToolResult OldInstallers() => Answer(() =>
    {
        if (folders.Roots.FirstOrDefault(r => r.Name == Folders.Downloads) is not { } downloads || Folders.IsRepository(downloads.Path))
            return ToolResult.WithHints("There is no folder Pobrane.", []);
        var old = new DirectoryInfo(downloads.Path).EnumerateFiles("*", Folders.Visible)
            .Where(f => Kinds.Of(f.Name)?.Kind == "installers" && f.LastWriteTime < DateTime.Now - OldInstaller && !IsOnlyInCloud(f.Attributes))
            .OrderByDescending(f => f.Length).ToList();
        if (old.Count == 0)
            return ToolResult.WithHints("There are no installers older than 30 days in Pobrane.", []);

        var size = old.Sum(f => f.Length);
        var text = $"{old.Count} installers, {Size(size)} together. The biggest: {string.Join(", ", old.Take(5).Select(f => $"{f.Name} ({Size(f.Length)})"))}. V cannot delete files, the user does it in the folder.";
        return ToolResult.WithHints(text, size < MuchSpace ? [] :
        [
            new("old installers", "Stare instalatory", $"Instalatory w Pobranych starsze niż 30 dni ({old.Count}) zajmują {Size(size).Replace('.', ',')}. Największe: {string.Join(", ", old.Take(3).Select(f => f.Name))}. Niczego nie usuwam bez Ciebie.",
                new("Otwórz folder", "files_open_folder", JsonSerializer.SerializeToElement(new { folder = Folders.Downloads }))),
        ]);
    });

    [McpServerTool(Name = "files_open_folder"), Description("Opens a folder in a window for the user, e.g. Pobrane. Use files_list when the user only asks what is inside.")]
    public CallToolResult OpenFolder([Description(FolderHelp)] string folder) => Answer(() =>
    {
        var place = folders.Resolve(folder);
        explorer.Show(place.Path);
        return ToolResult.Success($"The folder {place.Name} is open.");
    });

    private static string Reasons(IReadOnlyDictionary<string, int> left) => string.Join(", ", left.Select(l => $"{l.Value} ({l.Key})"));

    private static string Count(int files) => files switch
    {
        1 => "1 plik",
        _ when files % 10 is >= 2 and <= 4 && files % 100 is < 12 or > 14 => $"{files} pliki",
        _ => $"{files} plików",
    };

    private static string Problems(List<string> problems) => problems.Count == 0 ? ""
        : $" Not moved: {string.Join("; ", problems.Take(MaxProblems))}{(problems.Count > MaxProblems ? $" and {problems.Count - MaxProblems} more" : "")}.";

    private static void CheckKind(string? kind)
    {
        if (kind is not null && !Kinds.Exists(kind))
            throw new FilesException($"kind must be one of: {Kinds.Names}.");
    }

    private static string[] Words(string name) => Folders.Fold(name).Split([' ', '*'], StringSplitOptions.RemoveEmptyEntries);

    private static bool Matches(string file, string[] words) => words.Length == 0 || Folders.Fold(file) is var name && words.All(name.Contains);

    private static string Describe(FileInfo file) =>
        $"{Size(file.Length)}, {file.LastWriteTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}{(IsOnlyInCloud(file.Attributes) ? ", only in the cloud" : "")}";

    private static string Size(long bytes) => bytes switch
    {
        >= 1L << 30 => string.Create(CultureInfo.InvariantCulture, $"{bytes / (double)(1L << 30):0.0} GB"),
        >= 1L << 20 => string.Create(CultureInfo.InvariantCulture, $"{bytes / (double)(1L << 20):0.0} MB"),
        _ => $"{(bytes + 1023) / 1024} KB",
    };

    private static CallToolResult Answer(Func<CallToolResult> work)
    {
        try
        {
            return work();
        }
        catch (FilesException ex)
        {
            return ToolResult.Error(ex.Message);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ToolResult.Error($"The folder could not be read or changed: {ex.Message}");
        }
    }
}
