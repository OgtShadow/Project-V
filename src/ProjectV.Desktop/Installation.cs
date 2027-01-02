using Microsoft.Win32;
using ProjectV.Client;

namespace ProjectV.Desktop;

/// <summary>V put in its own folder by scripts/install.ps1. Started from the code it has none of this, and scripts/dev.ps1 runs the node.</summary>
internal static class Installation
{
    public const string StartupArgument = "--startup";

    private const string Name = "ProjectV";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    private static readonly string Node = Path.Combine(AppContext.BaseDirectory, "node", "ProjectV.Node.exe");
    private static readonly string TokenFile = Path.Combine(AppContext.BaseDirectory, "token");

    /// <summary>The same variable as in the node, so that a trial does not touch the data of the installed V.</summary>
    public static string DataFolder => Environment.GetEnvironmentVariable("PROJECTV_DATA") is { Length: > 0 } folder ? folder
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ProjectV");

    public static bool Exists => File.Exists(Node);

    public static string? Token => File.Exists(TokenFile) ? File.ReadAllText(TokenFile).Trim() : null;

    public static NodeProcess CreateNode(Uri core, string token) => new(Node, ["--background"], new Dictionary<string, string>
    {
        ["PROJECTV_TOKEN"] = token,
        ["PROJECTV_CORE_URL"] = core.ToString(),
        ["PROJECTV_MODULES"] = Path.Combine(AppContext.BaseDirectory, "modules"),
    }, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ProjectV", "node.log"));

    /// <summary>The same switch as in the Task Manager, which writes its "off" in another place: an odd first byte.</summary>
    public static bool StartsWithWindows
    {
        get
        {
            using var run = Registry.CurrentUser.OpenSubKey(RunKey);
            using var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey);
            return run?.GetValue(Name) is string && !(approved?.GetValue(Name) is byte[] { Length: > 0 } state && state[0] % 2 == 1);
        }
        set
        {
            using var run = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value)
                run.SetValue(Name, $"\"{Environment.ProcessPath}\" {StartupArgument}");
            else
                run.DeleteValue(Name, throwOnMissingValue: false);
            using var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey, writable: true);
            approved?.DeleteValue(Name, throwOnMissingValue: false);
        }
    }
}
