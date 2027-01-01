using Microsoft.Extensions.DependencyInjection;
using ProjectV.Modules.Apps;
using ProjectV.ModuleSdk;

await ModuleApp.RunAsync(args, services => services
    .AddSingleton<IDesktop, WindowsDesktop>()
    .AddSingleton<AppList>());
