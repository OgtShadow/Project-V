using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ProjectV.Contracts;
using ProjectV.Core.Chat;
using ProjectV.Core.Queue;
using ProjectV.Core.Routines;
using ProjectV.ModuleHost;

namespace ProjectV.Core.Modules;

/// <summary>Knows the node and its modules. They stay known when the node is away, so the user hears what is missing.</summary>
public sealed class NodeRegistry(IHubContext<NodeHub> hub, ModuleRegistry local, ILogger<NodeRegistry> log) : IToolSource
{
    /// <summary>Added to the time limit of the module, which the node watches itself.</summary>
    private static readonly TimeSpan Margin = TimeSpan.FromSeconds(5);

    private sealed record Connected(string ConnectionId, NodeInfo Info, Dictionary<string, NodeModule> ByTool, bool Online);

    private readonly ConcurrentDictionary<string, (string ConnectionId, TaskCompletionSource<NodeResult> Result)> _calls = new();
    private readonly Lock _lock = new();
    private volatile Connected? _node;

    public NodeInfo? Info => _node?.Info;
    public bool Online => _node?.Online == true;
    public IEnumerable<Tool> Tools => (Info?.Modules ?? []).SelectMany(ReadTools);

    public static IEnumerable<Tool> ReadTools(NodeModule module) =>
        module.Tools.Select(t => t.Deserialize<Tool>(McpJsonUtilities.DefaultOptions)!);

    /// <summary>A new connection replaces the old one, which may only look alive after a network failure.</summary>
    public void Register(string connectionId, NodeInfo info)
    {
        // A module of the core wins, so that a node cannot take over its tools.
        var taken = local.Modules.Select(m => m.Manifest.Name).ToHashSet();
        var failures = info.Failures.Concat(info.Modules.Where(m => taken.Contains(m.Manifest.Name))
            .Select(m => new NodeModuleFailure(m.Manifest.Name, "moduł o tej nazwie działa już w rdzeniu")));
        info = info with { Modules = [.. info.Modules.Where(m => !taken.Contains(m.Manifest.Name))], Failures = [.. failures] };
        var byTool = info.Modules.SelectMany(m => m.Manifest.Tools.Keys.Select(t => (t, m))).ToDictionary(x => x.t, x => x.m);

        string? previous;
        lock (_lock)
        {
            previous = _node?.ConnectionId;
            _node = new Connected(connectionId, info, byTool, Online: true);
        }

        if (previous is not null && previous != connectionId)
            FailCalls(previous);
        log.LogInformation("Węzeł {Node} połączony, moduły: {Modules}", info.Name, string.Join(", ", info.Modules.Select(m => m.Manifest.Name)));
    }

    public void Disconnect(string connectionId)
    {
        lock (_lock)
        {
            if (_node?.ConnectionId == connectionId)
            {
                _node = _node with { Online = false };
                log.LogWarning("Węzeł {Node} rozłączony", _node.Info.Name);
            }
        }

        FailCalls(connectionId);
    }

    public void Complete(string connectionId, NodeResult result)
    {
        if (_calls.TryGetValue(result.Id, out var call) && call.ConnectionId == connectionId)
            call.Result.TrySetResult(result);
    }

    public ToolManifest? Find(string tool) =>
        _node is { } node && node.ByTool.TryGetValue(tool, out var module) ? module.Manifest.Tools[tool] : null;

    public string? ModuleOf(string tool) => _node is { } node && node.ByTool.TryGetValue(tool, out var module) ? module.Manifest.Name : null;

    public bool MayUse(string tool, string other) =>
        _node is { } node && node.ByTool.TryGetValue(tool, out var module) && module.Manifest.Uses.Contains(other);

    public bool Remembers(string tool) =>
        _node is { } node && node.ByTool.TryGetValue(tool, out var module) && module.Manifest is { Facts: not null } manifest && manifest.Tools[tool].Risk > 0;

