namespace ProjectV.Modules.Apps;

/// <param name="Id">Identifier in the Start menu, also accepted as a name.</param>
/// <param name="Target">Program that a classic shortcut starts. Empty for Store applications.</param>
public sealed record InstalledApp(string Name, string Id, string? Target = null);

public static class AppMatcher
{
    private const StringComparison IgnoreCase = StringComparison.CurrentCultureIgnoreCase;

    /// <summary>The first group that has any match: exact name, part of the name, inflected name, part of the id ("notepad" for "Notatnik").</summary>
    public static IReadOnlyList<InstalledApp> Find(IReadOnlyCollection<InstalledApp> apps, string query)
    {
        query = query.Trim();
        if (query.Length == 0)
            return [];

        var words = Words(query);
        Func<InstalledApp, bool>[] groups =
        [
            app => app.Name.Equals(query, IgnoreCase) || app.Id.Equals(query, StringComparison.OrdinalIgnoreCase),
            app => app.Name.Contains(query, IgnoreCase),
            app => words.Length > 0 && words.All(word => Words(app.Name).Any(name => IsInflected(word, name))),
            app => app.Id.Contains(query, StringComparison.OrdinalIgnoreCase),
        ];
        return groups.Select(group => apps.Where(group).OrderBy(a => a.Name.Length).ToList()).FirstOrDefault(found => found.Count > 0) ?? [];
    }

    private static readonly HashSet<string> Endings =
        ["", "a", "u", "y", "i", "e", "o", "ę", "ą", "em", "ie", "iem", "om", "ów", "owi", "ach", "ami", "aj", "aja", "aju", "ajem"];

    /// <summary>"discorda" is Discord and "spotifaja" is Spotify, but "worda" is not WordPad and "notepad" is not Notes.</summary>
    private static bool IsInflected(string word, string name)
    {
        var common = word.Zip(name).TakeWhile(p => p.First == p.Second).Count();
        return common >= 4 && common >= name.Length - 1 && Endings.Contains(word[common..].TrimStart('\'', '’'));
    }

    private static string[] Words(string text) =>
        text.ToLowerInvariant().Split([' ', '-', '.', ','], StringSplitOptions.RemoveEmptyEntries);
}
