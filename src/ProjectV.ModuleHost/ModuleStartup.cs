using ProjectV.Contracts;

namespace ProjectV.ModuleHost;

public static class ModuleStartup
{
    /// <summary>Everything that V keeps on this side: in the container a volume, in Windows the folder of the user's account.</summary>
    public static string DataFolder => Environment.GetEnvironmentVariable("PROJECTV_DATA") is { Length: > 0 } folder
        ? folder
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ProjectV");

    /// <summary>Loads modules from PROJECTV_MODULES, or from the "modules" folder next to the program, and reports the result.</summary>
    public static async Task<ModuleRegistry> LoadAsync(RunsOn host, TextWriter output)
    {
        var root = Environment.GetEnvironmentVariable("PROJECTV_MODULES") ?? Path.Combine(AppContext.BaseDirectory, "modules");
        var registry = await ModuleRegistry.LoadAsync(root, host, Path.Combine(DataFolder, "modules"));

        foreach (var module in registry.Modules)
            output.WriteLine($"Moduł {module.Manifest.Name} {module.Manifest.Version}: {string.Join(", ", module.Tools.Select(t => t.Name))}");
        foreach (var failure in registry.Failures)
            output.WriteLine($"Pominięto moduł {failure.Module}: {failure.Reason}");

        return registry;
    }
}