    public async Task<CallToolResult> CallAsync(string tool, IReadOnlyDictionary<string, object?> arguments, CancellationToken cancellationToken = default)
    {
        if (_node is not { } node || !node.ByTool.TryGetValue(tool, out var module))
            throw new ModuleException($"nie ma narzędzia „{tool}”");
        if (!node.Online)
            throw new ModuleException($"{tool}: komputer {node.Info.Name} nie jest połączony z V");

        var id = Guid.NewGuid().ToString("N");
        var completion = new TaskCompletionSource<NodeResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        _calls[id] = (node.ConnectionId, completion);
        try
        {
            // The node may have gone after the check above and before the call was added to the list.
            if (_node is not { Online: true } current || current.ConnectionId != node.ConnectionId)
                throw new ModuleException(ConnectionLost(tool));

            await hub.Clients.Client(node.ConnectionId).SendAsync(
                NodeProtocol.Call, new NodeCall(id, tool, JsonSerializer.SerializeToElement(arguments)), cancellationToken);

            var limit = TimeSpan.FromSeconds(module.Manifest.TimeoutSeconds) + Margin;
            var result = await completion.Task.WaitAsync(limit, cancellationToken);
            return result.Result is { } content
                ? content.Deserialize<CallToolResult>(McpJsonUtilities.DefaultOptions)!
                : throw new ModuleException(result.Error ?? ConnectionLost(tool));
        }
        catch (TimeoutException)
        {
            throw new ModuleException($"{tool}: komputer {node.Info.Name} nie odpowiedział na czas");
        }
        finally
        {
            _calls.TryRemove(id, out _);
        }
    }

    private static string ConnectionLost(string tool) =>
        $"{tool}: połączenie z komputerem zostało zerwane, działanie mogło zostać wykonane";

    private void FailCalls(string connectionId)
    {
        foreach (var (id, call) in _calls.Where(c => c.Value.ConnectionId == connectionId))
            call.Result.TrySetResult(new NodeResult(id, null, null));
    }
}

/// <summary>Entry point for nodes. The token is checked before a connection gets here.</summary>
public sealed class NodeHub(NodeRegistry nodes) : Hub
{
    [HubMethodName(NodeProtocol.Register)]
    public void Register(NodeInfo info)
    {
        if (info.Version != NodeProtocol.Version)
            throw new HubException($"rdzeń i węzeł są w różnych wersjach ({NodeProtocol.Version} i {info.Version}), zaktualizuj oba");
        nodes.Register(Context.ConnectionId, info);
    }

    [HubMethodName(NodeProtocol.Complete)]
    public void Complete(NodeResult result) => nodes.Complete(Context.ConnectionId, result);

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        nodes.Disconnect(Context.ConnectionId);
        return Task.CompletedTask;
    }
}

public interface IToolCatalog : IToolSource
{
    /// <summary>Descriptions of the tools that can be used now.</summary>
    IEnumerable<Tool> List();

    /// <summary>What the modules do that the user has switched off.</summary>
    IEnumerable<string> SwitchedOff() => [];
}

/// <summary>All tools, no matter if their module runs in the core or on the node.</summary>
public sealed class AllTools(ModuleRegistry local, NodeRegistry nodes, RoutineStore routines, ModuleSwitch modules, CardHold card, QueueStore queue, CoreSettings settings) : IToolCatalog
{
    /// <summary>They belong to the core, so only the conversation uses them.</summary>
    public static bool IsOfCore(string tool) => tool is RoutineStore.Tool or RoutineStore.ShowTool or CardHold.Tool or CardHold.LoadTool;

    public ToolManifest? Find(string tool) => tool switch
    {
        RoutineStore.Tool => RoutineStore.Manifest,
        RoutineStore.ShowTool => RoutineStore.ShowManifest,
        RoutineStore.StartTool => RoutineStore.StartManifest,
        RoutineStore.KeepTool => RoutineStore.KeepManifest,
        CardHold.Tool => CardHold.Manifest,
        CardHold.LoadTool => CardHold.LoadManifest,
        _ => local.Find(tool) ?? nodes.Find(tool),
    };

