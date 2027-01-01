using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ProjectV.Contracts;
using ProjectV.ModuleSdk;

namespace ProjectV.Modules.Reminders;

[McpServerToolType]
public sealed class ReminderTools(ReminderStore store, TimeProvider time)
{
    private const int LongestText = 300;

    private const string DateHelp = "today, tomorrow, a day of the week in English, or a date like 2027-02-28 or 02-28. Leave out when the user gave only the hour.";
    private const string TimeHelp = "Hour like 18:00. Leave out when the user did not give it.";
    private const string MinutesHelp = "Only for \"in 20 minutes\" or \"in 2 hours\": the number of minutes from now.";
    private const string RepeatHelp = "never, daily, weekdays (Monday to Friday), weekly, monthly or yearly.";

    [McpServerTool(Name = "reminders_list"), Description("Lists the reminders that are still to come, with their numbers.")]
    public CallToolResult List()
    {
        var all = store.All;
        return ToolResult.WithUpcoming(all.Count == 0 ? "There are no reminders." : string.Join("\n", all.Select(r => r.Describe())),
            all.Select(r => new Upcoming(r.Text, new DateTimeOffset(r.Due, time.LocalTimeZone.GetUtcOffset(r.Due)))));
    }

    [McpServerTool(Name = "reminders_add"), Description("Sets a reminder. V will tell the user at that time.")]
    public CallToolResult Add(
        [Description("What to remind about, in the user's language, e.g. zadzwonić do mechanika")] string text,
        [Description(DateHelp)] string? date = null,
        [Description(TimeHelp)] string? time = null,
        [Description(MinutesHelp)] int? in_minutes = null,
        [Description(RepeatHelp)] string repeat = "never")
    {
        if (Check(text) is { } wrongText)
            return ToolResult.Error(wrongText);
        if (!TryRead(repeat, out var often))
            return ToolResult.Error($"repeat must be one of: {RepeatHelp}");
        var (term, problem) = When.Read(Now, in_minutes, date, time);
        if (problem is not null)
            return ToolResult.Error(problem);

        var added = store.Add(text.Trim(), term, often);
        return ToolResult.Undoable($"Reminder set. {added.Describe()}", new Change(added.Id, Before: null, After: added));
    }

    [McpServerTool(Name = "reminders_change"), Description("Changes the text, time or repetition of a reminder. Get its number from reminders_list first.")]
    public CallToolResult ChangeOne(
        [Description("Number from reminders_list")] int id,
        [Description("New text. Leave out to keep it.")] string? text = null,
        [Description(DateHelp)] string? date = null,
        [Description(TimeHelp)] string? time = null,
        [Description(MinutesHelp)] int? in_minutes = null,
        [Description(RepeatHelp + " Leave out to keep it.")] string? repeat = null)
    {
        if (store.Find(id) is not { } old)
            return Missing(id);
        if (!string.IsNullOrWhiteSpace(text) && Check(text) is { } wrongText)
            return ToolResult.Error(wrongText);
        var often = old.Repeat;
        if (!string.IsNullOrWhiteSpace(repeat) && !TryRead(repeat, out often))
            return ToolResult.Error($"repeat must be one of: {RepeatHelp}");

        var first = old.First;
        if (in_minutes is not null || !string.IsNullOrWhiteSpace(date) || !string.IsNullOrWhiteSpace(time))
        {
            // Only a new hour keeps the day, and only a new day keeps the hour.
            var day = in_minutes is null && string.IsNullOrWhiteSpace(date) ? old.Due.ToString("yyyy-MM-dd") : date;
            var hour = in_minutes is null && string.IsNullOrWhiteSpace(time) ? old.Due.ToString("HH:mm") : time;
            (first, var problem) = When.Read(Now, in_minutes, day, hour);
            if (problem is not null)
                return ToolResult.Error(problem);
        }

        var changed = old with { Text = string.IsNullOrWhiteSpace(text) ? old.Text : text.Trim(), First = first, Repeat = often };
        if (changed.NextAfter(Now) is not { } due)
            return ToolResult.Error("This reminder would never come. Give a new date or time.");
        changed = changed with { Due = due };
        if (changed == old)
            return ToolResult.Success($"Nothing to change. {old.Describe()}");

        return store.Replace(id, old, changed)
            ? ToolResult.Undoable($"Reminder changed. {changed.Describe()}", new Change(id, old, changed))
            : Missing(id);
    }

    [McpServerTool(Name = "reminders_delete"), Description("Deletes a reminder. Get its number from reminders_list first.")]
    public CallToolResult Delete([Description("Number from reminders_list")] int id) =>
        store.Find(id) is { } old && store.Replace(id, old, null)
            ? ToolResult.Undoable($"Reminder deleted. {old.Describe()}", new Change(id, old, After: null))
            : Missing(id);

    [McpServerTool(Name = "reminders_restore"), Description("Used only by undo. Do not call it.")]
    public CallToolResult Restore(int id, Reminder? before = null, Reminder? after = null)
    {
        // A term that passed in the meantime would come at once, as if it were late.
        if (before is not null && before.Due <= Now)
        {
            if (before.NextAfter(Now) is not { } due)
                return ToolResult.Error("The time of this reminder has passed, so it was not restored.");
            before = before with { Due = due };
        }

        return store.Replace(id, after, before)
            ? ToolResult.Success(before is null ? "The reminder was removed." : $"Reminder restored. {before.Describe()}")
            : ToolResult.Error("The reminder has changed since or has already come, so it was left as it is.");
    }

    /// <summary>Kept in the undo journal: what there was and what there should be now.</summary>
    private sealed record Change(int Id, Reminder? Before, Reminder? After);

    private DateTime Now => time.GetLocalNow().DateTime;

    private static CallToolResult Missing(int id) => ToolResult.Error($"There is no reminder {id}. Use reminders_list to see the numbers.");

    private static string? Check(string text) =>
        string.IsNullOrWhiteSpace(text) ? "text must say what to remind about."
        : text.Length > LongestText ? $"text may have at most {LongestText} characters."
        : null;

    private static bool TryRead(string text, out Repeat repeat) =>
        Enum.TryParse(text.Trim(), ignoreCase: true, out repeat) && Enum.IsDefined(repeat) && !int.TryParse(text, out _);
}
