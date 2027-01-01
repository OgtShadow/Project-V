using System.Text.Json;
using ModelContextProtocol.Server;
using ProjectV.Contracts;

namespace ProjectV.ModuleSdk;

/// <summary>Lets a module speak first, e.g. with a reminder. Works for modules that run in the core.</summary>
public interface INotices
{
    Task SendAsync(ModuleNotice notice, CancellationToken cancellationToken);
}

internal sealed class Notices(McpServer server) : INotices
{
    public async Task SendAsync(ModuleNotice notice, CancellationToken cancellationToken)
    {
        while (server.ClientInfo is null) // the host has not connected yet
            await Task.Delay(50, cancellationToken);
        await server.SendNotificationAsync(ModuleNotice.Method, notice, JsonSerializerOptions.Web, cancellationToken);
    }
}
