using Microsoft.Extensions.DependencyInjection;
using ProjectV.Modules.Memory;
using ProjectV.ModuleSdk;

await ModuleApp.RunAsync(args, services => services
    .AddSingleton(TimeProvider.System)
    .AddSingleton<NoteStore>());
