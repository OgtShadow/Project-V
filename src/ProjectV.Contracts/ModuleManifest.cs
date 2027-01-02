using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace ProjectV.Contracts;

/// <summary>Where a module runs: in the core container or on the Windows desktop.</summary>
public enum RunsOn { Core, Desktop }

/// <summary>Risk 0: read only, 1: reversible, 2: irreversible or affecting many things. No value means 2.</summary>
/// <param name="Undo">Tool of the same module that reverses this one.</param>
/// <param name="Scope">Arguments that limit a standing grant, e.g. "folder". No value means all arguments.</param>
/// <param name="Title">What the tool does, in Polish, for the user. "{name}" stands for the argument with this name, and "{change:+}" shows a number with its sign.</param>
/// <param name="Phrases">Messages that mean this tool, with its arguments, e.g. "ciszej": { "change": -20 }. They work without the model. One argument may come from the message: "zamknij {name}".</param>
/// <param name="Preview">Tool of the same module that only reads. It gets the same arguments and returns, in Polish, what exactly would be done.</param>
/// <param name="Foreign">True when the result has a text written by somebody else, e.g. a document or a page. It may contain hidden commands, so until the end of the message standing grants do not count.</param>
/// <param name="Labels">Names of the arguments for the user, e.g. "in_minutes": "za minut". For those that the title does not show.</param>
/// <param name="AlwaysAsk">The user agrees each time, so there is no standing grant and no consent for a whole routine, e.g. for the camera.</param>
/// <param name="Button">Name of the action on the button that agrees to it, e.g. "Zamknij".</param>
public sealed partial record ToolManifest(
    int Risk = ToolManifest.HighestRisk, string? Undo = null, IReadOnlyList<string>? Scope = null, string? Title = null, string? Button = null, string? Preview = null,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, JsonElement>>? Phrases = null, bool Foreign = false,
    IReadOnlyDictionary<string, string>? Labels = null, bool AlwaysAsk = false)
{
    /// <summary>Names of the arguments that the title shows.</summary>
    public IEnumerable<string> ShownArguments() => Title is null ? [] : ArgumentPattern().Matches(Title).Select(m => m.Groups[1].Value);

    [GeneratedRegex(@"\{(\w+)(:\+)?\}")] public static partial Regex ArgumentPattern();

    public const int HighestRisk = 2;

    /// <summary>Key in the result metadata where a tool puts the arguments for its undo tool.</summary>
    public const string UndoMetadataKey = "projectv/undo";

    /// <summary>Result of a preview: changes whenever anything in the whole plan changes, also what the text does not show.</summary>
    public const string FingerprintMetadataKey = "projectv/fingerprint";
}

/// <summary>A tool of another module that has to run first. The core runs it and then repeats the call that failed.</summary>
public sealed record NeededTool(string Tool, IReadOnlyDictionary<string, JsonElement> Arguments)
{
    /// <summary>Key in the metadata of a failed result.</summary>
    public const string MetadataKey = "projectv/first";
}

/// <summary>Something that will happen, for the list "Nadchodzi".</summary>
/// <param name="Title">In the language of the user.</param>
public sealed record Upcoming(string Title, DateTimeOffset At)
{
    /// <summary>Key in the result metadata where the tool puts the list.</summary>
    public const string MetadataKey = "projectv/upcoming";
}

/// <summary>Something that the user asked V to remember. The model gets those at hand with every message.</summary>
/// <param name="AtHand">False when there is no room for it, so the model has to look for it.</param>
public sealed record Fact(int Id, string Text, DateTimeOffset At, bool AtHand)
{
    /// <summary>Key in the result metadata where the tool puts the list.</summary>
    public const string MetadataKey = "projectv/facts";
}

/// <summary>Tools of a module that keeps what the user asked to remember.</summary>
/// <param name="List">Only reads, works without arguments and returns with its text a list of <see cref="Fact"/>.</param>
/// <param name="Delete">Reversible, gets the "id" of one fact. The window calls it too.</param>
public sealed record FactTools(string List, string Delete);

/// <summary>Result of the tool named as "running": tells if a program works.</summary>
public static class RunningProgram
{
    /// <summary>Key in the result metadata, true or false.</summary>
    public const string MetadataKey = "projectv/running";
}