    public bool MayUse(string tool, string other) => local.Find(tool) is null ? nodes.MayUse(tool, other) : local.MayUse(tool, other);

    public bool Remembers(string tool) => local.Find(tool) is null ? nodes.Remembers(tool) : local.Remembers(tool);

    public string? SwitchedOff(string tool) => (local.ModuleOf(tool) ?? nodes.ModuleOf(tool)) is { } module && !modules.IsOn(module) ? module : null;

    public IEnumerable<string> SwitchedOff() => local.Modules.Select(m => m.Manifest).Concat(nodes.Info?.Modules.Select(m => m.Manifest) ?? [])
        .Where(m => !modules.IsOn(m.Name)).Select(m => m.Description);

    public IEnumerable<Tool> List() => local.Modules.SelectMany(m => m.Tools).Concat(nodes.Online ? nodes.Tools : []).Where(t => SwitchedOff(t.Name) is null).Append(CardHold.Description);

    public Task<CallToolResult> CallAsync(string tool, IReadOnlyDictionary<string, object?> arguments, CancellationToken cancellationToken = default) =>
        tool == CardHold.Tool ? HoldAsync(arguments.GetValueOrDefault("mode")?.ToString(), arguments.GetValueOrDefault("until")?.ToString()?.Trim(), cancellationToken)
        : tool == RoutineStore.StartTool ? Task.FromResult(Enqueue(arguments.GetValueOrDefault("name")?.ToString() ?? ""))
        : tool == RoutineStore.KeepTool ? Task.FromResult(Keep(arguments))
        : tool == CardHold.LoadTool ? Task.FromResult(arguments.Count == 0 ? EndHold() : LendCard())
        : tool is RoutineStore.Tool or RoutineStore.ShowTool ? Task.FromResult(Show(arguments.GetValueOrDefault("name")?.ToString() ?? "", arguments.GetValueOrDefault("with")?.ToString(), RoutineStore.SkipOf(arguments)))
        : local.Find(tool) is null ? nodes.CallAsync(tool, arguments, cancellationToken) : local.CallAsync(tool, arguments, cancellationToken);

    /// <summary>Only says what will be: the model itself leaves the card at the end of the message, because it may still have to answer.</summary>
    private async Task<CallToolResult> HoldAsync(string? name, string? until, CancellationToken cancellationToken)
    {
        var asked = name is { Length: > 0 } ? CardHold.ReadMode(name) : null;
        if (asked is null && name is { Length: > 0 })
            return new() { Content = [new TextContentBlock { Text = $"nie ma trybu „{name}”" }], IsError = true };
        if (asked == CardMode.Full)
        {
            card.End();
            return new() { Content = [new TextContentBlock { Text = "Tryb pełny: V może znów używać całej karty. Model wczyta się przy następnym poleceniu." }] };
        }

        var mode = asked ?? (until is { Length: > 0 } ? card.ChosenFor(until) : null) ?? CardMode.Off;
        if (until is not { Length: > 0 })
        {
            if (!card.Change(mode))
            {
                if (mode == CardMode.Off)
                    return Undoable("Karta będzie wolna do następnego polecenia, które potrzebuje modelu.");
                card.Start(mode, null, null);
            }
        }
        else if (card.ReadTime(until) is { } moment)
            card.Start(mode, moment, null);
        else if (await IsRunningAsync(until, cancellationToken) is { Problem: { } problem })
            return new() { Content = [new TextContentBlock { Text = problem }], IsError = true };
        else
            card.Start(mode, null, until);
        if (mode == CardMode.Lean)
            return Undoable($"Tryb oszczędny {card.Until}: model zajmie ok. {settings.Lean.Size} GB karty, więc odpowiedzi będą wolniejsze, a z rozmowy V widzi tylko koniec. Wcześniej kończy to „koniec grania”.");
        return Undoable($"Karta będzie wolna {card.Reason}. Do tego czasu działają gotowe zdania i rutyny, a o wczytanie modelu zapytam. Wcześniej kończy to „koniec grania”.");

        // The way back needs no arguments.
        static CallToolResult Undoable(string text) => new()
        {
            Content = [new TextContentBlock { Text = text }], Meta = new() { [ToolManifest.UndoMetadataKey] = new System.Text.Json.Nodes.JsonObject() },
        };
    }

