using System.Diagnostics;

namespace ProjectV.Desktop;

/// <summary>Programs that V needs. They are started only by a button that the user presses when one of them does not answer.</summary>
internal static class HelpPrograms
{
    private static readonly Dictionary<string, string> Paths = new()
    {
        ["noModel"] = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Ollama", "ollama app.exe"),
        ["noCore"] = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Docker", "Docker", "Docker Desktop.exe"),
    };

    /// <summary>Problems that a program installed in its usual place can solve.</summary>
    public static IEnumerable<string> Known => Paths.Where(p => File.Exists(p.Value)).Select(p => p.Key);

    public static bool Start(string problem)
    {
        try
        {
            Process.Start(new ProcessStartInfo(Paths[problem]) { UseShellExecute = true })?.Dispose();
            return true;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }
}