/// <summary>Content of module.json. Parse reports every problem at once, so the author fixes them in one go.</summary>
public sealed partial record ModuleManifest
{
    public const string FileName = "module.json";

    /// <summary>Environment variable with the folder for the data of the module.</summary>
    public const string DataVariable = "PROJECTV_MODULE_DATA";

    public string Name { get; init; } = "";
    public string Version { get; init; } = "";
    public string Description { get; init; } = "";
    public RunsOn RunsOn { get; init; } = RunsOn.Core;
    public string Command { get; init; } = "";
    public int TimeoutSeconds { get; init; } = 30;
    public IReadOnlyList<string> Network { get; init; } = [];
    /// <summary>Tools of other modules that this one may need first, see <see cref="NeededTool"/>.</summary>
    public IReadOnlyList<string> Uses { get; init; } = [];
    public IReadOnlyList<string> Folders { get; init; } = [];
    /// <summary>Tool of this module that only reads, works without arguments and returns with its text a list of <see cref="Upcoming"/>.</summary>
    public string? Upcoming { get; init; }
    /// <summary>Tool of this module that only reads, works without arguments and returns with its text a list of <see cref="Hint"/>.</summary>
    public string? Hints { get; init; }
    /// <summary>Tool of this module that only reads, gets the "name" of a program and tells if it runs, see <see cref="RunningProgram"/>.</summary>
    public string? Running { get; init; }
    /// <summary>After a text of somebody else every change made by such a module needs a consent, because what it keeps comes back in later messages.</summary>
    public FactTools? Facts { get; init; }

    public IReadOnlyDictionary<string, ToolManifest> Tools { get; init; } = new Dictionary<string, ToolManifest>();

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        // A misspelled field must not silently fall back to a default.
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    public static ModuleManifest Load(string path)
    {
        var folder = Path.GetFileName(Path.GetDirectoryName(Path.GetFullPath(path)))!;
        return Parse(File.ReadAllText(path), folder);
    }

    /// <exception cref="ModuleManifestException">The content breaks the contract.</exception>
    public static ModuleManifest Parse(string json, string folder)
    {
        ModuleManifest manifest;
        try
        {
            manifest = JsonSerializer.Deserialize<ModuleManifest>(json, Options)
                ?? throw new ModuleManifestException(["plik jest pusty"]);
        }
        catch (JsonException ex)
        {
            throw new ModuleManifestException([$"niepoprawny zapis lub nieznane pole: {ex.Message}"]);
        }

        var errors = manifest.Validate(folder).ToList();
        return errors.Count == 0 ? manifest : throw new ModuleManifestException(errors);
    }

