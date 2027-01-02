using System.IO.Compression;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using ProjectV.Client;
using ProjectV.Contracts;
using ProjectV.Core;
using ProjectV.Core.Storage;
using ProjectV.ModuleHost;
using ProjectV.Tests;

namespace ProjectV.Node.Tests;

public sealed class BackupTests : IAsyncLifetime
{
    private const string Token = "0123456789abcdef0123456789abcdef";

    private readonly string _folder = Directory.CreateTempSubdirectory("projectv-backup-").FullName;
    private readonly Clock _clock = new();
    private ModuleRegistry _modules = null!;
    private WebApplication _core = null!;
    private CoreChat _chat = null!;
    private Backups _backups = null!;

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = new(2027, 1, 2, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    private string Data => Path.Combine(_folder, "data");
    private string Copies => Directory.CreateDirectory(Path.Combine(_folder, "kopie")).FullName;
    private string Facts => Path.Combine(Data, "modules", "sample", "facts.json");
    private string SettingsFile => Path.Combine(_folder, "backup.json");
    private Database Database => _core.Services.GetRequiredService<Database>();

    public async Task InitializeAsync()
    {
        var sample = Path.Combine(_folder, "modules", "sample");
        Repository.CopySampleModule(sample);
        var manifest = Path.Combine(sample, ModuleManifest.FileName);
        File.WriteAllText(manifest, File.ReadAllText(manifest).Replace("\"desktop\"", "\"core\""));
        _modules = await ModuleRegistry.LoadAsync(Path.Combine(_folder, "modules"), RunsOn.Core);
        await StartAsync();
    }

    public async Task DisposeAsync()
    {
        _chat.Dispose();
        await _core.DisposeAsync();
        await _modules.DisposeAsync();
        Repository.DeleteFolder(_folder, SqliteConnection.ClearAllPools);
    }

    /// <summary>The same steps as in Program.cs of the core.</summary>
    private async Task StartAsync()
    {
        SqliteConnection.ClearAllPools();
        Backup.Apply(Data);
        _core = CoreApp.Build(new(Token, Data, new Uri("http://127.0.0.1:1"), "m", false, 32768, "http://127.0.0.1:0"), _modules);
        await _core.StartAsync();
        _chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        _backups = new(_chat, SettingsFile, _clock);
    }

    private async Task RestartAsync()
    {
        await _core.WaitForShutdownAsync().WaitAsync(TimeSpan.FromSeconds(20)); // it stops by itself
        _chat.Dispose();
        await _core.DisposeAsync();
        await StartAsync();
    }

    private void Learn(string fact)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Facts)!);
        File.WriteAllText(Facts, fact);
        Database.SetSetting("test", fact);
    }

    [Fact]
    public async Task A_copy_brings_back_everything_also_to_an_empty_core_and_can_be_taken_back()
    {
        Learn("Reks");
        _backups.Choose(Copies);
        Assert.Null(await _backups.SaveAsync(default));
        var copy = Assert.Single(_backups.State.Copies);

        _clock.Now += TimeSpan.FromMinutes(1);
        Learn("Burek");
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(Facts)!, "later.json"), "{}");
        Assert.Null(await _backups.RestoreAsync(copy.Name, default));
        await RestartAsync();
        Assert.Equal("Reks", Database.Setting("test"));
        Assert.Equal(["facts.json"], Directory.GetFiles(Path.GetDirectoryName(Facts)!).Select(Path.GetFileName));
        Assert.Equal("Reks", File.ReadAllText(Facts));

        // The state from before is the newest copy.
        Assert.Equal(2, _backups.State.Copies.Count);
        _clock.Now += TimeSpan.FromMinutes(1);
        Assert.Null(await _backups.RestoreAsync(_backups.State.Copies[0].Name, default));
        await RestartAsync();
        Assert.Equal(("Burek", "Burek"), (Database.Setting("test"), File.ReadAllText(Facts)));

        // The volume is gone.
        await _core.StopAsync();
        _chat.Dispose();
        await _core.DisposeAsync();
        SqliteConnection.ClearAllPools();
        Directory.Delete(Data, recursive: true);
        await StartAsync();
        Assert.Null(Database.Setting("test"));
        _clock.Now += TimeSpan.FromMinutes(1);
        Assert.Null(await _backups.RestoreAsync(copy.Name, default));
        await RestartAsync();
        Assert.Equal(("Reks", "Reks"), (Database.Setting("test"), File.ReadAllText(Facts)));
    }

    [Fact]
    public async Task One_copy_a_day_and_only_seven_stay()
    {
        Assert.Null(await _backups.SaveDailyAsync(default)); // no folder, no copy and no complaint
        _backups.Choose(Copies);
        File.WriteAllText(Path.Combine(Copies, "V kopia moja.zip"), "not ours");
        for (var day = 0; day < 9; day++, _clock.Now += TimeSpan.FromDays(1))
        {
            Assert.Null(await _backups.SaveDailyAsync(default));
            Assert.Null(await _backups.SaveDailyAsync(default));
        }

        var state = _backups.State;
        Assert.Equal(Enumerable.Range(0, 7).Select(i => new DateTime(2027, 1, 10, 12, 0, 0).AddDays(-i)), state.Copies.Select(c => c.At));
        Assert.Equal(8, Directory.GetFiles(Copies).Length);
        Assert.False(state.Cloud);

        // The copy from before comes as the eighth, and the oldest one is still there to be restored.
        Assert.Null(await _backups.RestoreAsync(state.Copies[^1].Name, default));
        Assert.Equal(8, _backups.State.Copies.Count);
    }

    [Fact]
    public async Task A_failure_is_told_once_and_stays_in_the_settings()
    {
        var missing = Path.Combine(_folder, "OneDrive - Test", "kopie");
        _backups.Choose(missing);
        Assert.Contains("nie ma folderu", await _backups.SaveDailyAsync(default));
        Assert.Null(await _backups.SaveDailyAsync(default));
        var state = new Backups(_chat, SettingsFile, _clock).State;
        Assert.Contains("nie ma folderu", state.Problem);
        Assert.True(state.Cloud);

        Directory.CreateDirectory(missing);
        Assert.Null(await _backups.SaveDailyAsync(default));
        Assert.Null(_backups.State.Problem);
        Assert.Single(_backups.State.Copies);
    }

    [Fact]
    public async Task A_wrong_file_changes_nothing()
    {
        Learn("Reks");
        Assert.Contains("uszkodzony", await RestoreAsync(Encoding.UTF8.GetBytes("nic")));
        Assert.Contains("nie jest kopia", await RestoreAsync(Zip(("inne.txt", []))));
        Assert.Contains("nie jest kopia", await RestoreAsync(Zip(("projectv.db", []), ("modules/../../x", []))));
        Assert.Contains("uszkodzona", await RestoreAsync(Zip(("projectv.db", Encoding.UTF8.GetBytes(new string('x', 5000))))));
        Assert.Contains("nie jest kopia", await RestoreAsync(Zip(("projectv.db", []))));

        var newer = Path.Combine(_folder, "newer.db");
        Database.CopyTo(newer);
        await using (var connection = new SqliteConnection($"Data Source={newer};Pooling=False"))
        {
            connection.Open();
            var change = connection.CreateCommand();
            change.CommandText = "PRAGMA user_version = 999";
            change.ExecuteNonQuery();
        }

        Assert.Contains("nowszej wersji", await RestoreAsync(Zip(("projectv.db", File.ReadAllBytes(newer)))));
        Assert.Contains("nie ma już", await _backups.RestoreAsync("../data/projectv.db", default));
        Assert.False(Directory.Exists(Path.Combine(Data, "restore")));
        Assert.Equal("Reks", Database.Setting("test"));
    }

    [Fact]
    public void Goes_on_after_a_power_failure_in_the_middle()
    {
        var data = Path.Combine(_folder, "other");
        void Put(string file, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(data, file))!);
            File.WriteAllText(Path.Combine(data, file), text);
        }

        // The module was already changed, and the old database was put aside, but the new one is not in place yet.
        Put("modules/memory/memory.json", "new");
        Put("before-restore/modules/memory/memory.json", "old");
        Put("before-restore/projectv.db", "old");
        Put("restore/projectv.db", "new");
        Directory.CreateDirectory(Path.Combine(data, "restore", "modules"));
        Backup.Apply(data);

        Assert.Equal("new", File.ReadAllText(Path.Combine(data, "projectv.db")));
        Assert.Equal("new", File.ReadAllText(Path.Combine(data, "modules", "memory", "memory.json")));
        Assert.Equal("old", File.ReadAllText(Path.Combine(data, "before-restore", "projectv.db")));
        Assert.False(Directory.Exists(Path.Combine(data, "restore")));
    }

    private async Task<string?> RestoreAsync(byte[] content) => await _chat.RestoreAsync(new MemoryStream(content), default);

    private static byte[] Zip(params (string Name, byte[] Content)[] files)
    {
        var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
        {
            foreach (var (name, content) in files)
            {
                using var entry = zip.CreateEntry(name).Open();
                entry.Write(content);
            }
        }

        return stream.ToArray();
    }
}
