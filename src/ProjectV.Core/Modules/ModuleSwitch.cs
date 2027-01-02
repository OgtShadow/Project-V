using System.Text.Json;
using ProjectV.Core.Storage;

namespace ProjectV.Core.Modules;

/// <summary>Modules that the user has switched off. They still run, e.g. a set reminder comes, but V does nothing with them.</summary>
public sealed class ModuleSwitch(Database database)
{
    private const string Name = "modules_off";
    private readonly Lock _lock = new();
    private volatile HashSet<string> _off = JsonSerializer.Deserialize<HashSet<string>>(database.Setting(Name) ?? "[]")!;

    public bool IsOn(string module) => !_off.Contains(module);

    public void Set(string module, bool on)
    {
        lock (_lock)
        {
            var off = _off.ToHashSet();
            if (on ? off.Remove(module) : off.Add(module))
            {
                database.SetSetting(Name, JsonSerializer.Serialize(off));
                _off = off;
            }
        }
    }
}
