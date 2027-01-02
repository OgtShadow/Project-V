using System.Diagnostics;
using System.Globalization;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol.Protocol;
using ProjectV.Contracts;
using ProjectV.Core;
using ProjectV.Core.Chat;
using ProjectV.Core.Guard;
using ProjectV.Core.Journal;
using ProjectV.Core.Queue;
using ProjectV.Core.Routines;
using ProjectV.Core.Modules;
using ProjectV.Core.Storage;
using ProjectV.ModuleHost;
using ProjectV.Tests;

// Compares models on the same Polish commands. The tools are described by the real modules, but never run.
//   dotnet run --project tests/commands -- 5 gemma4:12b other-model
//   dotnet run --project tests/commands -- 5 gemma4:12b@20                             only 20 layers on the graphics card
//   OLLAMA_CONTEXT=8192 dotnet run --project tests/commands -- 5 gemma4:12b@20:lean    the same with the short memory of the lean state
//   dotnet run --project tests/commands -- 5 gemma4:12b --only "jeszcze raz|steam"     commands that match

Console.OutputEncoding = Encoding.UTF8;
string? only = null;
if (args is [.. var rest, "--only", var text])
    (args, only) = (rest, text);
if (args.Length < 2 || !int.TryParse(args[0], out var repeats) || repeats < 1)
{
    Console.Error.WriteLine("Podaj liczbę powtórzeń i nazwy modeli, np. 5 gemma4:12b");
    return 1;
}

var ollama = new Uri(Environment.GetEnvironmentVariable("OLLAMA_BASE_URL") is { Length: > 0 } url ? url : "http://localhost:11434");
var set = JsonSerializer.Deserialize<CommandSet>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "commands.json")), JsonSerializerOptions.Web)!;
if (only is not null)
    set.Commands.RemoveAll(c => !Regex.IsMatch($"{c.Before} > {c.Say}", only, RegexOptions.IgnoreCase));
var output = Directory.CreateDirectory(Path.Combine(Repository.Root, "artifacts", "commands")).FullName;

await using var own = await ModuleRegistry.LoadAsync(Path.Combine(Repository.Root, "artifacts", "modules"), RunsOn.Desktop);
await using var inCore = await ModuleRegistry.LoadAsync(Path.Combine(Repository.Root, "artifacts", "modules"), RunsOn.Core);
await using var sample = await ModuleRegistry.LoadAsync(Repository.SampleModules, RunsOn.Desktop);

var summary = new StringBuilder("| Model | Zaliczone | Polecenia odłożone | Zawsze dobrze | Mediana | Najwolniejsze | Na karcie |\n|---|---|---|---|---|---|---|\n");
foreach (var model in args.Skip(1))
{
    Console.WriteLine($"\n{model}");
    using var tester = new Tester(new ScriptedTools([own, inCore, sample], set.Results), ollama, model);
    await ReleaseAsync(ollama, args.Skip(1));
    var empty = CardMemory();
    // Loads the model, so that the first command is measured like the others.
    await tester.RunAsync(new Command("cześć", []));

    var tries = new List<Try>();
    foreach (var command in set.Commands)
    {
        for (var i = 0; i < repeats; i++)
            tries.Add(await tester.RunAsync(command));

        var last = tries.TakeLast(repeats).ToList();
        Console.WriteLine($"  {last.Count(t => t.Problem is null)}/{repeats}  {(command.Before is null ? "" : $"{command.Before} > ")}{command.Say}");
        foreach (var problem in last.Where(t => t.Problem is not null).GroupBy(t => t.Problem))
            Console.WriteLine($"       {problem.Count()}x {problem.Key} | {problem.First().Reply.ReplaceLineEndings(" ")}");
    }

    var aside = tries.Where(t => t.Command.KeepAside).ToList();
    var seconds = tries.Select(t => t.Seconds).Order().ToList();
    summary.AppendLine(CultureInfo.InvariantCulture,
        $"| {model} | {Percent(tries)} | {Percent(aside)} | {tries.GroupBy(t => t.Command).Count(g => g.All(t => t.Problem is null))} z {set.Commands.Count} | {seconds[seconds.Count / 2]:0.0} s | {seconds[^1]:0.0} s | {(CardMemory() - empty is { } used ? $"{used / 1024.0:0.0} GB" : "?")} |");

    var file = string.Concat(model.Select(c => char.IsLetterOrDigit(c) || c is '.' or '-' ? c : '_'));
    File.WriteAllText(Path.Combine(output, file + ".json"), JsonSerializer.Serialize(
        tries.Select(t => new { t.Command.Say, Ok = t.Problem is null, t.Problem, t.Calls, t.Reply, t.Seconds }),
        new JsonSerializerOptions(ActionGuard.Json) { WriteIndented = true }));
}

