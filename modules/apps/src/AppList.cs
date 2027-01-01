namespace ProjectV.Modules.Apps;

/// <summary>Reading the Start menu takes a second or more, so the list is kept. It is read again when nothing matches.</summary>
public sealed class AppList(IDesktop desktop)
{
    private static readonly string[] Uninstallers = ["uninstall", "odinstaluj"];

    private IReadOnlyList<InstalledApp>? _apps;

    public async Task<IReadOnlyList<InstalledApp>> FindAsync(string query, CancellationToken cancellationToken)
    {
        if (_apps is { } known && AppMatcher.Find(known, query) is { Count: > 0 } found)
            return found;

        _apps = [.. (await desktop.GetAppsAsync(cancellationToken))
            .Where(a => !Uninstallers.Any(u => a.Name.Contains(u, StringComparison.OrdinalIgnoreCase)))
            .DistinctBy(a => a.Id)];
        return AppMatcher.Find(_apps, query);
    }
}