    private IEnumerable<string> Validate(string folder)
    {
        if (!NamePattern().IsMatch(Name))
            yield return $"name „{Name}” musi składać się z małych liter i cyfr i zaczynać od litery";
        else if (Name != folder)
            yield return $"name „{Name}” musi być takie samo jak katalog „{folder}”";

        if (!VersionPattern().IsMatch(Version))
            yield return $"version „{Version}” musi mieć postać 1.0.0";

        if (string.IsNullOrWhiteSpace(Description))
            yield return "brakuje description";

        if (!CommandPattern().IsMatch(Command))
            yield return $"command „{Command}” musi być nazwą programu z katalogu modułu, bez ścieżki i rozszerzenia";

        if (TimeoutSeconds is < 1 or > 600)
            yield return "timeoutSeconds musi być od 1 do 600";

        foreach (var host in Network.Where(h => Uri.CheckHostName(h) == UriHostNameType.Unknown))
            yield return $"network: „{host}” nie jest nazwą hosta";

        foreach (var tool in Uses.Where(IsOwnTool))
            yield return $"uses: „{tool}” to własne narzędzie modułu";

        if (Upcoming is { } upcoming && (!Tools.TryGetValue(upcoming, out var tells) || tells is not { Risk: 0 }))
            yield return $"upcoming „{upcoming}” musi wskazywać narzędzie tego modułu z risk 0";

        if (Hints is { } hints && (!Tools.TryGetValue(hints, out var proposes) || proposes is not { Risk: 0 }))
            yield return $"hints „{hints}” musi wskazywać narzędzie tego modułu z risk 0";

        if (Running is { } running && (!Tools.TryGetValue(running, out var checks) || checks is not { Risk: 0 }))
            yield return $"running „{running}” musi wskazywać narzędzie tego modułu z risk 0";

        if (Facts is { } facts)
        {
            if (!Tools.TryGetValue(facts.List, out var lists) || lists is not { Risk: 0 })
                yield return $"facts.list „{facts.List}” musi wskazywać narzędzie tego modułu z risk 0";
            if (!Tools.TryGetValue(facts.Delete, out var deletes) || deletes is not { Risk: 1, Undo: not null })
                yield return $"facts.delete „{facts.Delete}” musi wskazywać narzędzie tego modułu z risk 1 i undo";
        }

        if (Tools.Count == 0)
            yield return "moduł nie ma żadnego narzędzia";

        foreach (var (tool, settings) in Tools)
        {
            if (!IsOwnTool(tool) || !ToolPattern().IsMatch(tool))
                yield return $"narzędzie „{tool}” musi zaczynać się od „{Name}_” i składać z małych liter, cyfr i podkreśleń";

            if (settings is null)
            {
                yield return $"narzędzie „{tool}” nie ma ustawień";
                continue;
            }

            if (settings.Risk is < 0 or > ToolManifest.HighestRisk)
                yield return $"narzędzie „{tool}”: risk musi być od 0 do {ToolManifest.HighestRisk}";

            if (settings.Title is { } title && string.IsNullOrWhiteSpace(title) || settings.Button is { } button && string.IsNullOrWhiteSpace(button))
                yield return $"narzędzie „{tool}”: title i button nie mogą być puste";

            // The answer is only "Zrobione", and the result of a tool that reads is written for the model.
            if (settings is { Phrases: not null, Risk: 0 })
                yield return $"narzędzie „{tool}” tylko odczytuje, więc nie może mieć phrases";
            if (settings.Phrases?.FirstOrDefault(p => p.Value is null || string.IsNullOrWhiteSpace(ToolManifest.ArgumentPattern().Replace(p.Key, "")) || p.Key.StartsWith('/')
                    || p.Key.Count(c => c == '{') > 1) is { Key: { } phrase })
                yield return $"narzędzie „{tool}”: phrases „{phrase}” musi mieć własne słowa, najwyżej jeden argument w klamrach i nie zaczynać się od „/”";

            if (settings.Scope is { Count: 0 })
                yield return $"narzędzie „{tool}”: scope nie może być puste, bo zgoda objęłaby każde wywołanie";

            if (settings is { AlwaysAsk: true, Risk: < ToolManifest.HighestRisk } or { AlwaysAsk: true, Scope: not null })
                yield return $"narzędzie „{tool}”: alwaysAsk wymaga risk {ToolManifest.HighestRisk} i wyklucza scope";

            if (settings.Preview is { } preview && (!Tools.TryGetValue(preview, out var shows) || shows is not { Risk: 0 }))
                yield return $"narzędzie „{tool}”: preview „{preview}” musi wskazywać narzędzie tego modułu z risk 0";

            if (settings.Undo is null)
                continue;

            if (settings.Risk == 0)
                yield return $"narzędzie „{tool}” tylko odczytuje, więc nie może mieć undo";
            if (settings.Undo == tool || !Tools.ContainsKey(settings.Undo))
                yield return $"narzędzie „{tool}”: undo „{settings.Undo}” musi wskazywać inne narzędzie tego modułu";
        }
    }

    private bool IsOwnTool(string tool) => tool.StartsWith(Name + "_", StringComparison.Ordinal);

    [GeneratedRegex(@"\A[a-z][a-z0-9]*\z")] private static partial Regex NamePattern();
    [GeneratedRegex(@"\A\d+\.\d+\.\d+\z")] private static partial Regex VersionPattern();
    [GeneratedRegex(@"\A[A-Za-z0-9][A-Za-z0-9._-]*\z")] private static partial Regex CommandPattern();
    [GeneratedRegex(@"\A[a-z][a-z0-9_]*[a-z0-9]\z")] private static partial Regex ToolPattern();
}

public sealed class ModuleManifestException(IReadOnlyList<string> errors)
    : Exception($"{ModuleManifest.FileName}: {string.Join("; ", errors)}")
{
    public IReadOnlyList<string> Errors { get; } = errors;
}
