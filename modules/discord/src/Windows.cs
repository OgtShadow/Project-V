using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ProjectV.Modules.Discord;

/// <param name="Program">Name of the process, e.g. factorio.</param>
public sealed record OpenWindow(int Process, string Program, string Title)
{
    /// <summary>
    /// What the user may call it. A program usually writes its name at the end of the title, after a dash.
    /// The rest of the title does not count, because a page about a game is not the game.
    /// </summary>
    public IEnumerable<string> Names => [Program, Title.Split([" - ", " – ", " — "], StringSplitOptions.None)[^1]];
}

public interface IWindows
{
    /// <summary>Windows that the user can see, also minimized ones.</summary>
    IReadOnlyList<OpenWindow> Open();
}

/// <summary>Only names and titles are read, because games guard themselves against anything that looks inside.</summary>
public sealed class DesktopWindows : IWindows
{
    public IReadOnlyList<OpenWindow> Open()
    {
        var found = new List<OpenWindow>();
        if (!OperatingSystem.IsWindows())
            return found;
        EnumWindows((window, _) =>
        {
            var title = new char[256];
            var length = GetWindowText(window, title, title.Length);
            // Cloaked windows are kept by the system in the background and the user does not see them.
            if (!IsWindowVisible(window) || length == 0 || DwmGetWindowAttribute(window, 14, out var cloaked, sizeof(int)) == 0 && cloaked != 0)
                return true;
            GetWindowThreadProcessId(window, out var id);
            try
            {
                using var process = Process.GetProcessById(id);
                found.Add(new(id, process.ProcessName, new string(title, 0, length)));
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                // It has just been closed.
            }
            return true;
        }, 0);
        return found;
    }

    private delegate bool WindowCallback(nint window, nint parameter);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(WindowCallback callback, nint parameter);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint window);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetWindowTextW")]
    private static extern int GetWindowText(nint window, [Out] char[] text, int length);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out int processId);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(nint window, int attribute, out int value, int size);
}
