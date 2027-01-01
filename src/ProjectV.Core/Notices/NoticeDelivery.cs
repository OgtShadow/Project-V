using Microsoft.AspNetCore.SignalR;
using ProjectV.Contracts;
using ProjectV.ModuleHost;

namespace ProjectV.Core.Notices;

/// <summary>Takes notices from the modules of the core and tells the open windows at once.</summary>
public sealed class NoticeDelivery(ModuleRegistry modules, NoticeStore store, IHubContext<ClientHub> clients) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        Task.WhenAll(modules.Modules.Select(module => DeliverAsync(module, stoppingToken)));

    private async Task DeliverAsync(ModuleProcess module, CancellationToken cancellationToken)
    {
        await foreach (var notice in module.Notices.ReadAllAsync(cancellationToken))
            await clients.Clients.All.SendAsync(ClientProtocol.Notice, store.Add(module.Manifest.Name, notice), cancellationToken);
    }
}

/// <summary>Clients only listen here. The token is checked before a connection gets here.</summary>
public sealed class ClientHub : Hub;
