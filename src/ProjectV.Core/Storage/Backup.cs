using System.IO.Compression;
using System.Text.RegularExpressions;
using ProjectV.ModuleHost;

namespace ProjectV.Core.Storage;

/// <summary>
/// One zip with everything that V has learned: the database and the files of the modules that run in the core.
/// Modules on the computer of the user are not in it, because they may keep keys there.
/// </summary>
public sealed partial class Backup(Database database, CoreSettings settings, ModuleRegistry modules)
{
    private const string DatabaseFile = "projectv.db", Modules = "modules";

    /// <summary>A copy that was checked waits here for the next start, because a running core has these files open.</summary>
    private const string Waiting = "restore", Replaced = "before-restore", Drafts = "drafts";

    private readonly Lock _lock = new();

    /// <returns>Disappears from the disk when it is closed.</returns>
    public Stream Make()
    {
        var drafts = Directory.CreateDirectory(Path.Combine(settings.DataFolder, Drafts)).FullName;
        var copy = Path.Combine(drafts, $"{Guid.NewGuid():N}.db");
        var file = new FileStream(Path.ChangeExtension(copy, "zip"), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 1 << 16, FileOptions.DeleteOnClose);
        try
        {
            database.CopyTo(copy);
            using (var zip = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: true))
            {
                zip.CreateEntryFromFile(copy, DatabaseFile);
                foreach (var module in modules.Modules.Select(m => m.Manifest.Name))
                {
                    var folder = Path.Combine(settings.DataFolder, Modules, module);
                    zip.CreateEntry($"{Modules}/{module}/"); // also when it is empty, so that restoring empties it too
                    foreach (var data in Directory.Exists(folder) ? Directory.GetFiles(folder) : [])
                    {
                        if (!data.EndsWith(".new", StringComparison.Ordinal)) // half written
                            zip.CreateEntryFromFile(data, $"{Modules}/{module}/{Path.GetFileName(data)}");
                    }
                }
            }

            file.Position = 0;
            return file;
        }
        catch
        {
            file.Dispose();
            throw;
        }
        finally
        {
            File.Delete(copy);
        }
    }

    /// <summary>Checks the copy and leaves it for the next start of the core.</summary>
    /// <returns>Null after success, otherwise what is wrong with the copy. Then nothing changes.</returns>
    public string? Prepare(Stream content)
    {
        lock (_lock)
        {
            var draft = Path.Combine(settings.DataFolder, Drafts, Waiting);
            Clear(draft);
            try
            {
                using (var zip = new ZipArchive(content, ZipArchiveMode.Read, leaveOpen: true))
                {
                    if (zip.GetEntry(DatabaseFile) is null || zip.Entries.Any(e => !Known().IsMatch(e.FullName)))
                        return "to nie jest kopia zapasowa V";
                    zip.ExtractToDirectory(draft);
                }

                if (Database.Problem(Path.Combine(draft, DatabaseFile)) is { } problem)
                    return problem;
                var waiting = Path.Combine(settings.DataFolder, Waiting);
                Clear(waiting);
                Clear(Path.Combine(settings.DataFolder, Replaced)); // from the time before
                Directory.Move(draft, waiting);
                return null;
            }
            catch (InvalidDataException)
            {
                return "plik kopii jest uszkodzony";
            }
            finally
            {
                Clear(draft);
            }
        }
    }

    /// <summary>
    /// Puts a waiting copy in place, before anything opens the files. What was there before stays in one folder until the next time.
    /// Each move can be the last one before a power failure: the next start goes on from there.
    /// </summary>
    public static void Apply(string dataFolder)
    {
        Clear(Path.Combine(dataFolder, Drafts));
        var waiting = Path.Combine(dataFolder, Waiting);
        if (!Directory.Exists(waiting))
            return;

        var folders = Path.Combine(waiting, Modules);
        foreach (var module in Directory.Exists(folders) ? Directory.GetDirectories(folders) : [])
            Replace(Path.Combine(Modules, Path.GetFileName(module)), Directory.Move, Directory.Exists);
        if (File.Exists(Path.Combine(waiting, DatabaseFile)))
        {
            // What the old database has not merged yet must not get to the new one.
            foreach (var part in new[] { "-wal", "-shm" })
                PutAside(DatabaseFile + part, File.Move, File.Exists);
            Replace(DatabaseFile, File.Move, File.Exists);
        }

        Directory.Delete(waiting, recursive: true);

        void Replace(string name, Action<string, string> move, Func<string, bool> exists)
        {
            PutAside(name, move, exists);
            var target = Path.Combine(dataFolder, name);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            move(Path.Combine(waiting, name), target);
        }

        void PutAside(string name, Action<string, string> move, Func<string, bool> exists)
        {
            var (current, aside) = (Path.Combine(dataFolder, name), Path.Combine(dataFolder, Replaced, name));
            if (!exists(current))
                return;
            Directory.CreateDirectory(Path.GetDirectoryName(aside)!);
            move(current, aside);
        }
    }

    private static void Clear(string folder)
    {
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);
    }

    [GeneratedRegex(@"^(projectv\.db|modules/[a-z][a-z0-9-]*/([A-Za-z0-9_-][A-Za-z0-9._-]*)?)\z")]
    private static partial Regex Known();
}
