using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ProjectV.Contracts;
using ProjectV.ModuleSdk;

namespace ProjectV.Modules.Reminders;

/// <summary>Tells the user when a term comes. Looks at the clock often, because the computer may sleep or change the hour.</summary>
public sealed class ReminderClock(ReminderStore store, INotices notices, TimeProvider time, ILogger<ReminderClock> log) : BackgroundService
{
    private static readonly TimeSpan Every = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan Late = TimeSpan.FromMinutes(2);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Every, time);
        do
        {
            try
            {
                await CheckAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError(ex, "Nie udało się sprawdzić przypomnień");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    public async Task CheckAsync(CancellationToken cancellationToken)
    {
        var now = time.GetLocalNow().DateTime;
        foreach (var reminder in store.All.Where(r => r.Due <= now))
        {
            // First the message: after a failure between the two the user hears it twice, which is better than never.
            await notices.SendAsync(Tell(reminder, now), cancellationToken);
            // Terms missed while the computer was off are told once, not one by one.
            var next = reminder.NextAfter(now);
            store.Replace(reminder.Id, reminder, next is null ? null : reminder with { Due = next.Value });
        }
    }

    private static ModuleNotice Tell(Reminder reminder, DateTime now)
    {
        var text = reminder.Text;
        if (now - reminder.Due > Late)
        {
            var day = reminder.Due.Date == now.Date ? "" : reminder.Due.ToString("d.MM.yyyy ", CultureInfo.InvariantCulture);
            text += $"\nMiało być {day}o {reminder.Due.ToString("H:mm", CultureInfo.InvariantCulture)}, ale V wtedy nie działał.";
        }

        var later = JsonSerializer.SerializeToElement(new { text = reminder.Text, in_minutes = 60 });
        return new ModuleNotice("Przypomnienie", text, [new NoticeAction("Za godzinę", "reminders_add", later)]);
    }
}
