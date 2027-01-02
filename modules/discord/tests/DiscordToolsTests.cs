using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;
using ProjectV.Contracts;
using ProjectV.ModuleSdk;

namespace ProjectV.Modules.Discord.Tests;

public sealed class DiscordToolsTests : IAsyncLifetime
{
    private const string Client = "123456789012345678";

    private readonly string _folder = Directory.CreateTempSubdirectory("projectv-discord-").FullName;
    private readonly FakeDiscord _fake = new();
    private readonly DiscordClient _client;
    private readonly DiscordTools _tools;
    private readonly FakeWindows _windows = new();

    private sealed class FakeWindows : IWindows
    {
        public List<OpenWindow> All { get; } =
        [
            new(10, "factorio", "Factorio 2.0"), new(20, "chrome", "Genshin Impact - wiki - Google Chrome"), new(20, "chrome", "Poczta - Google Chrome"), new(30, "Code", "main.cs - Project - Visual Studio Code"),
        ];
        public IReadOnlyList<OpenWindow> Open() => All;
    }

    public DiscordToolsTests()
    {
        _client = new(new(new ModuleData(_folder), new HttpClient(_fake)), _fake.Prefix, TimeSpan.FromSeconds(1), TimeSpan.FromMilliseconds(500));
        _tools = new(_client, _windows);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await _client.DisposeAsync();
        _fake.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    private async Task OpenAsync()
    {
        _fake.Open();
        Assert.Contains("access", Ok(await _tools.Connect(Client)));
    }

    private static string Text(CallToolResult result) => ((TextContentBlock)result.Content[0]).Text;

    private static string Ok(CallToolResult result)
    {
        Assert.True(result.IsError is not true, Text(result));
        return Text(result);
    }

    private static string Wrong(CallToolResult result)
    {
        Assert.True(result.IsError);
        return Text(result);
    }

    private static JsonNode? Undo(CallToolResult result) => result.Meta?[ToolManifest.UndoMetadataKey];

    private Task<CallToolResult> Back(CallToolResult done) =>
        _tools.Restore((string)Undo(done)!["what"]!, (string?)Undo(done)!["value"], (string?)Undo(done)!["person"]);

    [Fact]
    public async Task Connects_without_the_secret_and_asks_the_user_once()
    {
        await OpenAsync();
        Assert.Equal(["AUTHORIZE", "AUTHENTICATE"], _fake.Commands);
        var request = Assert.Single(_fake.TokenRequests);
        Assert.DoesNotContain("client_secret", request.Keys);
        var challenge = Convert.ToBase64String(SHA256.HashData(Encoding.ASCII.GetBytes(request["code_verifier"]!))).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        Assert.Equal(challenge, request["code"]); // the fake gives it back as the code
        Assert.InRange(request["code_verifier"]!.Length, 43, 128);

        _fake.Commands.Clear();
        _fake.Break();
        Assert.Contains("no voice channel", Ok(await _tools.Status(default)));
        Assert.DoesNotContain("AUTHORIZE", _fake.Commands); // the key still works
    }

    [Fact]
    public async Task Only_connecting_opens_the_window_of_Discord()
    {
        await OpenAsync();
        _fake.Key = "new"; // the old one was taken back
        _fake.Break();
        _fake.Commands.Clear();
        Ok(await _tools.Status(default));
        Assert.DoesNotContain("AUTHORIZE", _fake.Commands);
        Assert.Equal("refresh_token", _fake.TokenRequests[^1]["grant_type"]);

        (_fake.Key, _fake.TakenBack) = ("newer", true);
        _fake.Break();
        _fake.Commands.Clear();
        Assert.Contains("połącz Discorda", Wrong(await _tools.Status(default)));
        Assert.Equal(["AUTHENTICATE"], _fake.Commands);
        Ok(await _tools.Connect());
        Ok(await _tools.Status(default));
    }

    [Fact]
    public void Key_is_readable_only_through_Windows()
    {
        if (!OperatingSystem.IsWindows())
            return;
        var closed = WindowsLock.Close([1, 2, 3]);
        Assert.Equal([1, 2, 3], WindowsLock.Open(closed));
        Assert.True(closed.Length > 50);
        try
        {
            WindowsLock.Open([1, 2, 3]);
            Assert.Fail("It opened something that is not a key.");
        }
        catch (CryptographicException)
        {
        }
    }

    [Fact]
    public async Task Says_what_is_missing()
    {
        Assert.Contains("no access", Wrong(await _tools.Status(default)));
        Assert.Contains("17 to 20 digits", Wrong(await _tools.Connect("moja aplikacja")));
        var closed = await _tools.Connect(Client);
        Assert.Contains("not open", Wrong(closed));
        Assert.NotNull(closed.Meta);

        _fake.Refuses = true;
        _fake.Open();
        Assert.Contains("User cancelled (5000)", Wrong(await _tools.Connect(Client)));
        Assert.Equal(1, _fake.Commands.Count(c => c == "AUTHORIZE")); // a user who says no is not asked again
        Assert.Contains("no access", Wrong(await _tools.Status(default))); // a refused application is not remembered
    }

    [Fact]
    public async Task Joins_a_channel_and_goes_back()
    {
        await OpenAsync();
        var joined = await _tools.Join("factorio noca");
        Assert.Contains("Factorio nocą", Ok(joined));
        Assert.Equal("12", _fake.Channel);
        Assert.Null(Undo(joined)!["value"]);

        var moved = await _tools.Join("Ogólny", "praca");
        Assert.Equal("21", _fake.Channel);
        Assert.Null(Undo(await _tools.Join("ogólny", "Praca"))); // already there
        Ok(await Back(moved));
        Assert.Equal("12", _fake.Channel);

        var left = await _tools.Leave(default);
        Assert.Null(_fake.Channel);
        Ok(await Back(left));
        Assert.Equal("12", _fake.Channel);
        Ok(await _tools.Restore("channel"));
        Assert.Null(Undo(await _tools.Leave(default)));
    }

    [Fact]
    public async Task Unclear_or_unknown_channel_changes_nothing()
    {
        await OpenAsync();
        Assert.Contains("Several", Wrong(await _tools.Join("ogólny")));
        Assert.Contains("no voice channel", Wrong(await _tools.Join("tekst"))); // not a voice one
        Assert.Contains("no voice channel", Wrong(await _tools.Join("!?")));
        Assert.Null(_fake.Channel);
        Assert.Equal("🎮 Ogólny (server Gracze)\nFactorio nocą (server Gracze)\nOgólny (server Praca)", Ok(await _tools.Channels()));
    }

    [Fact]
    public async Task Mutes_the_microphone_once()
    {
        await OpenAsync();
        Assert.NotNull(Undo(await _tools.Mute(default)));
        Assert.True((bool)_fake.Settings["mute"]!);
        Assert.Contains("muted", Ok(await _tools.Status(default)));
        Assert.Null(Undo(await _tools.Mute(default)));
        Ok(await _tools.Unmute(default));
        Assert.False((bool)_fake.Settings["mute"]!);
    }

    [Fact]
    public async Task Works_without_the_screen_when_Discord_refuses_it()
    {
        _fake.OnlyBasic = true;
        _fake.Open();
        Assert.Contains("did not allow to share the screen", Ok(await _tools.Connect(Client)));
        Assert.Equal(2, _fake.Commands.Count(c => c == "AUTHORIZE"));
        _fake.Channel = "11";
        Assert.Contains("did not allow V", Wrong(await _tools.CameraOn(default)));
        _fake.Break();
        Ok(await _tools.Status(default));

        _fake.Key = "new";
        _fake.Break();
        Ok(await _tools.Status(default)); // and quietly again
    }

    [Fact]
    public async Task Shows_the_window_of_one_program_and_stops()
    {
        await OpenAsync();
        Assert.Contains("no voice channel", Wrong(await _tools.Share("Factorio", "Gra")));
        _fake.Channel = "11";
        Assert.Contains("\"kanał 11\"", Wrong(await _tools.Share("Factorio", "Gra"))); // a standing consent for another channel does not help
        Assert.Contains("no open window", Wrong(await _tools.Share("Genshin Impact", "kanał 11"))); // a page about it is not the game
        Assert.Contains("several windows", Wrong(await _tools.Share("Chrome", "kanał 11")));
        Assert.Contains("„Factorio 2.0” (factorio). Osób na kanale razem z Tobą: 2", Ok(await _tools.LookAtShare("Factorio", "Kanał 11")));
        Assert.DoesNotContain("TOGGLE_SCREENSHARE", _fake.Commands);

        Assert.NotNull(Undo(await _tools.Share("Factorio", "Kanał 11")));
        Assert.Equal(10, _fake.On[Shared.Screen]);
        Assert.Contains("shares the screen", Ok(await _tools.Status(default)));
        Assert.Contains("already shares", Wrong(await _tools.Share("Visual Studio Code", "kanał 11")));
        Assert.Contains("has ended", Ok(await _tools.StopShare(default)));
        Assert.Contains("does not share", Ok(await _tools.StopShare(default))); // and it did not start it again
        Assert.Empty(_fake.On);

        _fake.Shows = 20;
        Assert.Contains("another program", Wrong(await _tools.Share("Factorio", "kanał 11")));
        Assert.Empty(_fake.On);
    }

    [Fact]
    public async Task Camera_and_a_choice_in_Discord()
    {
        await OpenAsync();
        _fake.Channel = "11";
        Assert.NotNull(Undo(await _tools.CameraOn(default)));
        Assert.Null(Undo(await _tools.CameraOn(default)));
        Assert.Single(_fake.On);
        Ok(await _tools.CameraOff(default));
        Assert.NotNull(Undo(await _tools.ChooseShare(default)));
        Ok(await _tools.StopShare(default));
        Assert.Empty(_fake.On);
        _fake.Ignores = true;
        Assert.Contains("Nothing was chosen", Wrong(await _tools.ChooseShare(default)));
    }

    [Fact]
    public async Task Switches_nothing_when_the_state_is_not_known()
    {
        _fake.Silent = true;
        await OpenAsync();
        _fake.Channel = "11";
        Assert.Contains("does not tell", Wrong(await _tools.CameraOn(default)));
        Assert.Contains("does not tell", Wrong(await _tools.StopShare(default)));
        Assert.DoesNotContain(_fake.Commands, c => c.StartsWith("TOGGLE", StringComparison.Ordinal));
        Ok(await _tools.Status(default));
    }

    [Fact]
    public async Task Every_setting_changes_and_comes_back()
    {
        await OpenAsync();
        var before = _fake.Settings.ToJsonString();
        foreach (var change in new Func<Task<CallToolResult>>[]
        {
            () => _tools.Volume(percent: 150), () => _tools.Volume(change: -20), () => _tools.MicrophoneVolume(change: 20),
            () => _tools.SuppressNoise("wyłączone"), () => _tools.UseDevice("mikrofon", "kamera"), () => _tools.UseDevice("głośniki", "sluchawki"),
        })
        {
            var done = await change();
            Ok(done);
            Assert.NotEqual(before, _fake.Settings.ToJsonString());
            Ok(await Back(done));
            Assert.Equal(before.Replace("49.8", "50"), _fake.Settings.ToJsonString().Replace("49.8", "50"));
        }
        Assert.NotNull(Undo(await _tools.Deafen(default)));
        Assert.Contains("the sound is off", Ok(await _tools.Status(default)));
        Assert.NotNull(Undo(await _tools.Undeafen(default)));

        Assert.Contains("either", Wrong(await _tools.Volume()));
        Assert.Contains("0 to 200", Wrong(await _tools.Volume(percent: 300)));
        Assert.Contains("0 to 100", Wrong(await _tools.MicrophoneVolume(percent: 150)));
        Assert.Contains("must be", Wrong(await _tools.SuppressNoise("tak")));
        Assert.Contains("Several", Wrong(await _tools.UseDevice("mikrofon", "mikrofon")));
        Assert.Contains("Głośniki; Słuchawki", Wrong(await _tools.UseDevice("głośniki", "?")));
        Assert.Contains("nothing", Wrong(await _tools.Restore("input", "dużo")));
    }

    [Fact]
    public async Task One_person_gets_quieter_and_comes_back()
    {
        await OpenAsync();
        Assert.Contains("nobody", Wrong(await _tools.Volume("Kuba", change: -20)));
        await _tools.Join("Factorio nocą");
        Assert.Contains("no Zenek", Wrong(await _tools.Volume("Zenek", change: -20)));
        var quieter = await _tools.Volume("kuba", change: -20);
        Ok(quieter);
        Assert.Equal(80, _fake.Volume);
        Ok(await Back(quieter));
        Assert.Equal(100, _fake.Volume);
        Ok(await _tools.Volume("jakub99", percent: 0));
        Assert.Equal(0, _fake.Volume);
    }
}
