using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using ModelContextProtocol.Protocol;
using ProjectV.Contracts;
using ProjectV.Core.Modules;
using ProjectV.Core.Storage;

namespace ProjectV.Core.Chat;

/// <summary>How much of the graphics card the model may take.</summary>
public enum CardMode { Full, Lean, Off }

/// <summary>Keeps the model small or away from the graphics card, e.g. until a game is closed. It does not survive a restart, but the choice for each program does.</summary>
public sealed partial class CardHold(TimeProvider time, Database database)
{
    /// <summary>These belong to the core, because no module may decide about the model.</summary>
    public const string Tool = "card_mode", LoadTool = "card_load";

    private const string Remembered = "card_modes";

    /// <summary>Polish, because the user sees them too.</summary>
    private static readonly string[] Names = ["pełny", "oszczędny", "bez modelu"];

    public static readonly ToolManifest Manifest = new(1, Undo: LoadTool, Title: "Tryb karty: {mode} {until}", Phrases: new Dictionary<string, IReadOnlyDictionary<string, JsonElement>>
    {
        ["zwolnij kartę"] = With(CardMode.Off),
        ["zwolnij kartę graficzną"] = With(CardMode.Off),
        ["zwolnij kartę na godzinę"] = With(CardMode.Off, "60 min"),
        ["zwolnij kartę aż do zamknięcia {until}"] = With(CardMode.Off),
        ["zwolnij kartę do zamknięcia {until}"] = With(CardMode.Off),
        ["zwolnij kartę do {until}"] = With(CardMode.Off),
        ["tryb oszczędny"] = With(CardMode.Lean),
        ["włącz tryb oszczędny"] = With(CardMode.Lean),
        ["przejdź w tryb oszczędny"] = With(CardMode.Lean),
        ["tryb oszczędny do zamknięcia {until}"] = With(CardMode.Lean),
        ["tryb pełny"] = With(CardMode.Full),
        ["pełny tryb"] = With(CardMode.Full),
        ["włącz pełny tryb"] = With(CardMode.Full),
        ["wróć na kartę"] = With(CardMode.Full),
    });

    private static Dictionary<string, JsonElement> With(CardMode mode, string? until = null)
    {
        var arguments = new Dictionary<string, JsonElement> { ["mode"] = JsonSerializer.SerializeToElement(Names[(int)mode]) };
        if (until is not null)
            arguments["until"] = JsonSerializer.SerializeToElement(until);
        return arguments;
    }

    /// <summary>Asked when a message needs the model although the card should be free. Without arguments it ends the hold, for undo. The model does not see it.</summary>
    public static readonly ToolManifest LoadManifest = new(ToolManifest.HighestRisk, Undo: Tool, Title: "Wczytanie mniejszego modelu do tej odpowiedzi ({size} karty). Karta ma być wolna {until}", Button: "Wczytaj");

    public static readonly Tool Description = new()
    {
        Name = Tool,
        Description = """
            Chooses how much of the graphics card your model takes, e.g. to leave room for a game. There are three states:
            "pełny": you work normally and take most of the card. For everyday work.
            "oszczędny": you take less of the card. You still understand every command, but you answer slower and see only the end of the conversation. For lighter games, or when the user wants to leave more room and still talk to you.
            "bez modelu": you leave the card, so the game gets all of it, and only fixed phrases and routines work. For demanding games, or when the user wants the card freed.
            """,
        InputSchema = JsonSerializer.SerializeToElement(new
        {
            type = "object",
            properties = new
            {
                mode = new Dictionary<string, object> { ["type"] = "string", ["enum"] = Names, ["description"] = "Leave it out when the user names a game but does not say how much room it needs. Then the last choice for that game counts." },
                until = new { type = "string", description = "Name of the application that has to be closed first, a time such as 22:30, or a length such as 90 min. Leave it out when the user does not say until when." },
            },
        }),
    };

    /// <returns>Null when there is no such state.</returns>
    public static CardMode? ReadMode(string name) => Array.FindIndex(Names, n => Database.Fold(n) == Database.Fold(name.Trim())) is >= 0 and var index ? (CardMode)index : null;

    /// <summary>Some programs need a few minutes before the game itself appears.</summary>
    private static readonly TimeSpan LongestStart = TimeSpan.FromMinutes(10);

    private sealed record Hold(CardMode Mode, DateTimeOffset? Until, string? App, DateTimeOffset Since, bool Seen = false, int Missing = 0, bool Lent = false);

    private readonly Lock _lock = new();
    private Hold? _hold;

    private Hold? Current => _hold is { Until: { } until } && until <= time.GetUtcNow() ? null : _hold;

    public CardMode Mode => Current switch { null => CardMode.Full, { Lent: true } => CardMode.Lean, var hold => hold.Mode };

