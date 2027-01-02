using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;
using ProjectV.ModuleSdk;

namespace ProjectV.Modules.Files;

/// <summary>The reason is written for the model, which explains it to the user.</summary>
public sealed class FilesException(string message) : Exception(message);

/// <param name="Name">How the user sees it, e.g. "OneDrive/Dokumenty".</param>
public sealed record Place(string Name, string Path);

/// <summary>The only folders that this module may touch. Every path goes through here.</summary>
public sealed class Folders
{
    public const string Downloads = "Pobrane", OneDrive = "OneDrive";

    private static readonly Dictionary<string, string> OtherNames = new()
    {
        ["downloads"] = Downloads, ["pobranych"] = Downloads, ["documents"] = "Dokumenty", ["pictures"] = "Obrazy", ["desktop"] = "Pulpit",
    };

    private readonly Dictionary<string, string> _roots = [];

    /// <param name="roots">Name and path. A folder that does not exist on this computer is left out.</param>
    public Folders(IEnumerable<KeyValuePair<string, string?>> roots)
    {
        foreach (var (name, path) in roots)
        {
            if (path is not null && Directory.Exists(path))
                _roots[name] = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        }
    }

    /// <summary>"folders.json" in the data of the module replaces the folders, e.g. for a trial on copies.</summary>
    public static Folders OfUser(ModuleData data)
    {
        if (data.Read("folders.json") is { } other)
            return new(JsonSerializer.Deserialize<Dictionary<string, string?>>(other)!);
        return new(new Dictionary<string, string?> { [Downloads] = DownloadsPath(), [OneDrive] = OneDrivePath() });
    }

    public IReadOnlyList<Place> Roots => [.. _roots.Select(r => new Place(r.Key, r.Value))];

    /// <param name="name">E.g. "downloads", "OneDrive/Faktury" or just "Faktury". Letter case and Polish letters do not matter.</param>
    /// <param name="mayBeNew">Accepts a folder that does not exist yet.</param>
    public Place Resolve(string name, bool mayBeNew = false)
    {
        var parts = name.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(p => OtherNames.GetValueOrDefault(Fold(p), p)).ToList();
        if (parts.Count == 0)
            throw new FilesException("Give the name of the folder.");
        // A full path, such as "/etc" or "\\server\data", must not silently become a folder inside.
        if (name.TrimStart().StartsWith('/') || name.TrimStart().StartsWith('\\') || parts.Any(p => p.All(c => c == '.') || p.IndexOfAny([':', '*', '?', '"', '<', '>', '|']) >= 0 || p.Any(char.IsControl) || p.EndsWith('.')))
            throw new FilesException($"Only folders inside {Names()} can be used, without drives and dots.");

        if (_roots.Keys.FirstOrDefault(r => Fold(r) == Fold(parts[0])) is { } root)
            return Enter(root, parts.Skip(1), mayBeNew) ?? throw Missing(name);

        // Without the main folder: the one that has it.
        foreach (var candidate in _roots.Keys)
        {
            if (Enter(candidate, parts, mayBeNew: false) is { } found)
                return found;
        }
        if (mayBeNew && _roots.ContainsKey(OneDrive))
            return Enter(OneDrive, parts, mayBeNew)!;
        throw Missing(name);
    }

    /// <summary>Folders inside that may be entered, without repositories, links and hidden ones.</summary>
    public static IEnumerable<DirectoryInfo> Inside(DirectoryInfo folder) =>
        folder.EnumerateDirectories("*", Visible).Where(d => d.LinkTarget is null && !IsRepository(d.FullName));

    public static readonly EnumerationOptions Visible = new() { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.Hidden | FileAttributes.System };

    /// <summary>In a worktree ".git" is a file.</summary>
    public static bool IsRepository(string folder) => Path.Exists(Path.Combine(folder, ".git"));

    /// <summary>"Żółć" and "zolc" are the same.</summary>
    public static string Fold(string text)
    {
        var letters = text.ToLowerInvariant().Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark);
        return string.Concat(letters).Replace('ł', 'l');
    }

    private Place? Enter(string root, IEnumerable<string> parts, bool mayBeNew)
    {
        var place = new Place(root, _roots[root]);
        Check(place);
        foreach (var part in parts)
        {
            var existing = Directory.Exists(place.Path)
                ? new DirectoryInfo(place.Path).EnumerateDirectories("*", new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = 0 })
                    .OrderByDescending(d => d.Name == part).FirstOrDefault(d => Fold(d.Name) == Fold(part))
                : null;
            if (existing is null && !mayBeNew)
                return null;
            var name = existing?.Name ?? part;
            place = new Place($"{place.Name}/{name}", Path.Combine(place.Path, name));
            Check(place);
        }

        return place;
    }

    private static void Check(Place place)
    {
        if (IsRepository(place.Path))
            throw new FilesException($"{place.Name} is a code repository, so it is left alone.");
        if (new DirectoryInfo(place.Path) is { Exists: true, LinkTarget: not null })
            throw new FilesException($"{place.Name} is a link to another folder, so it is left alone.");
    }

    private FilesException Missing(string name) => new($"There is no folder {name} in {Names()}.");

    private string Names() => _roots.Count == 0 ? "the allowed folders, and none of them exists" : string.Join(" and ", _roots.Keys);

    private static string? DownloadsPath()
    {
        if (!OperatingSystem.IsWindows())
            return null;
        // The user may have moved it to another drive.
        return SHGetKnownFolderPath(new Guid("374DE290-123F-4565-9164-39C4925E467B"), 0, 0, out var path) == 0 ? path : null;
    }

    private static string? OneDrivePath()
    {
        if (!OperatingSystem.IsWindows())
            return null;
        using var settings = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\OneDrive");
        return settings?.GetValue("UserFolder") as string;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid folder, uint flags, nint token, out string path);
}
