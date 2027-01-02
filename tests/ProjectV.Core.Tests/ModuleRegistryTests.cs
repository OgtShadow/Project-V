using System.Diagnostics;
using ModelContextProtocol.Protocol;
using ProjectV.Contracts;
using ProjectV.ModuleHost;

namespace ProjectV.Tests;

/// <summary>Uses copies of the real sample module, started as separate processes.</summary>
public sealed class ModuleRegistryTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("projectv modules ").FullName;

    [Fact]
    public async Task Every_module_has_a_data_folder_outside_its_program()
    {
        Repository.CopySampleModule(Path.Combine(_root, "modules", "sample"));
        var data = Path.Combine(_root, "data");
        await using var registry = await ModuleRegistry.LoadAsync(Path.Combine(_root, "modules"), RunsOn.Desktop, data);

        var result = await registry.CallAsync("sample_data", new Dictionary<string, object?> { ["text"] = "zażółć" });

        var file = Path.Combine(data, "sample", "sample.txt");
        Assert.Equal(file, ((TextContentBlock)result.Content[0]).Text);
        Assert.Equal("zażółć", File.ReadAllText(file));
    }

    public void Dispose() => Repository.DeleteFolder(_root);

    private void AddSample(string folder = "sample", string from = "", string to = "")
    {
        var target = Path.Combine(_root, folder);
        Repository.CopySampleModule(target);

        if (from != "")
        {
            var manifest = Path.Combine(target, ModuleManifest.FileName);
            Assert.Contains(from, File.ReadAllText(manifest));
            File.WriteAllText(manifest, File.ReadAllText(manifest).Replace(from, to));
        }
    }

    private Task<ModuleRegistry> LoadAsync(RunsOn host = RunsOn.Desktop) => ModuleRegistry.LoadAsync(_root, host);

    private static async Task<string> CallAsync(ModuleRegistry registry, string tool, string name, object value)
    {
        var result = await registry.CallAsync(tool, new Dictionary<string, object?> { [name] = value });
        return string.Concat(result.Content.OfType<TextContentBlock>().Select(c => c.Text));
    }

    [Fact]
    public async Task Valid_module_works_and_broken_ones_are_rejected_with_a_reason()
    {
        AddSample();
        AddSample("misspelled", "\"risk\"", "\"risc\"");
        AddSample("wrongname");
        Directory.CreateDirectory(Path.Combine(_root, "not-a-module"));

        await using var registry = await LoadAsync();

        Assert.Equal("zażółć", await CallAsync(registry, "sample_echo", "text", "zażółć"));
        Assert.Equal(["misspelled", "wrongname"], registry.Failures.Select(f => f.Module));
        Assert.Contains("risc", registry.Failures[0].Reason);
        Assert.Contains("katalog", registry.Failures[1].Reason);
    }

    [Theory]
    [InlineData("\"sample_wait\"", "\"sample_other\"", "sample_other")]
    [InlineData("ProjectV.Modules.Sample", "Missing", "nie ma programu")]
    public async Task Module_that_differs_from_its_manifest_is_rejected(string from, string to, string reason)
    {
        AddSample(from: from, to: to);

        await using var registry = await LoadAsync();

        Assert.Empty(registry.Modules);
        Assert.Contains(reason, Assert.Single(registry.Failures).Reason);
    }

    [Fact]
    public async Task Module_for_another_host_is_skipped()
    {
        AddSample();

        await using var registry = await LoadAsync(RunsOn.Core);

        Assert.Empty(registry.Modules);
        Assert.Empty(registry.Failures);
    }

    [Fact]
    public async Task Missing_folder_means_no_modules()
    {
        await using var registry = await ModuleRegistry.LoadAsync(Path.Combine(_root, "missing"), RunsOn.Core);
        Assert.Empty(registry.Modules);
    }

    [Fact]
    public async Task Slow_tool_is_stopped_at_the_time_limit_and_the_module_keeps_working()
    {
        AddSample();
        await using var registry = await LoadAsync();

        var watch = Stopwatch.StartNew();
        var error = await Assert.ThrowsAsync<ModuleException>(() => CallAsync(registry, "sample_wait", "seconds", 60));

        Assert.Contains("2 s", error.Message);
        Assert.InRange(watch.Elapsed.TotalSeconds, 1, 20);
        Assert.Equal("a", await CallAsync(registry, "sample_echo", "text", "a"));
    }

    [Fact]
    public async Task Crash_is_reported_and_does_not_break_the_host()
    {
        AddSample();
        await using var registry = await LoadAsync();

        await Assert.ThrowsAsync<ModuleException>(() => CallAsync(registry, "sample_crash", "x", 1));
        await Assert.ThrowsAsync<ModuleException>(() => CallAsync(registry, "sample_echo", "text", "a"));
    }

    [Fact]
    public async Task Unknown_tool_is_reported()
    {
        await using var registry = await LoadAsync();
        await Assert.ThrowsAsync<ModuleException>(() => CallAsync(registry, "files_find", "x", 1));
    }

    [Fact]
    public async Task Module_does_not_see_settings_of_the_host()
    {
        AddSample();
        Environment.SetEnvironmentVariable("PROJECTV_TOKEN", "secret");
        try
        {
            await using var registry = await LoadAsync();
            Assert.Equal("false", await CallAsync(registry, "sample_environment", "name", "PROJECTV_TOKEN"));
        }
        finally
        {
            Environment.SetEnvironmentVariable("PROJECTV_TOKEN", null);
        }
    }
}
