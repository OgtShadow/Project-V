using System.Globalization;

namespace ProjectV.Modules.Reminders;

/// <summary>Turns what the model passes into a term. The model does not know the date, so it may pass words.</summary>
public static class When
{
    private const int LongestMinutes = 366 * 24 * 60;
    private static readonly TimeSpan Morning = new(9, 0, 0);

    private static readonly Dictionary<string, int> Near = new()
    {
        ["today"] = 0, ["dzis"] = 0, ["dzisiaj"] = 0, ["tomorrow"] = 1, ["jutro"] = 1,
        ["day after tomorrow"] = 2, ["day_after_tomorrow"] = 2, ["pojutrze"] = 2,
    };

    private static readonly string[][] Days =
    [
        ["sunday", "niedziela", "niedziele"], ["monday", "poniedzialek"], ["tuesday", "wtorek"], ["wednesday", "sroda", "srode"],
        ["thursday", "czwartek"], ["friday", "piatek"], ["saturday", "sobota", "sobote"],
    ];

    /// <returns>The term, or a problem that tells the model what to correct.</returns>
    public static (DateTime Term, string? Problem) Read(DateTime now, int? inMinutes, string? date, string? time)
    {
        (date, time) = (Clean(date), Clean(time));
        if (inMinutes is { } minutes)
        {
            if (date is not null || time is not null)
                return Wrong("Give either in_minutes or date and time, not both.");
            return minutes is > 0 and <= LongestMinutes
                ? (WithoutSeconds(now.AddMinutes(minutes).AddSeconds(30)), null)
                : Wrong($"in_minutes must be from 1 to {LongestMinutes}.");
        }

        if (date is null && time is null)
            return Wrong("Give in_minutes, or a date, or a time. If the user did not say when, ask.");

        var hour = Morning;
        if (time is not null)
        {
            if (!DateTime.TryParseExact(time, ["H:mm", "H:mm:ss", "%H"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
                return Wrong($"Time '{time}' must look like 18:00.");
            hour = parsed.TimeOfDay;
        }

        if (date is null) // the nearest such hour
            return (now.Date + hour > now ? now.Date + hour : now.Date.AddDays(1) + hour, null);

        if (Near.TryGetValue(date, out var days))
            return Future(now.Date.AddDays(days) + hour, now);

        var weekday = Array.FindIndex(Days, names => names.Contains(date));
        if (weekday >= 0)
        {
            var term = now.Date.AddDays((weekday - (int)now.DayOfWeek + 7) % 7) + hour;
            return (term > now ? term : term.AddDays(7), null);
        }

        if (DateTime.TryParseExact(date, "yyyy-M-d", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
            return Future(day + hour, now);

        // A day without the year is the next such day, also 29 February.
        if (date.Split('-') is [var month, var number] && int.TryParse(month, out var m) && int.TryParse(number, out var d))
        {
            for (var year = now.Year; year < now.Year + 9; year++)
            {
                if (m is >= 1 and <= 12 && d >= 1 && d <= DateTime.DaysInMonth(year, m) && new DateTime(year, m, d) + hour > now)
                    return (new DateTime(year, m, d) + hour, null);
            }
        }

        return Wrong($"Date '{date}' must be today, tomorrow, a day of the week in English, or look like 2027-02-28 or 02-28.");

        static (DateTime, string?) Future(DateTime term, DateTime now) => term > now
            ? (term, null)
            : Wrong($"{term:yyyy-MM-dd HH:mm} has already passed. Now it is {now.ToString("dddd yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)}.");
        static (DateTime, string?) Wrong(string problem) => (default, problem);
    }

    private static DateTime WithoutSeconds(DateTime moment) => moment.Date.AddMinutes(Math.Floor(moment.TimeOfDay.TotalMinutes));

    /// <summary>Small letters without Polish marks. Empty text means that nothing was given.</summary>
    private static string? Clean(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        var letters = text.Trim().ToLowerInvariant().Replace('ł', 'l').Normalize(System.Text.NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark);
        return string.Concat(letters);
    }
}
