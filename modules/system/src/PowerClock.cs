using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ProjectV.Contracts;
using ProjectV.ModuleSdk;

namespace ProjectV.Modules.System;

public enum Power { Sleep, Restart, Off }

/// <summary>Waits before it turns the computer off, so the user can change their mind. Nothing is left in Windows: without V nothing happens.</summary>
public sealed class PowerClock(IComputer computer, INotices notices, TimeProvider time, ILogger<PowerClock> log) : BackgroundService
{
    private static readonly TimeSpan Warning = TimeSpan.FromMinutes(1);

    /// <summary>The answer of V has to be written down first.</summary>
    private static readonly TimeSpan BeforeSleep = TimeSpan.FromSeconds(5);

    /// <summary>After a sleep the user has just come back, so the computer must not turn off then.</summary>
    private static readonly TimeSpan MostLate = TimeSpan.FromSeconds(30);

    private sealed record Plan(Power Power, DateTimeOffset At, bool Told);

    private Plan? _plan;

    /// <summary>A new plan replaces the one before.</summary>
    public void Set(Power power, int minutes) =>
        Interlocked.Exchange(ref _plan, new(power, time.GetUtcNow() + (power == Power.Sleep ? BeforeSleep : TimeSpan.FromMinutes(minutes)), Told: power == Power.Sleep));

    /// <returns>False when nothing was planned.</returns>
    public bool Cancel() => Interlocked.Exchange(ref _plan, null) is not null;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1), time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await CheckAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError(ex, "Nie udało się sprawdzić planu wyłączenia");
            }
        }
    }

    public async Task CheckAsync(CancellationToken cancellationToken)
    {
        if (_plan is not { } plan)
            return;
        var left = plan.At - time.GetUtcNow();
        if (left <= TimeSpan.Zero)
        {
            // The user may have cancelled it in this very moment.
            if (Interlocked.CompareExchange(ref _plan, null, plan) != plan || left < -MostLate)
                return;
            if (!computer.Change(plan.Power))
                await notices.SendAsync(new("Komputer", $"Windows nie pozwolił na {Name(plan.Power)} komputera."), cancellationToken);
        }
        else if (!plan.Told && left <= Warning && Interlocked.CompareExchange(ref _plan, plan with { Told = true }, plan) == plan)
        {
            var text = $"{(plan.Power == Power.Off ? "Komputer wyłączy się" : "Komputer uruchomi się ponownie")} o {TimeZoneInfo.ConvertTime(plan.At, time.LocalTimeZone):HH:mm:ss}. Zapisz to, nad czym pracujesz.";
            await notices.SendAsync(new("Komputer", text, [new(plan.Power == Power.Off ? "Nie wyłączaj" : "Nie uruchamiaj", "system_keep_on", JsonSerializer.SerializeToElement(new { }))], plan.At), cancellationToken);
        }
    }

    private static string Name(Power power) => power switch { Power.Sleep => "uśpienie", Power.Off => "wyłączenie", _ => "ponowne uruchomienie" };
}
