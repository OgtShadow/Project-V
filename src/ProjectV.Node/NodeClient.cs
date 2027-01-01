using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using ModelContextProtocol;
using ProjectV.Contracts;
using ProjectV.ModuleHost;

namespace ProjectV.Node;

/// <summary>Connects this computer to the core, reports its modules and runs the calls it gets. Comes back by itself after a failure.</summary>
public sealed class NodeClient(Uri core, string token, ModuleRegistry modules, TextWriter output)
{
    private static readonly TimeSpan[] RetryDelays = [.. new[] { 0.5, 1, 2, 5 }.Select(TimeSpan.FromSeconds)];

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        // The token would travel in plain text.
        if (core.Scheme != Uri.UriSchemeHttps && !core.IsLoopback)
            throw new ArgumentException($"Adres rdzenia {core} nie jest lokalny, więc musi zaczynać się od https.");

        string? lastProblem = null;
        for (var attempt = 0; !cancellationToken.IsCancellationRequested; attempt++)
        {
            try
            {
                await using var connection = Connect(out var closed);
                await connection.StartAsync(cancellationToken);
                await connection.InvokeAsync(NodeProtocol.Register, Describe(), cancellationToken);
                output.WriteLine($"Połączono z rdzeniem {core}.");
                (attempt, lastProblem) = (-1, null);

                await closed.WaitAsync(cancellationToken);
                output.WriteLine("Połączenie z rdzeniem zostało zerwane, łączę ponownie.");
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                // The same problem is reported once, not at every attempt.
                var problem = Explain(ex);
                if (problem != lastProblem)
                    output.WriteLine($"{problem} Próbuję dalej.");
                lastProblem = problem;
            }
            catch (OperationCanceledException)
            {
                return;
            }

            await Task.Delay(RetryDelays[Math.Clamp(attempt, 0, RetryDelays.Length - 1)], cancellationToken)
                .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    private HubConnection Connect(out Task closed)
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(core, NodeProtocol.Path), o => o.AccessTokenProvider = () => Task.FromResult<string?>(token))
            .WithKeepAliveInterval(TimeSpan.FromSeconds(5))
            .WithServerTimeout(TimeSpan.FromSeconds(15))
            .Build();

        var end = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.Closed += _ =>
        {
            end.TrySetResult();
            return Task.CompletedTask;
        };
        closed = end.Task;

        // Not awaited, so a slow tool does not hold up the next calls.
        connection.On<NodeCall>(NodeProtocol.Call, call => { _ = HandleAsync(connection, call); });
        return connection;
    }

    private async Task HandleAsync(HubConnection connection, NodeCall call)
    {
        NodeResult answer;
        try
        {
            var arguments = call.Arguments.Deserialize<Dictionary<string, object?>>()!;
            var result = await modules.CallAsync(call.Tool, arguments);
            answer = new(call.Id, JsonSerializer.SerializeToElement(result, McpJsonUtilities.DefaultOptions), null);
        }
        catch (Exception ex)
        {
            answer = new(call.Id, null, ex.Message);
        }

        try
        {
            await connection.InvokeAsync(NodeProtocol.Complete, answer);
        }
        catch (Exception ex)
        {
            output.WriteLine($"Nie udało się odesłać wyniku {call.Tool}: {ex.Message}");
        }
    }

    private NodeInfo Describe() => new(
        NodeProtocol.Version,
        Environment.MachineName,
        [.. modules.Modules.Select(m => new NodeModule(m.Manifest,
            [.. m.Tools.Select(t => JsonSerializer.SerializeToElement(t, McpJsonUtilities.DefaultOptions))]))],
        [.. modules.Failures.Select(f => new NodeModuleFailure(f.Module, f.Reason))]);

    private string Explain(Exception ex) => ex switch
    {
        HttpRequestException { StatusCode: System.Net.HttpStatusCode.Unauthorized } => "Rdzeń odrzucił token.",
        HttpRequestException => $"Rdzeń {core} nie odpowiada.",
        HubException => $"Rdzeń odrzucił węzeł: {ex.Message}",
        _ => $"Nie udało się połączyć z rdzeniem: {ex.Message}",
    };
}
