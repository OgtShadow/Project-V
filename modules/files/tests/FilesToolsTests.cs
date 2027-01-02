using System.Text.Json;
using ModelContextProtocol.Protocol;
using ProjectV.Contracts;
using ProjectV.ModuleSdk;

namespace ProjectV.Modules.Files.Tests;

/// <summary>On real files, in a temporary folder.</summary>
public sealed class FilesToolsTests : IDisposable
{
    private static readonly DateTime Old = new(2026, 11, 5, 12, 0, 0);

    private readonly string _folder = Directory.CreateTempSubdirectory("projectv-files-").FullName;
    private readonly string _downloads, _oneDrive;
    private FilesTools _tools = null!;
    private readonly Shown _explorer = new();

    private sealed class Shown : Explorer
    {
        public List<string> Folders { get; } = [];
        public override void Show(string folder) => Folders.Add(folder);
    }


    public FilesToolsTests()
    {
        _downloads = Directory.CreateDirectory(Path.Combine(_folder, "pobrane dysk")).FullName;
        _oneDrive = Directory.CreateDirectory(Path.Combine(_folder, "chmura")).FullName;
        Restart();
    }

    public void Dispose()
    {
        // A junction has to go first, because the recursive delete stops at it.
        foreach (var link in new DirectoryInfo(_oneDrive).EnumerateDirectories().Where(d => d.LinkTarget is not null).ToList())
            link.Delete();
        Directory.Delete(_folder, recursive: true);
    }

    private void Restart()
    {
        var folders = new Folders(new Dictionary<string, string?> { [Folders.Downloads] = _downloads, [Folders.OneDrive] = _oneDrive });
        var plans = new PlanStore(new ModuleData(Path.Combine(_folder, "data")));
        _tools = new(folders, plans, new Mover(plans, folders), _explorer);
    }

    private static void Put(string folder, params string[] names)
    {
        foreach (var name in names)
        {
            var path = Path.Combine(folder, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, $"treść {name}");
            File.SetLastWriteTime(path, Old);
        }
    }

