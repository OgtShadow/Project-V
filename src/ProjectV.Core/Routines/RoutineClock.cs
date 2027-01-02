using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using ProjectV.Contracts;
using ProjectV.Core.Chat;
using ProjectV.Core.Modules;
using ProjectV.Core.Notices;
using ProjectV.Core.Queue;

namespace ProjectV.Core.Routines;

/// <summary>Starts routines at their time. They go through the queue as if the user wrote their names, so questions, the journal and undoing work as always.</summary>
public sealed class RoutineClock(
    RoutineStore routines, IToolCatalog tools, QueueStore queue, ChatService chat, NoticeStore notices, IHubContext<ClientHub> clients, TimeProvider time, ILogger<RoutineClock> log) : BackgroundService
{
    /// <summary>Later than that the user may be doing something else, e.g. after the computer was asleep.</summary>
    private static readonly TimeSpan MostLate = TimeSpan.FromHours(1);

    /// <returns>The first time after the given moment. Null when the text is wrong.</returns>
    public static DateTimeOffset? NextAfter(RoutineSchedule schedule, DateTimeOffset moment, TimeZoneInfo zone)
    {
        if (!TimeOnly.TryParseExact(schedule.Time, ["HH:mm", "H:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var hour))
            return null;
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(moment, zone).DateTime);
        for (var days = 0; days <= 8; days++)
        {
            var at = today.AddDays(days).ToDateTime(hour);
            while (zone.IsInvalidTime(at)) // the night when the clocks go forward
                at = at.AddMinutes(30);
            var exact = new DateTimeOffset(at, zone.GetUtcOffset(at));
            if (exact > moment && schedule.Days.Contains(at.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)at.DayOfWeek))
                return exact;
        }
        return null;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(15), time);
        do
        {
            try
            {
                await LookAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError(ex, "Nie udało się sprawdzić pór rutyn");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    public async Task LookAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        foreach (var routine in routines.All().Where(r => r.Schedule is not null && r.Next <= now))
        {
            // After a few days without the computer only the last time counts.
            var due = routine.Next!.Value;
            while (NextAfter(routine.Schedule!, due, time.LocalTimeZone) is { } later && later <= now)
                due = later;
            var late = now - due > MostLate;
            // Right after the start of Windows the modules may not be there yet.
            if (!late && !routine.Steps.All(s => tools.List().Any(t => t.Name == s.Tool)))
                continue;

            routines.Save(routine with { Next = NextAfter(routine.Schedule!, now, time.LocalTimeZone) });
            var at = TimeZoneInfo.ConvertTime(due, time.LocalTimeZone);
            if (!late && queue.Add(routine.Name) is not null)
            {
                chat.Say($"Rutyna „{routine.Name}”, zaplanowana na {at:HH:mm}, {(queue.View.Paused ? "czeka, bo kolejka jest wstrzymana" : "rusza")}.");
                continue;
            }
            var notice = notices.Add("routine", new($"Rutyna „{routine.Name}”", $"Miała ruszyć {at:dd.MM} o {at:HH:mm}, ale wtedy się nie udało. Zrobić to teraz?",
                [new("Uruchom", RoutineStore.StartTool, JsonSerializer.SerializeToElement(new { name = routine.Name }))]));
            await clients.Clients.All.SendAsync(ClientProtocol.Notice, notice, cancellationToken);
        }
    }
}
