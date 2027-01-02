using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ProjectV.ModuleSdk;

namespace ProjectV.Modules.Apps;

[McpServerToolType]
public sealed class AppTools(AppList apps, IDesktop desktop)
{
    private const int MaxResults = 20;
    private static readonly TimeSpan OpenLimit = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan CloseLimit = TimeSpan.FromSeconds(5);

    [McpServerTool(Name = "apps_find"), Description("Lists installed applications whose name contains the text. Does not open anything.")]
    public async Task<CallToolResult> Find([Description("Part of the application name")] string query, CancellationToken cancellationToken)
    {
        try
        {
            var found = await apps.FindAsync(query, cancellationToken);
            return ToolResult.Success(found.Count == 0 ? "Nothing found." : Names(found));
        }
        catch (DesktopException ex)
        {
            return ToolResult.Error(ex.Message);
        }
    }

    [McpServerTool(Name = "apps_running"), Description("Tells if an application runs now, also without a window. Does not open anything.")]
    public async Task<CallToolResult> Running([Description("Application name, e.g. spotify")] string name, CancellationToken cancellationToken)
    {
        try
        {
            var (app, problem) = await PickAsync(name, cancellationToken);
            if (app is null)
                return problem!;
            var running = desktop.IsRunning(app);
            return ToolResult.WithRunning($"{app.Name} {(running ? "is running" : "is not running")}.", running);
        }
        catch (DesktopException ex)
        {
            return ToolResult.Error(ex.Message);
        }
    }

    [McpServerTool(Name = "apps_open"), Description("Opens an installed application on the user's computer.")]
    public async Task<CallToolResult> Open([Description("Application name, e.g. spotify")] string name, CancellationToken cancellationToken)
    {
        try
        {
            var (app, problem) = await PickAsync(name, cancellationToken);
            if (app is null)
                return problem!;

            // Launching again could open a second window, or open the program once more after it was closed.
            if (desktop.IsOpen(app))
            {
                desktop.Show(app);
                return ToolResult.Success($"{app.Name} is already open.");
            }

            desktop.Launch(app);
            var visible = await WaitAsync(() => desktop.IsOpen(app), OpenLimit, cancellationToken);
            return ToolResult.Undoable(
                visible ? $"Opened {app.Name}." : $"Started {app.Name}. Its window has not appeared yet.", new { name = app.Id });
        }
        catch (DesktopException ex)
        {
            return ToolResult.Error(ex.Message);
        }
    }

    [McpServerTool(Name = "apps_close"), Description("Closes the windows of an application, like clicking the X. Unsaved work may be lost.")]
    public async Task<CallToolResult> Close([Description("Application name, e.g. spotify")] string name, CancellationToken cancellationToken)
    {
        try
        {
            var (app, problem) = await PickAsync(name, cancellationToken);
            if (app is null)
                return problem!;
            if (!desktop.IsOpen(app))
                return ToolResult.Error($"{app.Name} is not open.");

            desktop.RequestClose(app);
            return await WaitAsync(() => !desktop.IsOpen(app), CloseLimit, cancellationToken)
                ? ToolResult.Success($"Closed {app.Name}.")
                : ToolResult.Error($"{app.Name} is still open. It may be asking the user about unsaved work.");
        }
        catch (DesktopException ex)
        {
            return ToolResult.Error(ex.Message);
        }
    }

    private async Task<(InstalledApp? App, CallToolResult? Problem)> PickAsync(string name, CancellationToken cancellationToken)
    {
        var found = await apps.FindAsync(name, cancellationToken);
        return found.Count switch
        {
            0 => (null, ToolResult.Error($"No installed application matches '{name}'.")),
            1 => (found[0], null),
            _ => (null, ToolResult.Error($"Several applications match '{name}': {Names(found)}. Ask the user which one.")),
        };
    }

    private static string Names(IReadOnlyList<InstalledApp> found) => string.Join(", ", found.Take(MaxResults).Select(a => a.Name));

    private static async Task<bool> WaitAsync(Func<bool> condition, TimeSpan limit, CancellationToken cancellationToken)
    {
        var end = DateTime.UtcNow + limit;
        while (!condition())
        {
            if (DateTime.UtcNow > end)
                return false;
            await Task.Delay(100, cancellationToken);
        }

        return true;
    }
}
