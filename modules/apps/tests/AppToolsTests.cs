using System.Text.Json;
using ModelContextProtocol.Protocol;

namespace ProjectV.Modules.Apps.Tests;

public class AppToolsTests
{
    private sealed class FakeDesktop : IDesktop
    {
        public List<InstalledApp> Apps { get; } =
        [
            new("Visual Studio Installer", "vs.installer"),
            new("Visual Studio", "vs"),
            new("Uninstall Spotify", "spotify.uninstall"),
            new("Spotify", "SpotifyAB.SpotifyMusic!Spotify"),
            new("Discord", "com.squirrel.Discord.Discord"),
            new("WordPad", "wordpad"),
            new("Field Notes", "fieldnotes"),
            new("Photos", "photos"),
            new("Google Chrome", "Chrome"),
            new("Notatnik", "Microsoft.WindowsNotepad!App"),
        ];

        public HashSet<string> Open { get; } = [];
        public HashSet<string> InTray { get; } = [];
        public List<string> Launched { get; } = [];
        public bool RefusesToClose { get; set; }
        public int Reads { get; private set; }

        public Task<IReadOnlyList<InstalledApp>> GetAppsAsync(CancellationToken cancellationToken)
        {
            Reads++;
            return Task.FromResult<IReadOnlyList<InstalledApp>>([.. Apps]);
        }

        public void Launch(InstalledApp app)
        {
            Launched.Add(app.Name);
            Open.Add(app.Name);
        }

        public void Show(InstalledApp app)
        {
        }

        public bool IsOpen(InstalledApp app) => Open.Contains(app.Name);

        public bool IsRunning(InstalledApp app) => IsOpen(app) || InTray.Contains(app.Name);

        public void RequestClose(InstalledApp app)
        {
            if (!RefusesToClose)
                Open.Remove(app.Name);
        }
    }

    private readonly FakeDesktop _desktop = new();
    private readonly AppTools _tools;

    public AppToolsTests() => _tools = new(new AppList(_desktop), _desktop);

    private static string Text(CallToolResult result) => ((TextContentBlock)result.Content[0]).Text;

    private static string? UndoName(CallToolResult result) =>
        result.Meta is null ? null : JsonSerializer.SerializeToNode(result.Meta)!["projectv/undo"]!["name"]!.GetValue<string>();

    [Fact]
    public async Task Tells_if_a_program_runs_also_without_a_window()
    {
        _desktop.InTray.Add("Discord");
        static bool Running(CallToolResult result) => (bool)result.Meta!["projectv/running"]!;
        Assert.True(Running(await _tools.Running("discorda", default)));
        Assert.False(Running(await _tools.Running("spotify", default)));
        Assert.True((await _tools.Running("nieznany", default)).IsError);
        Assert.Empty(_desktop.Launched);
    }

    [Theory]
    [InlineData(" spotify ", "Spotify")]
    [InlineData("spotifaja", "Spotify")]
    [InlineData("discorda", "Discord")]
    [InlineData("chrome'a", "Google Chrome")]
    [InlineData("visual studio", "Visual Studio")]
    [InlineData("installer", "Visual Studio Installer")]
    [InlineData("notepad", "Notatnik")]
    [InlineData("notatnika", "Notatnik")]
    public async Task Opens_the_right_application(string name, string expected)
    {
        await _tools.Open(name, default);
        Assert.Equal([expected], _desktop.Launched);
    }

    [Theory]
    [InlineData("powershell -c calc")]
    [InlineData(@"C:\Windows\System32\cmd.exe")]
    [InlineData("worda")]
    [InlineData("photoshop")]
    [InlineData("  ")]
    public async Task Refuses_what_is_not_installed(string name)
    {
        Assert.True((await _tools.Open(name, default)).IsError);
        Assert.Empty(_desktop.Launched);
    }

    [Fact]
    public async Task Asks_when_several_applications_match()
    {
        var result = await _tools.Open("visual", default);

        Assert.True(result.IsError);
        Assert.Contains("Visual Studio, Visual Studio Installer", Text(result));
        Assert.Empty(_desktop.Launched);
    }

    [Fact]
    public async Task Undo_closes_only_what_V_has_opened()
    {
        var opened = await _tools.Open("spotify", default);
        Assert.Null(UndoName(await _tools.Open("spotify", default)));
        Assert.Single(_desktop.Launched);

        Assert.Null((await _tools.Close(UndoName(opened)!, default)).IsError);
        Assert.Empty(_desktop.Open);
    }

    [Fact]
    public async Task Close_reports_what_happened()
    {
        Assert.Contains("not open", Text(await _tools.Close("spotify", default)));

        _desktop.Open.Add("Spotify");
        _desktop.RefusesToClose = true;
        var refused = await _tools.Close("spotify", default);

        Assert.True(refused.IsError);
        Assert.Contains("still open", Text(refused));
    }

    [Fact]
    public async Task List_is_read_again_only_when_nothing_matches()
    {
        await _tools.Find("spotify", default);
        await _tools.Find("discord", default);
        Assert.Equal(1, _desktop.Reads);

        _desktop.Apps.Add(new("Steam", "steam"));
        Assert.Equal("Steam", Text(await _tools.Find("steam", default)));
    }

    /// <summary>The only test of the real Start menu. It does not open anything.</summary>
    [WindowsFact]
    public async Task Reads_the_start_menu_and_windows()
    {
        var desktop = new WindowsDesktop { ListLimit = TimeSpan.FromMinutes(3) }; // a new machine on GitHub reads it for the first time
        var apps = await desktop.GetAppsAsync(default);

        Assert.NotEmpty(apps);
        Assert.All(apps, a => Assert.False(string.IsNullOrEmpty(a.Name) || string.IsNullOrEmpty(a.Id)));
        foreach (var app in apps)
            desktop.IsOpen(app);
    }
}

public sealed class WindowsFactAttribute : FactAttribute
{
    public WindowsFactAttribute()
    {
        if (!OperatingSystem.IsWindows())
            Skip = "Sprawdzane na Windowsie.";
    }
}
