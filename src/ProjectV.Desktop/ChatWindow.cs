using System.Text.Json;
using ProjectV.Client;

namespace ProjectV.Desktop;

/// <summary>The window with the conversation. Closing only hides it.</summary>
internal sealed class ChatWindow : WebWindow
{
    private readonly Assistant _assistant;
    private AssistantView? _view;

    public ChatWindow(Assistant assistant) : base("window.html", seeThrough: false)
    {
        _assistant = assistant;
        Text = "V";
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(0x19, 0x14, 0x30); // until the page is drawn
        ClientSize = new Size(Scaled(900), Scaled(640));
        MinimumSize = new Size(Scaled(640), Scaled(420));
    }

    /// <param name="draft">Goes to the field for typing.</param>
    public void Open(string? draft)
    {
        Show();
        if (WindowState == FormWindowState.Minimized)
            WindowState = FormWindowState.Normal;
        Activate();
        FocusPage();
        Send(new { kind = "show", draft });
    }

    public void Draw(AssistantView view)
    {
        _view = view;
        Send(new { kind = "view", view });
    }

    /// <summary>During a game the background stands still.</summary>
    public void SetQuiet(bool quiet) => Send(new { kind = "quiet", quiet });

    protected override void OnReady()
    {
        if (_view is not null)
            Draw(_view);
    }

    protected override async Task<object?> AskedAsync(string what, JsonElement details) => what switch
    {
        "earlier" => await _assistant.EarlierAsync(
            details.TryGetProperty("before", out var before) ? before.GetInt64() : null,
            details.TryGetProperty("search", out var search) ? search.GetString() : null),
        "commands" => await _assistant.CommandsAsync(),
        "typing" => await _assistant.TypingAsync(),
        "recent" => await _assistant.RecentAsync(),
        "undo" => await _assistant.UndoAsync(details.GetProperty("action").GetString()!),
        "upcoming" => await _assistant.AskAsync(HttpMethod.Get, "/upcoming"),
        "journal" => await _assistant.AskAsync(HttpMethod.Get, $"/actions?count={details.GetProperty("count").GetInt32()}&undoable={details.GetProperty("undoable").GetRawText()}"),
        "grants" => await _assistant.AskAsync(HttpMethod.Get, "/grants"),
        "revoke" => await _assistant.AskAsync(HttpMethod.Delete, $"/grants/{details.GetProperty("id").GetString()}"),
        "modules" => await _assistant.AskAsync(HttpMethod.Get, "/modules"),
        "storage" => await _assistant.AskAsync(HttpMethod.Get, "/chat/storage"),
        "limit" => await _assistant.AskAsync(HttpMethod.Put, "/chat/storage", new { limit = details.GetProperty("limit").GetInt64() }),
        "card" => await _assistant.AskAsync(HttpMethod.Get, "/card"),
        "release" => await _assistant.AskAsync(HttpMethod.Post, "/card/release"),
        "helpPrograms" => HelpPrograms.Known,
        "startProgram" => HelpPrograms.Start(details.GetProperty("problem").GetString()!),
        "disk" => new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)!) is var disk ? new { name = disk.Name.TrimEnd('\\'), free = disk.AvailableFreeSpace } : null,
        _ => await base.AskedAsync(what, details),
    };

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Dismiss();
        }
        base.OnFormClosing(e);
    }
}
