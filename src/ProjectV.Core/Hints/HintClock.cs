using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using ProjectV.Contracts;
using ProjectV.Core.Guard;
using ProjectV.Core.Modules;
using ProjectV.Core.Notices;
using ProjectV.Core.Routines;
using ProjectV.Core.Storage;

namespace ProjectV.Core.Hints;

/// <summary>Looks now and then if there is something to propose. Code decides about it, not the model.</summary>
public sealed class HintClock(
    ModuleLists lists, RoutineBook routines, NoticeStore notices, Database database, IHubContext<ClientHub> clients, TimeProvider time, ILogger<HintClock> log) : BackgroundService
{
    private const string Off = "hints_off";

    public bool On
    {
        get => database.Setting(Off) is not "1";
        set => database.SetSetting(Off, value ? "0" : "1");
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Not right after the start of the computer, when the user has something else to do.
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(20), time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await LookAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError(ex, "Nie udało się poszukać podpowiedzi");
            }
        }
    }

    public async Task LookAsync(CancellationToken cancellationToken)
    {
        if (!On || !notices.MayHint)
            return;
        var hints = (await lists.HintsAsync(cancellationToken)).ToList();
        if (routines.Repeated() is { } steps)
            hints.Add(("routine", OfRoutine(steps)));
        if (notices.AddHint(hints) is { } notice)
            await clients.Clients.All.SendAsync(ClientProtocol.Notice, notice, cancellationToken);
    }

    private Hint OfRoutine(IReadOnlyList<RoutineStep> steps)
    {
        var name = routines.FreeName();
        var text = $"Często robisz to razem:\n{string.Join("\n", steps.Select(s => $"• {s.Title}"))}\nZapisać to jako rutynę „{name}”? Nazwę zmienisz w dziale Rutyny.";
        var kept = steps.Select(s => s with { Title = null }).OrderBy(s => s.Tool, StringComparer.Ordinal).ThenBy(s => JsonSerializer.Serialize(s.Arguments), StringComparer.Ordinal);
        return new($"routine {string.Join(' ', kept.Select(s => s.Tool + JsonSerializer.Serialize(s.Arguments)))}", "Nowa rutyna?", text,
            new("Zapisz rutynę", RoutineStore.KeepTool, JsonSerializer.SerializeToElement(new { name, steps = steps.Select(s => s with { Title = null }) }, ActionGuard.Json)));
    }
}
