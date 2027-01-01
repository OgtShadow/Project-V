using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using ProjectV.Contracts;
using ProjectV.ModuleHost;

namespace ProjectV.Tests;

/// <summary>Every module passes the same tests. New modules in modules/ are picked up without changes here.</summary>
public class ModuleContractTests
{
    private static string Sources => Path.Combine(Repository.Root, "modules");

    /// <summary>Without templates ("_") and without build output that stays after switching to a branch that has no such module.</summary>
    private static IEnumerable<string> OwnModules =>
        Directory.GetDirectories(Sources).Where(d => File.Exists(Path.Combine(d, ModuleManifest.FileName)))
            .Select(d => Path.GetFileName(d)!).Where(n => !n.StartsWith('_'));

    public static TheoryData<string> Modules =>
        [.. OwnModules.Select(n => Path.Combine("artifacts", "modules", n)), Path.Combine("artifacts", "sample-modules", "sample")];

    [Theory]
    [MemberData(nameof(Modules))]
    public async Task Starts_alone_with_the_tools_from_its_manifest(string module)
    {
        var (folder, manifest) = Load(module);
        await using var process = await ModuleProcess.StartAsync(folder, manifest, Path.Combine(folder, "data"), default);

        Assert.Equal(manifest.Tools.Keys.Order(), process.Tools.Select(t => t.Name).Order());
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public async Task Grants_and_titles_use_only_arguments_that_exist(string module)
    {
        var (folder, manifest) = Load(module);
        await using var process = await ModuleProcess.StartAsync(folder, manifest, Path.Combine(folder, "data"), default);

        foreach (var tool in process.Tools)
        {
            var arguments = tool.InputSchema.TryGetProperty("properties", out var p) ? p.EnumerateObject().Select(a => a.Name) : [];
            var settings = manifest.Tools[tool.Name];
            var inPhrases = (settings.Phrases ?? new Dictionary<string, IReadOnlyDictionary<string, JsonElement>>())
                .SelectMany(p => p.Value.Keys.Concat(ToolManifest.ArgumentPattern().Matches(p.Key).Select(m => m.Groups[1].Value)));
            Assert.Empty((settings.Scope ?? []).Concat(settings.ShownArguments()).Concat(inPhrases).Except(arguments));
        }
    }

    /// <summary>The user sees the title in questions, in the journal and next to "Cofnij". The sample module is without, to test the raw form.</summary>
    [Theory]
    [MemberData(nameof(Modules))]
    public void Describes_its_tools_to_the_user(string module)
    {
        var (_, manifest) = Load(module);
        if (manifest.Name == "sample")
            return;
        Assert.All(manifest.Tools, t => Assert.False(string.IsNullOrWhiteSpace(t.Value.Title), $"{t.Key}: title"));
        Assert.All(manifest.Tools.Where(t => t.Value.Risk == ToolManifest.HighestRisk), t => Assert.False(string.IsNullOrWhiteSpace(t.Value.Button), $"{t.Key}: button"));
    }

    [LinuxTheory]
    [MemberData(nameof(Modules))]
    public async Task Opens_no_ports(string module)
    {
        var (folder, manifest) = Load(module);
        await using var process = await ModuleProcess.StartAsync(folder, manifest, Path.Combine(folder, "data"), default);

        var pids = Process.GetProcesses().Where(p => CommandLine(p.Id).Contains(folder)).Select(p => p.Id).ToList();
        Assert.NotEmpty(pids);
        Assert.Empty(pids.SelectMany(ListeningSockets));
    }

    [LinuxTheory]
    [InlineData("127.0.0.1")]
    public void Port_check_sees_an_open_port(string address)
    {
        using var listener = new TcpListener(IPAddress.Parse(address), 0);
        listener.Start();
        Assert.NotEmpty(ListeningSockets(Environment.ProcessId));
    }

    [Fact]
    public void Every_module_has_tests_and_documentation()
    {
        foreach (var module in OwnModules)
        {
            Assert.NotEmpty(Directory.GetFiles(Path.Combine(Sources, module, "tests"), "*.csproj"));
            Assert.True(File.Exists(Path.Combine(Repository.Root, "docs", "umiejetnosci", module + ".md")), $"Brak dokumentacji modułu {module}.");
        }
    }

    private static (string Folder, ModuleManifest Manifest) Load(string module)
    {
        var folder = Path.Combine(Repository.Root, module);
        return (folder, ModuleManifest.Load(Path.Combine(folder, ModuleManifest.FileName)));
    }

    private static string CommandLine(int pid)
    {
        try { return File.ReadAllText($"/proc/{pid}/cmdline"); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return ""; }
    }

    private static string LinkTarget(string path)
    {
        try { return Path.GetFileName(new FileInfo(path).LinkTarget) ?? ""; }
        catch (IOException) { return ""; } // closed in the meantime
    }

    private static IEnumerable<string> ListeningSockets(int pid)
    {
        const string listening = "0A";
        var own = Directory.GetFiles($"/proc/{pid}/fd").Select(LinkTarget).ToHashSet();
        return new[] { $"/proc/{pid}/net/tcp", $"/proc/{pid}/net/tcp6" }
            .Where(File.Exists) // no tcp6 where IPv6 is off
            .SelectMany(p => File.ReadLines(p).Skip(1))
            .Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Where(c => c[3] == listening && own.Contains($"socket:[{c[9]}]"))
            .Select(c => c[1]);
    }
}

/// <summary>The check reads /proc, so it runs on Linux and on GitHub.</summary>
public sealed class LinuxTheoryAttribute : TheoryAttribute
{
    public LinuxTheoryAttribute()
    {
        if (!OperatingSystem.IsLinux())
            Skip = "Sprawdzane na Linuksie.";
    }
}
