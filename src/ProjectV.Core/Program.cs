using ProjectV.Contracts;
using ProjectV.Core;
using ProjectV.Core.Routines;
using ProjectV.Core.Storage;
using ProjectV.ModuleHost;

Console.OutputEncoding = System.Text.Encoding.UTF8;

// Before the modules start, because they read their files at once.
Backup.Apply(ModuleStartup.DataFolder);
await using var modules = await ModuleStartup.LoadAsync(RunsOn.Core, Console.Out);
try
{
    await using var app = CoreApp.Build(CoreSettings.FromEnvironment(), modules);
    app.Services.GetRequiredService<RoutineStore>().AddStarter();
    await app.RunAsync();
    return 0;
}
catch (Exception ex) when (ex is InvalidOperationException or IOException)
{
    Console.Error.WriteLine($"Rdzeń nie wystartował: {ex.Message}");
    return 1;
}
