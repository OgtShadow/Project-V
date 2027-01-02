using Microsoft.Extensions.DependencyInjection;
using ProjectV.Modules.System;
using ProjectV.ModuleSdk;

await ModuleApp.RunAsync(args, services => services
    .AddSingleton<IComputer, Computer>()
    .AddSingleton(TimeProvider.System)
    .AddSingleton<PowerClock>()
    .AddHostedService(s => s.GetRequiredService<PowerClock>()));
