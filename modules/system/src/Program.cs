using Microsoft.Extensions.DependencyInjection;
using ProjectV.Modules.System;
using ProjectV.ModuleSdk;

await ModuleApp.RunAsync(args, services => services.AddSingleton<IComputer, Computer>());
