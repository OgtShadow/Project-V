using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ProjectV.Client;

/// <param name="Name">Name of the file.</param>
public sealed record BackupCopy(string Name, DateTime At, long Size);

/// <param name="Cloud">The folder looks like one that a program sends out of this computer.</param>
/// <param name="Problem">Why the newest try has failed. Null when it has not.</param>
/// <param name="Copies">Newest first.</param>
public sealed record BackupState(string? Folder, bool Cloud, string? Problem, IReadOnlyList<BackupCopy> Copies);

/// <summary>Keeps copies of what V has learned in a folder that the user has chosen.</summary>
/// <param name="settingsFile">On this computer and not in the core, so that it is still there when the data of the core is gone.</param>
public sealed partial class Backups(CoreChat core, string settingsFile, TimeProvider time)
{
    private const int Kept = 7;
    private const string TimeFormat = "yyyy-MM-dd HH-mm-ss";

    private sealed record Saved(string? Folder = null, string? Problem = null);

    private readonly SemaphoreSlim _turn = new(1, 1);

    public BackupState State
    {
        get
        {
            var saved = Read();
            return new(saved.Folder, saved.Folder is not null && IsCloud(saved.Folder), saved.Problem, saved.Folder is null ? [] : Copies(saved.Folder));
        }
    }

    /// <param name="folder">Null ends making copies. Those that exist stay.</param>
    public void Choose(string? folder) => Write(new(folder));

    /// <summary>Makes a copy when there is none from today.</summary>
    /// <returns>A new problem that the user should see. The same one is told only once.</returns>
    public async Task<string?> SaveDailyAsync(CancellationToken cancellationToken)
    {
        var before = Read();
        if (before.Folder is null || Copies(before.Folder) is [var newest, ..] && newest.At.Date == time.GetLocalNow().Date
            || await core.CheckAsync(cancellationToken) is null) // the icon shows it already, and the next try is soon
            return null;
        return await SaveAsync(cancellationToken) is { } problem && problem != before.Problem ? problem : null;
    }

    /// <returns>Null after success, otherwise the reason.</returns>
    public Task<string?> SaveAsync(CancellationToken cancellationToken) => SaveAsync(prune: true, cancellationToken);

    private async Task<string?> SaveAsync(bool prune, CancellationToken cancellationToken)
    {
        await _turn.WaitAsync(cancellationToken);
        try
        {
            if (Read().Folder is not { } folder)
                return "nie ma wybranego folderu";
            var problem = await SaveToAsync(folder, prune, cancellationToken);
            Write(new(folder, problem));
            return problem;
        }
        finally
        {
            _turn.Release();
        }
    }

    /// <summary>First makes a copy of what is there now, so the change can be taken back the same way.</summary>
    /// <returns>Null after success, otherwise the reason. After success the core starts again.</returns>
    public async Task<string?> RestoreAsync(string name, CancellationToken cancellationToken)
    {
        var state = State;
        // Only a file from the list, and not any path that the page would give.
        if (state.Copies.All(c => c.Name != name))
            return "nie ma już tej kopii";
        if (await SaveAsync(prune: false, cancellationToken) is { } unsaved) // or it could delete the very copy to restore
            return $"najpierw miała powstać kopia obecnego stanu, ale {unsaved}";
        try
        {
            await using var copy = File.OpenRead(Path.Combine(state.Folder!, name));
            return await core.RestoreAsync(copy, cancellationToken);
        }
        catch (Exception ex) when (Describe(ex, state.Folder!) is { } problem)
        {
            return problem;
        }
    }

    private async Task<string?> SaveToAsync(string folder, bool prune, CancellationToken cancellationToken)
    {
        string? draft = null;
        try
        {
            if (!Directory.Exists(folder))
                return Missing(folder); // perhaps a disk that is not connected, so V does not make a new one
            var target = Path.Combine(folder, $"V kopia {time.GetLocalNow().ToString(TimeFormat, CultureInfo.InvariantCulture)}.zip");
            draft = target + ".part";
            await using (var file = new FileStream(draft, FileMode.Create, FileAccess.ReadWrite))
            {
                await core.BackupAsync(file, cancellationToken);
                file.Position = 0;
                using var zip = new ZipArchive(file, ZipArchiveMode.Read);
                if (zip.Entries.Count == 0)
                    return "kopia jest pusta";
            }

            File.Move(draft, target, overwrite: true);
            // The oldest goes only after a new one is safe. Other files in this folder are not touched.
            foreach (var old in Copies(folder).Skip(prune ? Kept : int.MaxValue))
                File.Delete(Path.Combine(folder, old.Name));
            return null;
        }
        catch (Exception ex) when (Describe(ex, folder) is { } problem)
        {
            return problem;
        }
        finally
        {
            if (draft is not null)
                TryDelete(draft);
        }
    }

    private static string? Describe(Exception ex, string folder) => ex switch
    {
        HttpRequestException => "rdzeń nie odpowiada",
        InvalidDataException => "kopia doszła uszkodzona",
        DirectoryNotFoundException or DriveNotFoundException => Missing(folder),
        UnauthorizedAccessException => $"nie mogę pisać w folderze {folder}",
        IOException => $"zapis się nie udał: {ex.Message}",
        _ => null,
    };

    private static string Missing(string folder) => $"nie ma folderu {folder}";

    private static void TryDelete(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static List<BackupCopy> Copies(string folder)
    {
        try
        {
            return [.. new DirectoryInfo(folder).EnumerateFiles("V kopia *.zip")
                .Select(f => Name().Match(f.Name) is { Success: true } match
                    && DateTime.TryParseExact(match.Groups[1].Value, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var at) ? new BackupCopy(f.Name, at, f.Length) : null)
                .OfType<BackupCopy>().OrderByDescending(c => c.At)];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static bool IsCloud(string folder) =>
        folder.Split('\\', '/').Any(part => Clouds().IsMatch(part));

    private Saved Read()
    {
        try
        {
            return File.Exists(settingsFile) ? JsonSerializer.Deserialize<Saved>(File.ReadAllText(settingsFile)) ?? new() : new();
        }
        catch (JsonException)
        {
            return new();
        }
    }

    private void Write(Saved saved)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(settingsFile)!);
        File.WriteAllText(settingsFile + ".new", JsonSerializer.Serialize(saved));
        File.Move(settingsFile + ".new", settingsFile, overwrite: true);
    }

    [GeneratedRegex(@"^V kopia (\d{4}-\d\d-\d\d \d\d-\d\d-\d\d)\.zip\z")]
    private static partial Regex Name();

    [GeneratedRegex(@"^(OneDrive|Dropbox|Google Drive|Dysk Google|Mój dysk|My Drive|iCloud ?Drive|Nextcloud|MEGA)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Clouds();
}