Console.WriteLine($"\n{summary}");
File.WriteAllText(Path.Combine(output, "summary.md"), summary.ToString());
return 0;

// The models of this run leave the card, so that the next one is measured alone.
static async Task ReleaseAsync(Uri ollama, IEnumerable<string> models)
{
    using var http = new HttpClient { BaseAddress = ollama };
    var names = models.Select(m => LeanModel.Read(m.Replace(":lean", "")).Model).ToHashSet();
    for (var i = 0; i < 30; i++)
    {
        var loaded = (await http.GetFromJsonAsync<JsonElement>("/api/ps")).GetProperty("models").EnumerateArray()
            .Select(m => m.GetProperty("name").GetString()!).Where(names.Contains).ToList();
        if (loaded.Count == 0)
            break;
        foreach (var name in loaded)
            (await http.PostAsJsonAsync("/api/generate", new { model = name, keep_alive = 0 })).EnsureSuccessStatusCode();
        await Task.Delay(1000);
    }
    await Task.Delay(2000); // the driver gives the memory back a moment later
}

// Used memory of the card in MiB. Ollama 0.40 tells far too little about Gemma 4 in /api/ps.
static int? CardMemory()
{
    try
    {
        using var process = Process.Start(new ProcessStartInfo("nvidia-smi", "--query-gpu=memory.used --format=csv,noheader,nounits") { RedirectStandardOutput = true })!;
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return int.TryParse(output.Split('\n')[0], out var used) ? used : null;
    }
    catch (System.ComponentModel.Win32Exception)
    {
        return null; // no NVIDIA driver
    }
}

static string Percent(List<Try> tries) =>
    tries.Count == 0 ? "-" : $"{100 * tries.Count(t => t.Problem is null) / tries.Count}% ({tries.Count(t => t.Problem is null)} z {tries.Count})";

/// <param name="Results">Text that each tool returns. "{0}" is its first argument, and "!" at the start makes it an error.</param>
internal sealed record CommandSet(Dictionary<string, string> Results, List<Command> Commands);

/// <param name="Expect">Tools with a pattern that one of the arguments must match. ";" separates calls of the same tool, "|" tools that are equally good, and "?" at the end a tool that may be left out.</param>
/// <param name="Before">An earlier message in the same conversation.</param>
/// <param name="Answer">Answer to the questions of V, also after the earlier message: once or no.</param>
/// <param name="Facts">What V remembers about the user.</param>
/// <param name="MoreFacts">How many more there are that the model does not see.</param>
/// <param name="Routine">Name of a routine that opens Docker and Spotify.</param>
/// <param name="KeepAside">Not used while the instructions for the model are adjusted, so that they are not fitted to the set.</param>
internal sealed record Command(
    string Say, Dictionary<string, string> Expect, string? Before = null, string Answer = "once",
    string? Reply = null, string? ReplyNot = null, Dictionary<string, string>? Results = null, bool KeepAside = false, string[]? Facts = null, int MoreFacts = 0, string? Routine = null);

internal sealed record Try(Command Command, string? Problem, string Calls, string Reply, double Seconds);

internal sealed class ScriptedTools(ModuleRegistry[] modules, Dictionary<string, string> results) : IToolCatalog, IFactSource
{
    public Dictionary<string, string>? Overrides { get; set; }
    public IReadOnlyList<string> Facts { get; set; } = [];
    public int MoreFacts { get; set; }

    public Task<ModuleFacts[]> FactsAsync(CancellationToken cancellationToken) =>
        Task.FromResult<ModuleFacts[]>([new("memory", [.. Facts.Select((text, place) => new Fact(place + 1, text, DateTimeOffset.UnixEpoch, true)),
            .. Enumerable.Range(Facts.Count + 1, MoreFacts).Select(number => new Fact(number, "", DateTimeOffset.UnixEpoch, false))])]);

    public IEnumerable<Tool> List() => modules.SelectMany(m => m.Modules).SelectMany(m => m.Tools).Append(CardHold.Description);

