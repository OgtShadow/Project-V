namespace ProjectV.ModuleSdk;

/// <summary>A folder that belongs only to this module and survives restarts and updates.</summary>
public sealed class ModuleData(string folder)
{
    public string Folder => Directory.CreateDirectory(folder).FullName;

    /// <summary>Replaces the whole file at once, so that a power failure never leaves half of it.</summary>
    public void Write(string file, string content)
    {
        var target = Path.Combine(Folder, file);
        var draft = target + ".new";
        using (var stream = File.Create(draft))
        {
            stream.Write(System.Text.Encoding.UTF8.GetBytes(content));
            stream.Flush(flushToDisk: true);
        }

        File.Move(draft, target, overwrite: true);
    }

    /// <returns>Null when nothing was written yet.</returns>
    public string? Read(string file)
    {
        var source = Path.Combine(Folder, file);
        return File.Exists(source) ? File.ReadAllText(source) : null;
    }
}
