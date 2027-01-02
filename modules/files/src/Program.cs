using Microsoft.Extensions.DependencyInjection;
using ProjectV.Modules.Files;
using ProjectV.ModuleSdk;

await ModuleApp.RunAsync(args, services => services
    .AddSingleton(s => Folders.OfUser(s.GetRequiredService<ModuleData>()))
    .AddSingleton<Explorer>()
    .AddSingleton<PlanStore>()
    .AddSingleton<Mover>());
