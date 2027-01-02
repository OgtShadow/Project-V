using System.Text.Json;
using ProjectV.Contracts;
using ProjectV.ModuleHost;

namespace ProjectV.Core.Modules;

public sealed record ModuleFacts(string Module, IReadOnlyList<Fact> Facts);

public interface IFactSource
{
    Task<ModuleFacts[]> FactsAsync(CancellationToken cancellationToken);
}

/// <summary>What the modules tell about themselves, without the model. Nothing is done, so nothing goes to the journal.</summary>
public sealed class ModuleLists(ModuleRegistry local, NodeRegistry nodes, IToolSource tools, ModuleSwitch modules) : IFactSource
{
    public async Task<IEnumerable<Upcoming>> UpcomingAsync(CancellationToken cancellationToken)
    {
        var lists = await Task.WhenAll(Modules.Where(m => m.Upcoming is not null).Select(m => ReadAsync<Upcoming>(m.Upcoming!, Upcoming.MetadataKey, cancellationToken)));
        return lists.SelectMany(l => l).OrderBy(u => u.At);
    }

    /// <returns>Only from the modules that are switched on, with the name of the module.</returns>
    public async Task<IEnumerable<(string Module, Hint Hint)>> HintsAsync(CancellationToken cancellationToken)
    {
        var lists = await Task.WhenAll(Modules.Where(m => m.Hints is not null && modules.IsOn(m.Name))
            .Select(async m => (await ReadAsync<Hint>(m.Hints!, Hint.MetadataKey, cancellationToken)).Select(h => (m.Name, h))));
        return lists.SelectMany(l => l);
    }

    /// <summary>For the conversation, so without the modules that are switched off.</summary>
    public Task<ModuleFacts[]> FactsAsync(CancellationToken cancellationToken) => FactsAsync(m => modules.IsOn(m.Name), cancellationToken);

    /// <summary>For the user, who may see and delete all of them.</summary>
    public Task<ModuleFacts[]> AllFactsAsync(CancellationToken cancellationToken) => FactsAsync(_ => true, cancellationToken);

    private Task<ModuleFacts[]> FactsAsync(Func<ModuleManifest, bool> from, CancellationToken cancellationToken) =>
        Task.WhenAll(Modules.Where(m => m.Facts is not null && from(m)).Select(async m => new ModuleFacts(m.Name, await ReadAsync<Fact>(m.Facts!.List, Fact.MetadataKey, cancellationToken))));

    public FactTools? FactToolsOf(string module) => Modules.FirstOrDefault(m => m.Name == module)?.Facts;

    private IEnumerable<ModuleManifest> Modules =>
        local.Modules.Select(m => m.Manifest).Concat(nodes.Online ? nodes.Info!.Modules.Select(m => m.Manifest) : []);

    /// <summary>A module that fails is left out, because the list is only a help.</summary>
    private async Task<IReadOnlyList<T>> ReadAsync<T>(string tool, string key, CancellationToken cancellationToken)
    {
        try
        {
            var result = await tools.CallAsync(tool, new Dictionary<string, object?>(), cancellationToken).WaitAsync(TimeSpan.FromSeconds(3), cancellationToken);
            return result.Meta?[key].Deserialize<List<T>>(JsonSerializerOptions.Web) ?? [];
        }
        catch (Exception ex) when (ex is ModuleException or TimeoutException or JsonException)
        {
            return [];
        }
    }
}