    private CallToolResult Keep(IReadOnlyDictionary<string, object?> arguments)
    {
        var name = arguments.GetValueOrDefault("name")?.ToString() ?? "";
        var steps = JsonSerializer.Deserialize<List<RoutineStep>>(JsonSerializer.Serialize(arguments.GetValueOrDefault("steps")), JsonSerializerOptions.Web) ?? [];
        var free = name.Length > 0 && steps.Count > 0 && routines.Named(name) is null;
        if (free)
            routines.Save(new(Guid.CreateVersion7().ToString(), name, [], steps));
        return new() { Content = [new TextContentBlock { Text = free ? $"Rutyna „{name}” jest zapisana." : $"jest już rutyna „{name}”" }], IsError = !free };
    }

    private CallToolResult Enqueue(string name)
    {
        var added = routines.Named(name) is not null && queue.Add(name) is not null;
        return new() { Content = [new TextContentBlock { Text = added ? "Rutyna czeka w kolejce." : $"nie ma rutyny „{name}” albo kolejka jest pełna" }], IsError = !added };
    }

    /// <summary>The way back from <see cref="CardHold.Tool"/>.</summary>
    private CallToolResult EndHold()
    {
        card.End();
        return new() { Content = [new TextContentBlock { Text = "V może znów używać karty." }] };
    }

    private CallToolResult LendCard()
    {
        card.Lend();
        return new() { Content = [new TextContentBlock { Text = "Mniejszy model odpowie i zwolni kartę." }] };
    }

    /// <returns>Running is null when nobody knows. Then the problem says why.</returns>
    public async Task<(bool? Running, string? Problem)> IsRunningAsync(string app, CancellationToken cancellationToken)
    {
        var tool = local.Modules.Select(m => m.Manifest).Concat(nodes.Online ? nodes.Info!.Modules.Select(m => m.Manifest) : [])
            .FirstOrDefault(m => m.Running is not null && modules.IsOn(m.Name))?.Running;
        if (tool is null)
            return (null, "Nie mam teraz jak sprawdzić, czy program działa.");
        try
        {
            var result = await CallAsync(tool, new Dictionary<string, object?> { ["name"] = app }, cancellationToken);
            return result.IsError != true && result.Meta?[RunningProgram.MetadataKey] is { } running
                ? ((bool)running!, null)
                : (null, string.Join('\n', result.Content.OfType<TextContentBlock>().Select(c => c.Text)));
        }
        catch (ModuleException ex)
        {
            return (null, ex.Message);
        }
    }

    /// <summary>The steps themselves go through the guard one by one, so here the routine only says what they are.</summary>
    private CallToolResult Show(string name, string? with, IReadOnlyCollection<int> skip)
    {
        var routine = routines.Named(name) ?? throw new ModuleException($"nie ma rutyny „{name}”");
        var steps = RoutineStore.Fill(routine, with, skip).Routine.Steps;
        var text = string.Join('\n', steps.Select((s, i) => $"{i + 1}. {RoutineBook.TitleOf(this, s)}{(skip.Contains(i + 1) ? " (pomijam)" : s.AlwaysAsk || Find(s.Tool)?.AlwaysAsk == true ? " (zapytam osobno)" : "")}"));
        return new() { Content = [new TextContentBlock { Text = text }] };
    }
}
