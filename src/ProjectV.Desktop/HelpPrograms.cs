using System.Diagnostics;

namespace ProjectV.Desktop;

/// <summary>Programs that V needs. They are started by a button that the user presses when one of them does not answer, or together with V after the user has signed in.</summary>
internal static class HelpPrograms
{
    private static readonly Dictionary<string, string> Paths = new()
    {
        ["noModel"] = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Ollama", "ollama app.exe"),
        ["noCore"] = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Docker", "Docker", "Docker Desktop.exe"),
    };

    /// <summary>Problems that a program installed in its usual place can solve.</summary>
    public static IEnumerable<string> Known => Paths.Where(p => File.Exists(p.Value)).Select(p => p.Key);

    /// <summary>It needs a few minutes after the start of the computer before the core answers.</summary>
    public static bool DockerStarting => Processes("Docker Desktop").Any(started => DateTime.Now - started < TimeSpan.FromMinutes(5));

    /// <summary>For the start together with Windows. Programs that have their own start do not get a second one, and their settings stay as they are.</summary>
    public static async Task StartMissingAsync()
    {
        await Task.Delay(TimeSpan.FromSeconds(20));
        if (Known.Contains("noCore") && !Processes("Docker Desktop").Any())
            Start("noCore");
        if (Known.Contains("noModel") && !Processes("ollama app").Concat(Processes("ollama")).Any())
            Start("noModel");
    }

    /// <returns>When each of them was started.</returns>
    private static List<DateTime> Processes(string name)
    {
        var times = new List<DateTime>();
        foreach (var process in Process.GetProcessesByName(name))
        {
            using (process)
            {
                try
                {
                    times.Add(process.StartTime);
                }
                catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
                {
                    times.Add(DateTime.MinValue); // it runs as another user or has just ended
                }
            }
        }

        return times;
    }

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
