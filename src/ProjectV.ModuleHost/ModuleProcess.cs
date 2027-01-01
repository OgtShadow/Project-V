using System.Text.Json;
using System.Threading.Channels;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ProjectV.Contracts;

namespace ProjectV.ModuleHost;

/// <summary>A running module: its own process, reached over MCP on stdio.</summary>
public sealed class ModuleProcess : IAsyncDisposable
{
    private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(30);

    private readonly McpClient _client;

    private ModuleProcess(ModuleManifest manifest, McpClient client, IReadOnlyList<Tool> tools, ChannelReader<ModuleNotice> notices) =>
        (Manifest, _client, Tools, Notices) = (manifest, client, tools, notices);

    public ModuleManifest Manifest { get; }
    public IReadOnlyList<Tool> Tools { get; }

    /// <summary>What the module says by itself. They wait here until somebody reads them, also those sent during the start.</summary>
    public ChannelReader<ModuleNotice> Notices { get; }

    /// <param name="data">Folder where the module keeps its own data. Created when needed.</param>
    /// <exception cref="ModuleException">The module did not start or its tools differ from module.json.</exception>
    public static async Task<ModuleProcess> StartAsync(string folder, ModuleManifest manifest, string data, CancellationToken cancellationToken)
    {
        var (command, arguments) = ResolveCommand(folder, manifest.Command);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(StartTimeout);

        var notices = Channel.CreateUnbounded<ModuleNotice>();
        ValueTask Receive(JsonRpcNotification notification, CancellationToken _)
        {
            if (notification.Params.Deserialize<ModuleNotice>(JsonSerializerOptions.Web) is { Title: not null, Text: not null } notice)
                notices.Writer.TryWrite(notice);
            return ValueTask.CompletedTask;
        }

        McpClient? client = null;
        try
        {
            client = await McpClient.CreateAsync(new StdioClientTransport(new StdioClientTransportOptions
            {
                Name = manifest.Name,
                Command = command,
                Arguments = arguments,
                WorkingDirectory = folder,
                // Tokens and other settings of the host must not reach modules.
                InheritEnvironmentVariables = false,
                EnvironmentVariables = ModuleEnvironment(data),
            }), new McpClientOptions { Handlers = new() { NotificationHandlers = [new(ModuleNotice.Method, Receive)] } }, cancellationToken: timeout.Token);

            var tools = (await client.ListToolsAsync(cancellationToken: timeout.Token)).Select(t => t.ProtocolTool).ToList();
            var problems = CompareTools(manifest, tools).ToList();
            return problems.Count == 0
                ? new ModuleProcess(manifest, client, tools, notices.Reader)
                : throw new ModuleException(string.Join("; ", problems));
        }
        catch (Exception ex)
        {
            if (client is not null)
                await client.DisposeAsync();

            cancellationToken.ThrowIfCancellationRequested();
            throw ex switch
            {
                ModuleException => ex,
                OperationCanceledException => new ModuleException($"moduł nie odpowiedział w {StartTimeout.TotalSeconds:0} s od uruchomienia"),
                _ => new ModuleException($"nie udało się uruchomić modułu: {ex.Message}", ex),
            };
        }
    }

    /// <exception cref="ModuleException">The module stopped or did not answer within its time limit.</exception>
    public async Task<CallToolResult> CallAsync(string tool, IReadOnlyDictionary<string, object?> arguments, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(Manifest.TimeoutSeconds));
        try
        {
            return await _client.CallToolAsync(tool, arguments, cancellationToken: timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && timeout.IsCancellationRequested)
        {
            throw new ModuleException($"{tool}: brak odpowiedzi w {Manifest.TimeoutSeconds} s");
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ModuleException($"{tool}: moduł {Manifest.Name} nie działa albo odrzucił wywołanie: {ex.Message}", ex);
        }
    }

    public ValueTask DisposeAsync() => _client.DisposeAsync();

    private static (string Command, string[] Arguments) ResolveCommand(string folder, string command)
    {
        var program = Path.Combine(folder, OperatingSystem.IsWindows() ? command + ".exe" : command);
        if (File.Exists(program))
            return (program, []);

        var library = Path.Combine(folder, command + ".dll");
        return File.Exists(library)
            ? ("dotnet", [library])
            : throw new ModuleException($"w katalogu modułu nie ma programu „{command}”");
    }

    private static Dictionary<string, string?> ModuleEnvironment(string data)
    {
        var environment = StdioClientTransportOptions.GetDefaultEnvironmentVariables().ToDictionary(v => v.Key, v => (string?)v.Value);
        foreach (var name in new[] { "DOTNET_ROOT", "TZ" }) // where .NET is, and the time zone of the user in the container
        {
            if (Environment.GetEnvironmentVariable(name) is { } value)
                environment[name] = value;
        }
        environment[ModuleManifest.DataVariable] = data;
        return environment;
    }

    private static IEnumerable<string> CompareTools(ModuleManifest manifest, IReadOnlyList<Tool> tools)
    {
        var names = tools.Select(t => t.Name).ToHashSet();
        foreach (var tool in manifest.Tools.Keys.Where(t => !names.Contains(t)))
            yield return $"narzędzie „{tool}” jest w {ModuleManifest.FileName}, ale nie ma go w programie";
        foreach (var tool in names.Where(t => !manifest.Tools.ContainsKey(t)))
            yield return $"narzędzie „{tool}” jest w programie, ale nie ma go w {ModuleManifest.FileName}";
        foreach (var tool in tools.Where(t => string.IsNullOrWhiteSpace(t.Description)))
            yield return $"narzędzie „{tool.Name}” nie ma opisu";
    }
}

public sealed class ModuleException(string message, Exception? inner = null) : Exception(message, inner);
