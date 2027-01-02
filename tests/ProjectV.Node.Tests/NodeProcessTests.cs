using System.Diagnostics;
using System.Text.RegularExpressions;
using ProjectV.Client;

namespace ProjectV.Tests;

/// <summary>The real node, started like by the installed V. There is no core, so it only keeps trying to connect.</summary>
public sealed class NodeProcessTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("projectv-node-").FullName;
    private string Log => Path.Combine(_folder, "logs", "node.log");

    public void Dispose() => Repository.DeleteFolder(_folder);

    private NodeProcess Create(string token = "x") => new(
        "dotnet", [Path.Combine(Repository.Root, "src", "ProjectV.Node", "bin", Directory.GetParent(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar))!.Name, "net10.0", "ProjectV.Node.dll"), "--background"],
        new Dictionary<string, string>
        {
            ["PROJECTV_TOKEN"] = token,
            ["PROJECTV_CORE_URL"] = "http://127.0.0.1:1",
            ["PROJECTV_MODULES"] = Path.Combine(_folder, "modules"),
            ["PROJECTV_DATA"] = _folder,
        }, Log, TimeSpan.FromMilliseconds(50));

    private string Read()
    {
        if (!File.Exists(Log))
            return "";
        using var reader = new StreamReader(new FileStream(Log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
        return reader.ReadToEnd();
    }

    private async Task WaitForAsync(string text, int times = 1)
    {
        for (var clock = Stopwatch.StartNew(); Regex.Count(Read(), Regex.Escape(text)) < times; await Task.Delay(50))
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(30), Read());
    }

    [Fact]
    public async Task Node_stops_by_itself_when_the_program_that_started_it_is_done()
    {
        using var stop = new CancellationTokenSource();
        var run = Create().RunAsync(stop.Token);
        await WaitForAsync("nie odpowiada");

        stop.Cancel();
        await run.WaitAsync(TimeSpan.FromSeconds(9)); // after 10 seconds it would be killed

        Assert.Contains("z kodem 0", Read());
    }

    [Fact]
    public async Task Node_that_ends_is_started_again()
    {
        using var stop = new CancellationTokenSource();
        var run = Create(token: "").RunAsync(stop.Token);

        await WaitForAsync("z kodem 1", times: 2);

        stop.Cancel();
        await run.WaitAsync(TimeSpan.FromSeconds(15));
    }
}
