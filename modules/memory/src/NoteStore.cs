using System.Text.Json;
using ProjectV.ModuleSdk;

namespace ProjectV.Modules.Memory;

public sealed record Note(int Id, string Text, DateTimeOffset At);

/// <summary>Everything that the user asked to remember, in one file. Every change is written before the answer.</summary>
public sealed class NoteStore
{
    private const string File = "memory.json";
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    private sealed record Content(int LastId, List<Note> Notes);

    private readonly ModuleData _data;
    private readonly Lock _lock = new();
    private Content _content;

    public NoteStore(ModuleData data)
    {
        _data = data;
        _content = data.Read(File) is { } text ? JsonSerializer.Deserialize<Content>(text, Json)! : new(0, []);
    }

    /// <summary>In the order of numbers.</summary>
    public IReadOnlyList<Note> All { get { lock (_lock) return [.. _content.Notes.OrderBy(n => n.Id)]; } }

    public Note? Find(int id) { lock (_lock) return _content.Notes.Find(n => n.Id == id); }

    public Note Add(string text, DateTimeOffset at)
    {
        lock (_lock)
        {
            // A number is never used again, so an old "undo" cannot hit another note.
            var note = new Note(_content.LastId + 1, text, at);
            Save(new(note.Id, [.. _content.Notes, note]));
            return note;
        }
    }

    /// <summary>Puts <paramref name="next"/> in the place of <paramref name="current"/>. Null stands for "there is none".</summary>
    /// <returns>False when the note has changed in the meantime, and then nothing happens.</returns>
    public bool Replace(int id, Note? current, Note? next)
    {
        lock (_lock)
        {
            if (_content.Notes.Find(n => n.Id == id) != current)
                return false;
            Save(_content with { Notes = [.. _content.Notes.Where(n => n.Id != id), .. next is null ? (Note[])[] : [next]] });
            return true;
        }
    }

    private void Save(Content content)
    {
        _data.Write(File, JsonSerializer.Serialize(content, Json));
        _content = content;
    }
}