    /// <summary>Why the model may not be used, e.g. "do 22:30". Null when it may.</summary>
    public string? Reason => Mode == CardMode.Off ? Until : null;

    /// <summary>For the user, e.g. "do 22:30". Null when the card is not held.</summary>
    public string? Until => Current switch
    {
        null => null,
        { App: { } app } => $"do zamknięcia programu {app}",
        { Until: { } until } => $"do {until.ToOffset(time.GetLocalNow().Offset):HH:mm}",
        _ => "do odwołania",
    };

    /// <summary>The program that has to be closed.</summary>
    public string? App => Current?.App;

    /// <returns>Null when the text is a name of a program.</returns>
    public DateTimeOffset? ReadTime(string until)
    {
        var now = time.GetLocalNow();
        if (Clock().Match(until) is { Success: true } clock && int.Parse(clock.Groups[1].Value) is var hour and < 24 && int.Parse(clock.Groups[2].Value) is var minute and < 60)
        {
            var at = new DateTimeOffset(now.Date, now.Offset).AddHours(hour).AddMinutes(minute);
            return at > now ? at : at.AddDays(1);
        }
        if (Length().Match(until) is not { Success: true } length)
            return null;
        var count = double.Parse(length.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
        return now + TimeSpan.FromMinutes(Math.Clamp(length.Groups[2].Value.ToLowerInvariant()[0] is 'g' or 'h' ? 60 * count : count, 1, 24 * 60));
    }

    public void Start(CardMode mode, DateTimeOffset? until, string? app)
    {
        lock (_lock)
            _hold = new(mode, until, app, time.GetUtcNow());
        Remember(mode, app);
    }

    /// <summary>Another state until the same moment.</summary>
    /// <returns>False when the card was not held.</returns>
    public bool Change(CardMode mode)
    {
        lock (_lock)
        {
            if (Current is not { } hold)
                return false;
            _hold = hold with { Mode = mode, Lent = false };
            Remember(mode, hold.App);
            return true;
        }
    }

    /// <summary>The small model may come for one message, and the card is free again after the answer.</summary>
    public void Lend()
    {
        lock (_lock)
            _hold = Current is { } hold ? hold with { Lent = true } : null;
    }

    public bool Lent => Current is { Lent: true };

    /// <returns>False when nothing was lent, or the user has chosen something else in the meantime.</returns>
    public bool TakeBack()
    {
        lock (_lock)
        {
            if (!Lent)
                return false;
            _hold = _hold! with { Lent = false };
            return true;
        }
    }

    /// <summary>What the user chose for this program the last time.</summary>
    public CardMode? ChosenFor(string app) => Choices().TryGetValue(Database.Fold(app), out var mode) ? mode : null;

    private Dictionary<string, CardMode> Choices() => JsonSerializer.Deserialize<Dictionary<string, CardMode>>(database.Setting(Remembered) ?? "{}")!;

    private void Remember(CardMode mode, string? app)
    {
        if (app is null || ChosenFor(app) == mode)
            return;
        lock (_lock)
            database.SetSetting(Remembered, JsonSerializer.Serialize(new Dictionary<string, CardMode>(Choices()) { [Database.Fold(app)] = mode }));
    }

    /// <returns>False when the card was not held.</returns>
    public bool End()
    {
        lock (_lock)
        {
            var held = Current is not null;
            _hold = null;
            return held;
        }
    }

    /// <summary>A program may disappear for a moment, e.g. when a launcher starts the game, so one look is not enough.</summary>
    public void Saw(string app, bool running)
    {
        lock (_lock)
        {
            if (_hold?.App != app)
                return;
            _hold = running ? _hold with { Seen = true, Missing = 0 } : _hold with { Missing = _hold.Missing + 1 };
            if (_hold.Seen ? _hold.Missing >= 3 : time.GetUtcNow() - _hold.Since > LongestStart)
                _hold = null;
        }
    }

    [GeneratedRegex(@"^\s*(\d{1,2})[:.](\d{2})\s*$")] private static partial Regex Clock();
    [GeneratedRegex(@"^\s*(\d{1,4}(?:[.,]\d+)?)\s*(m|min|minut\w*|minutes?|h|godz\w*|hours?)\.?\s*$", RegexOptions.IgnoreCase)] private static partial Regex Length();
}

/// <summary>Looks if the program that the card waits for still runs.</summary>
public sealed class CardWatch(CardHold hold, AllTools tools, TimeProvider time) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(15), time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            // Without an answer nothing is known, e.g. when the computer is not connected for a moment.
            if (hold.App is { } app && (await tools.IsRunningAsync(app, stoppingToken)).Running is { } running)
                hold.Saw(app, running);
        }
    }
}
