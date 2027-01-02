using System.Text.Json;
using System.Text.Json.Serialization;
using ProjectV.ModuleSdk;

namespace ProjectV.Modules.Reminders;

/// <summary>All reminders that are still to come, in one file. Every change is written before the answer.</summary>
public sealed class ReminderStore
{
    private const string File = "reminders.json";
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    private sealed record Content(int LastId, List<Reminder> Reminders);

    private readonly ModuleData _data;
    private readonly Lock _lock = new();
    private Content _content;

    public ReminderStore(ModuleData data)
    {
        _data = data;
        _content = data.Read(File) is { } text ? JsonSerializer.Deserialize<Content>(text, Json)! : new(0, []);
    }

    /// <summary>The nearest first.</summary>
    public IReadOnlyList<Reminder> All { get { lock (_lock) return [.. _content.Reminders.OrderBy(r => r.Due)]; } }

    public Reminder? Find(int id) { lock (_lock) return _content.Reminders.Find(r => r.Id == id); }

    public Reminder Add(string text, DateTime due, Repeat repeat)
    {
        lock (_lock)
        {
            // A number is never used again, so an old "undo" cannot hit another reminder.
            var id = _content.LastId + 1;
            var reminder = new Reminder(id, text, due, due, repeat);
            reminder = reminder with { Due = reminder.NextAfter(due.AddTicks(-1))!.Value }; // a weekend is skipped
            Save(new(id, [.. _content.Reminders, reminder]));
            return reminder;
        }
    }

    /// <summary>Puts <paramref name="next"/> in the place of <paramref name="current"/>. Null stands for "there is none".</summary>
    /// <returns>False when the reminder has changed in the meantime, and then nothing happens.</returns>
    public bool Replace(int id, Reminder? current, Reminder? next)
    {
        lock (_lock)
        {
            if (_content.Reminders.Find(r => r.Id == id) != current)
                return false;
            Save(_content with { Reminders = [.. _content.Reminders.Where(r => r.Id != id), .. next is null ? (Reminder[])[] : [next]] });
            return true;
        }
    }

    private void Save(Content content)
    {
        _data.Write(File, JsonSerializer.Serialize(content, Json));
        _content = content;
    }
}
