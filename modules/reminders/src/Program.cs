using Microsoft.Extensions.DependencyInjection;
using ProjectV.Modules.Reminders;
using ProjectV.ModuleSdk;

await ModuleApp.RunAsync(args, services => services
    .AddSingleton(TimeProvider.System)
    .AddSingleton<ReminderStore>()
    .AddHostedService<ReminderClock>());
