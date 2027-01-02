using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ProjectV.Contracts;
using ProjectV.ModuleSdk;

namespace ProjectV.Modules.Memory;

[McpServerToolType]
public sealed class MemoryTools(NoteStore store, TimeProvider time)
{
    public const int LongestText = 1000;
    public const int MostNotes = 1000;
    public const int LongestAtHand = 200; // longer ones are found when they are needed
    public const int RoomAtHand = 2000; // all of them together, because the model reads them with every message
    private const int MostFound = 10;

    private const string TextHelp = "One fact as a full sentence in the user's language that is clear without the conversation, e.g. Pies użytkownika wabi się Reks.";

    [McpServerTool(Name = "memory_list"), Description("Lists everything that the user asked to remember, with numbers. Use it when the user asks what you know or remember about them.")]
    public CallToolResult List()
    {
        var all = store.All;
        var left = RoomAtHand;
        // The newest ones first, because they matter more often. Once there is no room, older ones do not jump the queue.
        var atHand = all.Reverse().Where(n => n.Text.Length <= LongestAtHand).TakeWhile(n => (left -= n.Text.Length) >= 0).Select(n => n.Id).ToHashSet();
        return ToolResult.WithFacts(all.Count == 0 ? "Nothing is remembered yet." : Describe(all), all.Select(n => new Fact(n.Id, n.Text, n.At, atHand.Contains(n.Id))));
    }

    [McpServerTool(Name = "memory_find"), Description("Looks through remembered facts that you were told are not shown to you. When nothing says that there are more of them, you already see all, so do not call it.")]
    public CallToolResult Find([Description("A few words, e.g. rozmiar buta")] string query)
    {
        var found = store.All.Select(n => (Note: n, Common: Words.Common(query, n.Text))).Where(x => x.Common > 0)
            .OrderByDescending(x => x.Common).ThenByDescending(x => x.Note.Id).Take(MostFound).Select(x => x.Note).ToList();
        return ToolResult.Success(found.Count == 0 ? "Nothing fits. memory_list shows everything." : Describe(found));
    }

    [McpServerTool(Name = "memory_add"), Description(
        "Remembers a fact about the user or their life for all later conversations. Call it only when the user asks you to remember it or agrees to your suggestion. " +
        "When the user only mentions a lasting fact about themselves, you may ask in one sentence if you should remember it. Never for passwords, PINs or card numbers.")]
    public CallToolResult Add([Description(TextHelp)] string text)
    {
        if (Check(text) is { } wrong)
            return ToolResult.Error(wrong);
        text = text.Trim();
        var all = store.All;
        if (all.FirstOrDefault(n => Words.Simplify(n.Text) == Words.Simplify(text)) is { } same)
            return ToolResult.Success($"Already remembered. {Describe([same])}");
        if (all.Count >= MostNotes)
            return ToolResult.Error($"There is no more room: {MostNotes} facts are remembered. The user has to delete some first.");

        var added = store.Add(text, time.GetUtcNow());
        return ToolResult.Undoable($"Remembered. {Describe([added])}", new Change(added.Id, Before: null, After: added));
    }

    [McpServerTool(Name = "memory_change"), Description("Replaces a remembered fact that is no longer true, e.g. after the user has moved. Use it instead of adding a second one.")]
    public CallToolResult ChangeOne([Description("Number of the fact")] int id, [Description(TextHelp)] string text)
    {
        if (store.Find(id) is not { } old)
            return Missing(id);
        if (Check(text) is { } wrong)
            return ToolResult.Error(wrong);
        if (old.Text == text.Trim())
            return ToolResult.Success($"Nothing to change. {Describe([old])}");

        var changed = old with { Text = text.Trim(), At = time.GetUtcNow() };
        return store.Replace(id, old, changed)
            ? ToolResult.Undoable($"Changed. {Describe([changed])}", new Change(id, old, changed))
            : Missing(id);
    }

    [McpServerTool(Name = "memory_delete"), Description("Forgets one remembered fact. To forget several, call it for each of them.")]
    public CallToolResult Delete([Description("Number of the fact")] int id) =>
        store.Find(id) is { } old && store.Replace(id, old, null)
            ? ToolResult.Undoable($"Forgotten. {Describe([old])}", new Change(id, old, After: null))
            : Missing(id);

    [McpServerTool(Name = "memory_restore"), Description("Used only by undo. Do not call it.")]
    public CallToolResult Restore(int id, Note? before = null, Note? after = null) =>
        store.Replace(id, after, before)
            ? ToolResult.Success(before is null ? "The fact was removed." : $"Restored. {Describe([before])}")
            : ToolResult.Error("This fact has changed since, so it was left as it is.");

    /// <summary>Kept in the undo journal: what there was and what there should be now.</summary>
    private sealed record Change(int Id, Note? Before, Note? After);

    private static string Describe(IEnumerable<Note> notes) => string.Join('\n', notes.Select(n => $"{n.Id}: {n.Text}"));

    private static CallToolResult Missing(int id) => ToolResult.Error($"There is no fact {id}. Use memory_list to see the numbers.");

    private static string? Check(string text) =>
        string.IsNullOrWhiteSpace(text) ? "text must say what to remember."
        : text.Trim().Length > LongestText ? $"text may have at most {LongestText} characters."
        : null;
}
