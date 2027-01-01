using Microsoft.Extensions.DependencyInjection;
using ProjectV.Modules.Media;
using ProjectV.ModuleSdk;

await ModuleApp.RunAsync(args, services => services.AddSingleton<IPlayer, Spotify>());
