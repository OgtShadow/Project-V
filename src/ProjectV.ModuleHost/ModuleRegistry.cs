using ModelContextProtocol.Protocol;
using ProjectV.Contracts;

namespace ProjectV.ModuleHost;

/// <summary>Tools that can be called by name, no matter where their modules run.</summary>
public interface IToolSource
{
    ToolManifest? Find(string tool);

    /// <summary>True when the module of the tool names the other one in "uses", so it may ask the core to run it.</summary>
    bool MayUse(string tool, string other) => false;

    /// <summary>True when the tool changes what V remembers about the user.</summary>
    bool Remembers(string tool) => false;

    /// <returns>The module of the tool when the user has switched it off. What was done before can still be undone.</returns>
    string? SwitchedOff(string tool) => null;

    Task<CallToolResult> CallAsync(string tool, IReadOnlyDictionary<string, object?> arguments, CancellationToken cancellationToken = default);
}

public sealed record ModuleFailure(string Module, string Reason);

/// <summary>Finds modules on disk, starts them and routes calls by tool name. A broken module never stops the others.</summary>
public sealed class ModuleRegistry : IToolSource, IAsyncDisposable
{
    private readonly Dictionary<string, ModuleProcess> _byTool;

    private ModuleRegistry(IReadOnlyList<ModuleProcess> modules, IReadOnlyList<ModuleFailure> failures)
    {
        Modules = modules;
        Failures = failures;
        _byTool = modules.SelectMany(m => m.Tools.Select(t => (t.Name, m))).ToDictionary(x => x.Name, x => x.m);
    }

    public IReadOnlyList<ModuleProcess> Modules { get; }
    public IReadOnlyList<ModuleFailure> Failures { get; }

    /// <summary>Loads every folder in <paramref name="root"/> that has a module.json and runs on this host.</summary>
    /// <param name="data">Every module gets a folder of its own there. Null keeps the data inside the folder of the module, for tests.</param>
    public static async Task<ModuleRegistry> LoadAsync(string root, RunsOn host, string? data = null, CancellationToken cancellationToken = default)
    {
        var folders = Directory.Exists(root)
            ? Directory.GetDirectories(root).Where(d => File.Exists(Path.Combine(d, ModuleManifest.FileName))).Order(StringComparer.Ordinal)
            : Enumerable.Empty<string>();

        var results = await Task.WhenAll(folders.Select(f => TryStartAsync(Path.GetFullPath(f), host, data, cancellationToken)));
        var registry = new ModuleRegistry(
            [.. results.Select(r => r.Module).OfType<ModuleProcess>()],
            [.. results.Select(r => r.Failure).OfType<ModuleFailure>()]);

        if (cancellationToken.IsCancellationRequested)
        {
            await registry.DisposeAsync();
            cancellationToken.ThrowIfCancellationRequested();
        }

        return registry;
    }

    public ToolManifest? Find(string tool) =>
        _byTool.TryGetValue(tool, out var module) ? module.Manifest.Tools[tool] : null;

    public string? ModuleOf(string tool) => _byTool.GetValueOrDefault(tool)?.Manifest.Name;

    public bool MayUse(string tool, string other) => _byTool.TryGetValue(tool, out var module) && module.Manifest.Uses.Contains(other);

    public bool Remembers(string tool) => _byTool.TryGetValue(tool, out var module) && module.Manifest is { Facts: not null } manifest && manifest.Tools[tool].Risk > 0;

    /// <exception cref="ModuleException">No such tool, or its module failed.</exception>
    public Task<CallToolResult> CallAsync(string tool, IReadOnlyDictionary<string, object?> arguments, CancellationToken cancellationToken = default) =>
        _byTool.TryGetValue(tool, out var module)
            ? module.CallAsync(tool, arguments, cancellationToken)
            : throw new ModuleException($"nie ma narzędzia „{tool}”");

    public async ValueTask DisposeAsync() =>
        await Task.WhenAll(Modules.Select(m => m.DisposeAsync().AsTask()));

    private static async Task<(ModuleProcess? Module, ModuleFailure? Failure)> TryStartAsync(string folder, RunsOn host, string? data, CancellationToken cancellationToken)
    {
        try
        {
            var manifest = ModuleManifest.Load(Path.Combine(folder, ModuleManifest.FileName));
            return manifest.RunsOn == host
                ? (await ModuleProcess.StartAsync(folder, manifest, Path.Combine(data ?? folder, data is null ? "data" : manifest.Name), cancellationToken), null)
                : (null, null);
        }
        catch (Exception ex)
        {
            return (null, new ModuleFailure(Path.GetFileName(folder), ex.Message));
        }
    }
}