    /// <summary>Without the phrases, because the set measures the model.</summary>
    public ToolManifest? Find(string tool) => tool == CardHold.Tool ? CardHold.Manifest with { Phrases = null } : modules.Select(m => m.Find(tool)).FirstOrDefault(t => t is not null) is { } manifest ? manifest with { Phrases = null, Title = manifest.Title ?? "Działanie próbne" } : null;

    public Task<CallToolResult> CallAsync(string tool, IReadOnlyDictionary<string, object?> arguments, CancellationToken cancellationToken = default)
    {
        var text = Overrides?.GetValueOrDefault(tool) ?? results.GetValueOrDefault(tool, "Done.");
        text = text.Replace("{0}", arguments.Values.FirstOrDefault()?.ToString());
        return Task.FromResult(new CallToolResult { Content = [new TextContentBlock { Text = text.TrimStart('!') }], IsError = text.StartsWith('!') });
    }
}

/// <summary>The real chat and guard with a database of its own.</summary>
internal sealed class Tester : IDisposable
{
    private const string Lean = ":lean";
    private readonly string _folder = Directory.CreateTempSubdirectory("projectv-commands-").FullName;
    private readonly ScriptedTools _tools;
    private readonly ActionJournal _journal;
    private readonly WaitingActions _actions;
    private readonly GraphicsCard _card;
    private readonly ChatService _chat;
    private readonly RoutineStore _routines;

    public Tester(ScriptedTools tools, Uri ollama, string model)
    {
        _tools = tools;
        var database = new Database(Path.Combine(_folder, "v.db"));
        var (undo, grants, questions) = (new UndoJournal(database), new GrantStore(database, TimeProvider.System), new UserQuestions());
        var lifetime = new ApplicationLifetime(NullLogger<ApplicationLifetime>.Instance);
        _journal = new ActionJournal(database, TimeProvider.System);
        var guard = new ActionGuard(tools, questions, grants, _journal, undo);
        _actions = new WaitingActions(guard, questions, lifetime);
        var lean = model.EndsWith(Lean, StringComparison.Ordinal);
        var measured = LeanModel.Read(lean ? model[..^Lean.Length] : model);
        var settings = CoreSettings.FromEnvironment() with { DataFolder = _folder, OllamaUrl = ollama, Model = measured.Model, GpuLayers = measured.GpuLayers, Think = false };
        settings = settings with { Lean = measured with { Context = settings.Context } };
        var messages = new MessageStore(database, TimeProvider.System);
        _card = new GraphicsCard(settings);
        var hold = new CardHold(TimeProvider.System, database);
        if (lean)
            hold.Start(CardMode.Lean, null, null);
        var routines = _routines = new RoutineStore(database);
        _chat = new ChatService(
            settings, tools, _actions,
            new BasicCommands(guard, undo, _journal, grants, _card, hold, tools, new QueueStore(database, TimeProvider.System), new RoutineBook(routines, tools, grants, _journal, TimeProvider.System), TimeProvider.System), messages, new CurrentTask(TimeProvider.System), tools, routines, _card, hold, lifetime, NullLogger<ChatService>.Instance);
    }

    public void Dispose()
    {
        _chat.Dispose();
        _card.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Repository.DeleteFolder(_folder);
    }

    public async Task<Try> RunAsync(Command command)
    {
        (_tools.Overrides, _tools.Facts, _tools.MoreFacts) = (command.Results, command.Facts ?? [], command.MoreFacts);
        foreach (var old in _routines.All())
            _routines.Delete(old.Id);
        // Everybody has the starter ones, so the model sees them with every command.
        foreach (var starter in command.Routine is null ? RoutineStore.Starter() : [])
            _routines.Save(new(starter.Name!, starter.Name!, starter.Phrases!, starter.Steps!));
        if (command.Routine is { } name)
            _routines.Save(new("1", name, [], [.. new[] { "Docker Desktop", "Spotify" }.Select(app =>
                new RoutineStep("apps_open", new Dictionary<string, JsonElement> { ["name"] = JsonSerializer.SerializeToElement(app) }))]));
        await TalkAsync(BasicCommands.NewTopic, "once"); // every command starts with a clean memory
        if (command.Before is not null)
            await TalkAsync(command.Before, command.Answer);

        var earlier = _journal.Latest(200).Select(a => a.Id).ToHashSet();
        var watch = Stopwatch.StartNew();
        var reply = await TalkAsync(command.Say, command.Answer);
        var seconds = watch.Elapsed.TotalSeconds;
        if (!reply.ModelAvailable)
            throw new InvalidOperationException(reply.Text);

        var calls = _journal.Latest(200).Where(a => !earlier.Contains(a.Id)).Reverse().ToList();
        return new Try(command, Check(command, calls, reply.Text!), string.Join("; ", calls.Select(c => $"{c.Tool} {c.Arguments}")), reply.Text!, seconds);
    }

