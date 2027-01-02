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
public sealed class ModuleLists(ModuleRegistry local, NodeRegistry nodes, IToolSource tools) : IFactSource
{
    public async Task<IEnumerable<Upcoming>> UpcomingAsync(CancellationToken cancellationToken)
    {
        var lists = await Task.WhenAll(Modules.Where(m => m.Upcoming is not null).Select(m => ReadAsync<Upcoming>(m.Upcoming!, Upcoming.MetadataKey, cancellationToken)));
        return lists.SelectMany(l => l).OrderBy(u => u.At);
    }

    public Task<ModuleFacts[]> FactsAsync(CancellationToken cancellationToken) =>
        Task.WhenAll(Modules.Where(m => m.Facts is not null).Select(async m => new ModuleFacts(m.Name, await ReadAsync<Fact>(m.Facts!.List, Fact.MetadataKey, cancellationToken))));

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
