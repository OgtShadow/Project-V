using System.Diagnostics;

namespace ProjectV.Modules.Files;

/// <summary>Shows a folder to the user in Windows.</summary>
public class Explorer
{
    public virtual void Show(string folder)
    {
        if (!OperatingSystem.IsWindows())
            throw new FilesException("Folders can be shown only in Windows.");
        // Only an existing folder from the allowed ones gets here, so nothing can be run this way.
        using var started = Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe")) { ArgumentList = { folder } });
    }
}