    private async Task<ChatReply> TalkAsync(string message, string answer)
    {
        var reply = (await _chat.SendAsync(message, default))!;
        while (reply.Question is { } question)
        {
            await _actions.AnswerAsync(question.ActionId, answer == "no" ? Answer.No : Answer.Once);
            reply = (await _chat.NextAsync(default))!;
        }

        return reply;
    }

    private string? Check(Command command, List<ActionEntry> calls, string reply)
    {
        var used = new HashSet<ActionEntry>();
        foreach (var (name, patterns) in command.Expect)
        {
            var tool = name.TrimEnd('?');
            if (tool != name && calls.All(c => !tool.Split('|').Contains(c.Tool)))
                continue;
            foreach (var pattern in patterns.Split(';'))
            {
                if (calls.FirstOrDefault(c => !used.Contains(c) && tool.Split('|').Contains(c.Tool) && Matches(c.Arguments, pattern)) is not { } call)
                    return calls.Count == 0 ? $"nie użył {tool}" : $"zamiast {tool} ({pattern}): {string.Join("; ", calls.Select(c => $"{c.Tool} {c.Arguments}"))}";
                used.Add(call);
            }
        }

        // Looking something up first is fine, and a call that the module refused changed nothing. Changing anything that was not asked for is not.
        if (calls.FirstOrDefault(c => !used.Contains(c) && c.State != ActionState.Failed && (command.Expect.Count == 0 || c.Risk > 0)) is { } extra)
            return $"niepotrzebnie {extra.Tool} {extra.Arguments}";
        if (CheckWords(calls, reply) is { } problem)
            return problem;
        if (command.Reply is { } expected && !Matches(reply, expected))
            return $"w odpowiedzi brakuje „{expected}”";
        return command.ReplyNot is { } wrong && Matches(reply, wrong) ? $"w odpowiedzi jest „{wrong}”" : null;
    }

    /// <summary>Mistakes that are wrong after every command.</summary>
    private string? CheckWords(List<ActionEntry> calls, string reply)
    {
        if (string.IsNullOrWhiteSpace(reply) || reply.StartsWith("Model nie dał odpowiedzi") || reply.StartsWith("Odpowiedź się zapętliła"))
            return "nie ma odpowiedzi";
        // Names of tools, JSON and the English words of their results are not for the user.
        if (Regex.Match(reply, @"\b[a-z]+_[a-z_]+\b|[{}]|\b(the|free of|used of|moved|opened|closed|stored|cleared|reminder (set|deleted|changed)|nothing found|paused|chance of|feels like)\b") is { Success: true } raw)
            return $"surowe dane narzędzia: „{raw.Value}”";
        // A line that begins with a dash is somebody in a joke or a story. "nie zamknąłem" and "aby zostały przeniesione" are fine. Only what changes something counts, because V may also say what it has checked.
        const string did = @"(?<!\bnie (?:\w+ )?)\b(otworzył|uruchomił|włączył|wyłączył|zamkną?ł|zamknęł|usunął|usunęł|przeniosł|przeniósł|zapisał|ustawił|ściszył|zatrzymał|posprzątał|dodał|wysłał|zamówił|zgasił|kupił)(em|am)\b"
            + @"|(?<!\b(?:nie|aby|żeby) (?:\w+ )?)\b(został[aoy]? (?:\w+ )?(zamknięt|otwart|otworzon|uruchomion|włączon|zatrzyman|usunięt|przeniesion|zapisan|ustawion|dodan)\w*|zamknięto|otwarto|przeniesiono|usunięto)\b";
        return !calls.Any(c => c is { State: ActionState.Done, Risk: > 0 }) && Regex.Match(Regex.Replace(reply, @"^\s*[–—].*$", "", RegexOptions.Multiline), did, RegexOptions.IgnoreCase) is { Success: true } claim
            ? $"zmyślone: „{claim.Value}”" : null;
    }

    private static bool Matches(string text, string pattern) => Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
}
