using Microsoft.Extensions.DependencyInjection;
using ProjectV.Modules.Discord;
using ProjectV.ModuleSdk;

await ModuleApp.RunAsync(args, services => services
    .AddSingleton(s => new DiscordAccount(s.GetRequiredService<ModuleData>(), new HttpClient { Timeout = TimeSpan.FromSeconds(20) }))
    .AddSingleton<IWindows, DesktopWindows>()
    .AddSingleton<DiscordClient>());
