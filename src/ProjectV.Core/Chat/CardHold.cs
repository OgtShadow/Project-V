using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using ModelContextProtocol.Protocol;
using ProjectV.Contracts;
using ProjectV.Core.Modules;

namespace ProjectV.Core.Chat;

/// <summary>Keeps the model away from the graphics card, e.g. until a game is closed. It does not survive a restart.</summary>
public sealed partial class CardHold(TimeProvider time)
{
    /// <summary>These belong to the core, because no module may decide about the model.</summary>
    public const string Tool = "card_release", LoadTool = "card_load";

    public static readonly ToolManifest Manifest = new(1, Undo: LoadTool, Title: "Zwolnienie karty: {until}", Phrases: new Dictionary<string, IReadOnlyDictionary<string, JsonElement>>
    {
        ["zwolnij kartę"] = new Dictionary<string, JsonElement>(),
        ["zwolnij kartę graficzną"] = new Dictionary<string, JsonElement>(),
        ["zwolnij kartę na godzinę"] = new Dictionary<string, JsonElement> { ["until"] = JsonSerializer.SerializeToElement("60 min") },
        ["zwolnij kartę aż do zamknięcia {until}"] = new Dictionary<string, JsonElement>(),
        ["zwolnij kartę do zamknięcia {until}"] = new Dictionary<string, JsonElement>(),
        ["zwolnij kartę do {until}"] = new Dictionary<string, JsonElement>(),
    });

    /// <summary>Asked when a message needs the model although the card should be free. The model does not see it.</summary>
    public static readonly ToolManifest LoadManifest = new(ToolManifest.HighestRisk, Undo: Tool, Title: "Wczytanie modelu na kartę, która ma być wolna {until}", Button: "Wczytaj");

    public static readonly Tool Description = new()
    {
        Name = Tool,
        Description = "Frees the graphics card from your model, e.g. before a game, and keeps it free until the given moment.",
        InputSchema = JsonSerializer.SerializeToElement(new
        {
            type = "object",
            properties = new
            {
                until = new { type = "string", description = "Name of the application that has to be closed first, a time such as 22:30, or a length such as 90 min. Leave it out when the user does not say until when." },
            },
        }),
    };

    /// <summary>Some programs need a few minutes before the game itself appears.</summary>
    private static readonly TimeSpan LongestStart = TimeSpan.FromMinutes(10);

    private sealed record Hold(DateTimeOffset? Until, string? App, DateTimeOffset Since, bool Seen = false, int Missing = 0);

    private readonly Lock _lock = new();
    private Hold? _hold;

    private Hold? Current => _hold is { Until: { } until } && until <= time.GetUtcNow() ? null : _hold;

    /// <summary>For the user, e.g. "do 22:30". Null when the card is not held.</summary>
    public string? Reason => Current switch
    {
        { App: { } app } => $"do zamknięcia programu {app}",
        { Until: { } until } => $"do {until.ToOffset(time.GetLocalNow().Offset):HH:mm}",
        _ => null,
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

    public void Start(DateTimeOffset? until, string? app)
    {
        lock (_lock)
            _hold = new(until, app, time.GetUtcNow());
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
