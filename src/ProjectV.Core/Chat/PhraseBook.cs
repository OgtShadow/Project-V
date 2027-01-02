using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using ProjectV.Contracts;
using ProjectV.Core.Modules;
using ProjectV.Core.Storage;

namespace ProjectV.Core.Chat;

/// <summary>Finds the tool for a message that is, word for word, one of the phrases from module.json. It needs no model.</summary>
public sealed partial class PhraseBook(IToolCatalog tools)
{
    public sealed record Match(string Tool, IReadOnlyDictionary<string, object?> Arguments);

    /// <param name="guess">Also phrases with a free text, e.g. "otwórz {name}". The model understands them better, so they are only for the time without it.</param>
    /// <returns>Null when nothing fits or several tools do.</returns>
    public Match? Find(string message, bool guess)
    {
        var said = Simplify(message);
        var matches = new List<(Match Match, bool Exact)>();
        foreach (var tool in tools.List())
        {
            foreach (var (phrase, arguments) in tools.Find(tool.Name)?.Phrases ?? new Dictionary<string, IReadOnlyDictionary<string, JsonElement>>())
            {
                if (Read(phrase, said, tool.InputSchema, guess) is { } read)
                    matches.Add((new(tool.Name, arguments.Select(a => KeyValuePair.Create(a.Key, (object?)a.Value)).Concat(read).ToDictionary()), !phrase.Contains('{')));
            }
        }

        // "włącz muzykę" is closer than "włącz {name}".
        if (matches.Any(m => m.Exact))
            matches.RemoveAll(m => !m.Exact);
        return matches is [var (match, _)] ? match : null;
    }

    /// <returns>The argument from the message, if the phrase has one. Null when the phrase does not fit.</returns>
    private static IReadOnlyList<KeyValuePair<string, object?>>? Read(string phrase, string said, JsonElement schema, bool guess)
    {
        if (ToolManifest.ArgumentPattern().Match(phrase) is not { Success: true } place)
            return Database.Fold(phrase) == Database.Fold(said) ? [] : null;

        var number = IsNumber(schema.GetProperty("properties").GetProperty(place.Groups[1].Value));
        if (!number && !guess)
            return null;
        var (before, after) = (Database.Fold(phrase[..place.Index]), Database.Fold(phrase[(place.Index + place.Length)..]));
        var folded = Database.Fold(said);
        if (folded.Length <= before.Length + after.Length || !folded.StartsWith(before, StringComparison.Ordinal) || !folded.EndsWith(after, StringComparison.Ordinal))
            return null;

        // Folding keeps the length of every text that a keyboard can write.
        var value = (folded.Length == said.Length ? said : folded)[before.Length..^after.Length].Trim();
        if (number)
            return int.TryParse(value.TrimEnd('%', ' '), NumberStyles.None, CultureInfo.InvariantCulture, out var count) ? [new(place.Groups[1].Value, count)] : null;
        // "otwórz Spotify i puść muzykę" is more than one thing.
        return value.Length == 0 || value.Split(' ').Length > 3 || SeveralThings().IsMatch(Database.Fold(value)) ? null : [new(place.Groups[1].Value, value)];
    }

    /// <summary>An optional argument has the type ["integer", "null"].</summary>
    private static bool IsNumber(JsonElement argument) => argument.TryGetProperty("type", out var type) &&
        (type.ValueKind == JsonValueKind.Array ? type.EnumerateArray().Any(t => t.GetString() == "integer") : type.GetString() == "integer");

    /// <summary>The same for messages that differ only in big letters, Polish marks, polite words and the full stop.</summary>
    public static string Key(string message) => Database.Fold(Simplify(message));

    private static string Simplify(string message) =>
        Polite().Replace(string.Join(' ', message.Normalize().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).TrimEnd('.', '!', ' '), "");

    [GeneratedRegex(@"^(proszę |hej v,? |v, ?)|,? proszę$", RegexOptions.IgnoreCase)] private static partial Regex Polite();
    [GeneratedRegex(@"[,;]|(^| )(i|a|oraz|potem|albo|lub)( |$)")] private static partial Regex SeveralThings();
}
