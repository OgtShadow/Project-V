using System.Globalization;

namespace ProjectV.Modules.Reminders;

public enum Repeat { Never, Daily, Weekdays, Weekly, Monthly, Yearly }

/// <param name="First">The first term. Later ones are counted from it, so a reminder for the 31st does not stay on the 28th after February.</param>
/// <param name="Due">The next term, in the time that the user sees on the clock.</param>
public sealed record Reminder(int Id, string Text, DateTime First, DateTime Due, Repeat Repeat)
{
    /// <returns>The first term after the given moment, or null when there are no more.</returns>
    public DateTime? NextAfter(DateTime moment)
    {
        if (Repeat == Repeat.Never)
            return First > moment ? First : null;
        for (var number = 0; ; number++)
        {
            var term = Repeat switch
            {
                Repeat.Daily or Repeat.Weekdays => First.AddDays(number),
                Repeat.Weekly => First.AddDays(7 * number),
                Repeat.Monthly => First.AddMonths(number),
                _ => First.AddYears(number),
            };
            var free = Repeat == Repeat.Weekdays && term.DayOfWeek is (DayOfWeek.Saturday or DayOfWeek.Sunday);
            if (term > moment && !free)
                return term;
        }
    }

    public string Describe() =>
        $"{Id}: {Text}, {Due.ToString("dddd yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)}" + Repeat switch
        {
            Repeat.Never => "",
            Repeat.Weekdays => ", repeats Monday to Friday",
            _ => $", repeats {Repeat.ToString().ToLowerInvariant()}",
        };
}