    /// <summary>On Windows a junction, because an ordinary user may not create symbolic links.</summary>
    private static void Link(string path, string target)
    {
        if (!OperatingSystem.IsWindows())
        {
            Directory.CreateSymbolicLink(path, target);
            return;
        }

        using var command = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{path}\" \"{target}\"") { CreateNoWindow = true, RedirectStandardOutput = true })!;
        command.WaitForExit();
        Assert.NotNull(new DirectoryInfo(path).LinkTarget);
    }

    [Fact]
    public void Old_installers_are_proposed_only_when_they_take_much_space()
    {
        IReadOnlyList<Hint> Hints() => _tools.OldInstallers().Meta![Hint.MetadataKey].Deserialize<List<Hint>>(JsonSerializerOptions.Web)!;
        Put(_downloads, "gra.exe", "raport.pdf", "stare/inny.msi");
        Put(_downloads, "nowy.exe");
        File.SetLastWriteTime(Path.Combine(_downloads, "nowy.exe"), DateTime.Now.AddDays(-1));
        Assert.Empty(Hints());
        Assert.Contains("1 installers", Text(_tools.OldInstallers()));

        using (var file = File.OpenWrite(Path.Combine(_downloads, "gra.exe")))
            file.SetLength((1L << 30) + 1);
        File.SetLastWriteTime(Path.Combine(_downloads, "gra.exe"), Old);
        var hint = Assert.Single(Hints());
        Assert.Equal("Instalatory w Pobranych starsze niż 30 dni (1) zajmują 1,0 GB. Największe: gra.exe. Niczego nie usuwam bez Ciebie.", hint.Text);
        Assert.Equal("files_open_folder", hint.Action!.Tool);
    }

    [Fact]
    public void Only_allowed_folders_are_opened()
    {
        Assert.NotEqual(true, _tools.OpenFolder("pobrane").IsError);
        Assert.True(_tools.OpenFolder("../").IsError);
        Assert.True(_tools.OpenFolder("C:/Windows").IsError);
        Assert.Equal([_downloads], _explorer.Folders);
    }

    /// <summary>Everything in both folders with its content, to compare before and after.</summary>
    private string[] Everything() =>
        [.. Directory.EnumerateFileSystemEntries(_folder, "*", SearchOption.AllDirectories).Where(p => !p.StartsWith(Path.Combine(_folder, "data")))
            .Select(p => Path.GetRelativePath(_folder, p).Replace('\\', '/') + (File.Exists(p) ? $" = {File.ReadAllText(p)}" : "")).Order(StringComparer.Ordinal)];

    private static string Text(CallToolResult result) => ((TextContentBlock)result.Content[0]).Text;

    private static string Ok(CallToolResult result)
    {
        Assert.False(result.IsError ?? false, Text(result));
        return Text(result);
    }

    private static string Wrong(CallToolResult result)
    {
        Assert.True(result.IsError, Text(result));
        return Text(result);
    }

    private static int Undo(CallToolResult result) => JsonSerializer.SerializeToElement(result.Meta!).EnumerateObject().Single().Value.GetProperty("plan").GetInt32();

    [Fact]
    public void Cleanup_shows_the_plan_moves_the_files_and_undo_brings_everything_back()
    {
        Put(_downloads, "umowa.pdf", "zdjęcie.JPG", "a.docx", "b.txt", "c.xlsx", "setup.exe", "dziwny.xyz", "film.mkv.crdownload", "Obrazy/stare.png");
        var before = Everything();

        var plan = Ok(_tools.PlanCleanup("downloads"));
        Assert.Equal(before, Everything());
        Assert.Contains("4 pliki do Pobrane/Dokumenty: a.docx, b.txt, c.xlsx i 1 więcej", plan);
        Assert.Contains("1 plik do Pobrane/Obrazy: zdjęcie.JPG", plan);
        Assert.Contains("Bez zmian zostają: 1 (nieznany rodzaj), 1 (jeszcze pobierane)", plan);
        Assert.Contains(Ok(_tools.ShowPlan(1, "Pobrane")), plan);

        var applied = _tools.ApplyPlan(1, "Pobrane");
        Assert.Equal("Moved 6 of 6 files.", Ok(applied));
        Assert.True(File.Exists(Path.Combine(_downloads, "Dokumenty", "umowa.pdf")));
        Assert.True(File.Exists(Path.Combine(_downloads, "dziwny.xyz")));
        Assert.Contains("already used", Wrong(_tools.ApplyPlan(1, "Pobrane")));
        Assert.Contains("already used", Wrong(_tools.ShowPlan(1, "Pobrane")));

        Restart(); // undo works also after the computer was turned off
        Assert.Equal("Put back 6 files.", Ok(_tools.UndoPlan(Undo(applied))));
        Assert.Equal(before, Everything());
        Assert.Contains("nothing to put back", Wrong(_tools.UndoPlan(1)));
    }

    [Fact]
    public void Preview_tells_when_the_plan_is_not_the_same()
    {
        string Fingerprint(int plan) => (string)_tools.ShowPlan(plan, "Pobrane").Meta![ToolManifest.FingerprintMetadataKey]!;

        Put(_downloads, "a.pdf", "b.pdf", "c.pdf", "d.pdf");
        Ok(_tools.PlanCleanup("Pobrane"));
        Ok(_tools.PlanCleanup("Pobrane"));
        Assert.Equal(Fingerprint(1), Fingerprint(2));

        // The text shows only three names and the number, so it looks the same.
        File.Move(Path.Combine(_downloads, "d.pdf"), Path.Combine(_downloads, "e.pdf"));
        Ok(_tools.PlanCleanup("Pobrane"));
        Assert.Equal(Ok(_tools.ShowPlan(1, "Pobrane")), Ok(_tools.ShowPlan(3, "Pobrane")));
        Assert.NotEqual(Fingerprint(1), Fingerprint(3));

        Put(_downloads, "f.pdf");
        Ok(_tools.PlanCleanup("Pobrane"));
        Assert.NotEqual(Fingerprint(3), Fingerprint(4));
    }

    [Fact]
    public void Nothing_is_overwritten()
    {
        Put(_downloads, "a.pdf", "b.pdf", "Dokumenty/a.pdf");
        Assert.Contains("Nowa nazwa z numerem, bo taka już jest: 1 plik", Ok(_tools.PlanCleanup("Pobrane")));
        Put(_downloads, "Dokumenty/b.pdf"); // after the plan was made
        var before = Everything();

        var applied = _tools.ApplyPlan(1, "Pobrane");
        Assert.Contains("Moved 1 of 2 files. Not moved: b.pdf stays, because there already is b.pdf.", Ok(applied));
        Assert.Equal("treść a.pdf", File.ReadAllText(Path.Combine(_downloads, "Dokumenty", "a (2).pdf")));
        Assert.Equal("treść Dokumenty/b.pdf", File.ReadAllText(Path.Combine(_downloads, "Dokumenty", "b.pdf")));

        Ok(_tools.UndoPlan(1));
        Assert.Equal(before, Everything());
    }

    [Fact]
    public void Changed_and_removed_files_are_left_alone()
    {
        Put(_downloads, "a.pdf", "b.pdf", "c.pdf", "d.pdf");
        Ok(_tools.PlanCleanup("Pobrane"));
        File.WriteAllText(Path.Combine(_downloads, "a.pdf"), "nowa, dłuższa treść pliku");
        File.Delete(Path.Combine(_downloads, "b.pdf"));
        var text = Ok(_tools.ApplyPlan(1, "Pobrane"));
        Assert.Contains("a.pdf was changed", text);
        Assert.Contains("b.pdf is not there", text);

        // The user has edited one file and put another one in the old place of the second.
        File.WriteAllText(Path.Combine(_downloads, "Dokumenty", "c.pdf"), "zmienione po przeniesieniu");
        File.WriteAllText(Path.Combine(_downloads, "d.pdf"), "inny plik");
        var undone = Wrong(_tools.UndoPlan(1));
        Assert.Contains("c.pdf was changed", undone);
        Assert.Contains("d.pdf stays", undone);
        Assert.Equal("inny plik", File.ReadAllText(Path.Combine(_downloads, "d.pdf")));
    }

    [Fact]
    public void Chosen_files_go_to_another_folder_which_is_created()
    {
        Put(_downloads, "Faktura żółta 1.pdf", "faktura zolta 2.png", "inne.pdf");
        var before = Everything();

        Assert.Contains("1 plik do OneDrive/Dokumenty/Faktury 2026", Ok(_tools.PlanMove("pobrane", "onedrive/Dokumenty/Faktury 2026", "żółta", "documents")));
        Ok(_tools.ApplyPlan(1, "Pobrane"));
        Assert.True(File.Exists(Path.Combine(_oneDrive, "Dokumenty", "Faktury 2026", "Faktura żółta 1.pdf")));
        Ok(_tools.UndoPlan(1));
        Assert.Equal(before, Everything());

        Assert.Contains("Say which files", Wrong(_tools.PlanMove("pobrane", "OneDrive/x")));
        Assert.Contains("already in that folder", Wrong(_tools.PlanMove("pobrane", "Downloads", "faktura")));
        Assert.Contains("No files to move", Wrong(_tools.PlanMove("pobrane", "OneDrive", "nie ma takiego")));
    }

    [Theory]
    [InlineData("..")]
    [InlineData("Pobrane/../..")]
    [InlineData("C:/Windows")]
    [InlineData("/etc")]
    [InlineData("\\\\serwer\\dane")]
    [InlineData("")]
    [InlineData("Pobrane/brak")]
    public void Only_the_allowed_folders_can_be_used(string folder)
    {
        Put(_downloads, "a.pdf");
        Wrong(_tools.List(folder));
        Wrong(_tools.PlanCleanup(folder));
        Assert.True(_tools.PlanMove("Pobrane", folder, "a").IsError == true || folder == "Pobrane/brak"); // a new folder inside is fine
        Assert.Single(Directory.GetFiles(_folder, "*.pdf", SearchOption.AllDirectories));
    }

    [Fact]
    public void Repositories_and_links_are_left_alone()
    {
        Put(_oneDrive, "kod/projekt/.git/config", "kod/projekt/src/raport.pdf", "kod/worktree/.git", "kod/worktree/raport.pdf", "raport.pdf");
        var outside = Directory.CreateDirectory(Path.Combine(_folder, "poza")).FullName;
        Put(outside, "raport tajny.pdf");
        Link(Path.Combine(_oneDrive, "link"), outside);

        Assert.Equal("OneDrive/raport.pdf", Ok(_tools.Find("raport")).Split(" (")[0]);
        Assert.DoesNotContain("\n", Ok(_tools.Find("raport")));
        foreach (var folder in new[] { "OneDrive/kod/projekt", "OneDrive/kod/projekt/src", "OneDrive/kod/worktree", "OneDrive/link" })
        {
            Assert.Contains("left alone", Wrong(_tools.List(folder)));
            Assert.Contains("left alone", Wrong(_tools.PlanCleanup(folder)));
            Assert.Contains("left alone", Wrong(_tools.PlanMove("OneDrive", folder, "raport")));
        }
    }

    [Fact]
    public void Target_that_became_a_repository_stops_the_plan()
    {
        Put(_downloads, "a.pdf");
        Ok(_tools.PlanMove("Pobrane", "OneDrive/nowy", "a"));
        Put(_oneDrive, "nowy/.git/config");
        Assert.Contains("left alone", Wrong(_tools.ApplyPlan(1, "Pobrane")));
        Assert.True(File.Exists(Path.Combine(_downloads, "a.pdf")));
    }

    [Fact]
    public void Plan_is_only_for_its_folder()
    {
        Put(_downloads, "a.pdf");
        Ok(_tools.PlanCleanup("Pobrane"));
        Assert.Contains("is for the folder Pobrane", Wrong(_tools.ApplyPlan(1, "OneDrive")));
        Assert.Contains("is for the folder Pobrane", Wrong(_tools.ShowPlan(1, "OneDrive")));
        Assert.Contains("no plan 7", Wrong(_tools.ApplyPlan(7, "Pobrane")));
    }

    [Fact]
    public void Find_and_list_show_the_newest_first()
    {
        Put(_downloads, "faktura stara.pdf", "zdjęcie.png");
        Put(_oneDrive, "Dokumenty/Faktura nowa.pdf");
        File.SetLastWriteTime(Path.Combine(_oneDrive, "Dokumenty", "Faktura nowa.pdf"), Old.AddDays(1));

        Assert.Equal(["OneDrive/Dokumenty/Faktura nowa.pdf (1 KB, 2026-11-06)", "Pobrane/faktura stara.pdf (1 KB, 2026-11-05)"], Ok(_tools.Find("FAKTURA")).Split('\n'));
        Assert.Single(Ok(_tools.Find("faktura", "dokumenty")).Split('\n'));
        Assert.Contains("zdjęcie.png", Ok(_tools.Find("", kind: "images")));
        Assert.Equal("No such file.", Ok(_tools.Find("faktura", days: 1)));
        Wrong(_tools.Find(""));
        Wrong(_tools.Find("a", kind: "programs"));

        Assert.Equal("OneDrive: 0 files, 0 KB, 1 folders.\nFolders: Dokumenty", Ok(_tools.List("onedrive")));
    }

    [Fact]
    public void Folder_by_month_and_a_folder_that_is_already_sorted()
    {
        Put(_downloads, "a.pdf", "Dokumenty/b.pdf");
        Assert.Contains("do Pobrane/2026-11", Ok(_tools.PlanCleanup("Pobrane", "month")));
        Assert.Contains("już na miejscu", Wrong(_tools.PlanCleanup("Pobrane/Dokumenty")));
        Wrong(_tools.PlanCleanup("Pobrane", "size"));
    }

    [Fact]
    public void File_saved_a_moment_ago_stays()
    {
        File.WriteAllText(Path.Combine(_downloads, "a.pdf"), "a");
        Assert.Contains("zapisane przed chwilą", Wrong(_tools.PlanCleanup("Pobrane")));
    }

    [Theory]
    [InlineData(0x1000, true)]
    [InlineData(0x400000, true)]
    [InlineData(0x40000, true)]
    [InlineData(0x80020, false)] // kept on the device
    public void Recognizes_files_that_are_only_in_the_cloud(int attributes, bool expected) =>
        Assert.Equal(expected, FilesTools.IsOnlyInCloud((FileAttributes)attributes));
}
