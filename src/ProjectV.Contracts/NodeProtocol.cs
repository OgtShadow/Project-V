using System.Text.Json;

namespace ProjectV.Contracts;

/// <summary>Messages between the core and a node. The node always opens the connection.</summary>
public static class NodeProtocol
{
    /// <summary>Raise it with every change that an older node or core would not understand.</summary>
    public const int Version = 1;

    public const string Path = "/node";
    public const string DefaultCoreUrl = "http://127.0.0.1:5780";

    /// <summary>Node to core: a <see cref="NodeInfo"/>, after every connection.</summary>
    public const string Register = nameof(Register);

    /// <summary>Core to node: a <see cref="NodeCall"/>.</summary>
    public const string Call = nameof(Call);

    /// <summary>Node to core: a <see cref="NodeResult"/>.</summary>
    public const string Complete = nameof(Complete);
}

public sealed record NodeInfo(int Version, string Name, IReadOnlyList<NodeModule> Modules, IReadOnlyList<NodeModuleFailure> Failures);

/// <param name="Tools">MCP descriptions of the tools.</param>
public sealed record NodeModule(ModuleManifest Manifest, IReadOnlyList<JsonElement> Tools);

public sealed record NodeModuleFailure(string Module, string Reason);

public sealed record NodeCall(string Id, string Tool, JsonElement Arguments);

/// <summary>Either the MCP result of the tool or the reason why the module did not answer.</summary>
public sealed record NodeResult(string Id, JsonElement? Result, string? Error);
