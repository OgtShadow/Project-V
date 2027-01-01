using ProjectV.Contracts;
using ProjectV.Core;
using ProjectV.Core.Chat;
using ProjectV.ModuleHost;

Console.OutputEncoding = System.Text.Encoding.UTF8;

if (args is ["chat"])
{
    await OldChat.RunAsync();
    return 0;
}

await using var modules = await ModuleStartup.LoadAsync(RunsOn.Core, Console.Out);
try
{
    await using var app = CoreApp.Build(CoreSettings.FromEnvironment(), modules);
    await app.RunAsync();
    return 0;
}
catch (Exception ex) when (ex is InvalidOperationException or IOException)
{
    Console.Error.WriteLine($"Rdzeń nie wystartował: {ex.Message}");
    return 1;
}
