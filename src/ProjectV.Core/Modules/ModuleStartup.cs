using ProjectV.Contracts;
using ProjectV.ModuleHost;

namespace ProjectV.Core.Modules;

public static class ModuleStartup
{
    /// <summary>Loads modules from PROJECTV_MODULES, or from the "modules" folder next to the program, and reports the result.</summary>
    public static async Task<ModuleRegistry> LoadAsync(TextWriter output)
    {
        var root = Environment.GetEnvironmentVariable("PROJECTV_MODULES") ?? Path.Combine(AppContext.BaseDirectory, "modules");
        var registry = await ModuleRegistry.LoadAsync(root, RunsOn.Core);

        foreach (var module in registry.Modules)
            output.WriteLine($"Moduł {module.Manifest.Name} {module.Manifest.Version}: {string.Join(", ", module.Tools.Select(t => t.Name))}");
        foreach (var failure in registry.Failures)
            output.WriteLine($"Pominięto moduł {failure.Module}: {failure.Reason}");

        return registry;
    }
}
