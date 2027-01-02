using System.Runtime.InteropServices;
using System.Text.Json;
using ProjectV.Client;

namespace ProjectV.Desktop;

/// <summary>The window with the conversation. Closing only hides it.</summary>
internal sealed class ChatWindow : WebWindow
{
    private const int CalculateSizeMessage = 0x0083;

    private readonly Assistant _assistant;
    private readonly Backups _backups;
    private AssistantView? _view;

    public ChatWindow(Assistant assistant, Backups backups) : base("window.html", seeThrough: false)
    {
        (_assistant, _backups) = (assistant, backups);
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
            ShowWindow(Handle, 9); // as it was before, also maximized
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

    // The page draws the frame. Windows still has the style of a usual window, so the shadow, snapping and animations stay.
    protected override void WndProc(ref Message m)
    {
        if (m.Msg != CalculateSizeMessage || m.WParam == 0)
        {
            base.WndProc(ref m);
            return;
        }
        // The first rectangle is the window before and its content after the call. Only the upper part of the frame goes to the page.
        var top = Marshal.ReadInt32(m.LParam, 4);
        base.WndProc(ref m);
        // A maximized window is bigger than the screen by the width of its edge.
        Marshal.WriteInt32(m.LParam, 4, IsZoomed(Handle) ? top + GetSystemMetricsForDpi(33, DeviceDpi) + GetSystemMetricsForDpi(92, DeviceDpi) : top);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        SetWindowPos(Handle, 0, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0004 | 0x0010 | 0x0020); // only calculates the frame again
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        SendFrame();
    }

    protected override void OnFrame(string action)
    {
        switch (action)
        {
            case "minimize":
                WindowState = FormWindowState.Minimized;
                break;
            case "maximize":
                WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
                break;
            case "stretch":
                // Windows keeps the thread until the button of the mouse goes up, so not inside a message from the page.
                BeginInvoke(() =>
                {
                    ReleaseCapture();
                    SendMessage(Handle, 0x00A1, 12, 0); // the left button was pressed on the upper edge
                });
                break;
        }
    }

    private void SendFrame() => Send(new { kind = "frame", maximized = WindowState == FormWindowState.Maximized });

    protected override void OnReady()
    {
        SendFrame();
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
        "facts" => await _assistant.AskAsync(HttpMethod.Get, "/facts"),
        "forget" => await _assistant.AskAsync(HttpMethod.Delete, $"/facts/{details.GetProperty("module").GetString()}/{details.GetProperty("id").GetInt32()}"),
        "hints" => await _assistant.AskAsync(HttpMethod.Get, "/hints"),
        "setHints" => await _assistant.AskAsync(HttpMethod.Put, "/hints", new { on = details.GetProperty("on").GetBoolean() }),
        "modules" => await _assistant.AskAsync(HttpMethod.Get, "/modules"),
        "switchModule" => await _assistant.AskAsync(HttpMethod.Put, $"/modules/{details.GetProperty("name").GetString()}", new { on = details.GetProperty("on").GetBoolean() }),
        "routines" => await _assistant.AskAsync(HttpMethod.Get, "/routines"),
        "routineSteps" => await _assistant.AskAsync(HttpMethod.Get, "/routines/steps"),
        "saveRoutine" => details.GetProperty("id").GetString() is { } id
            ? await _assistant.AskAsync(HttpMethod.Put, $"/routines/{id}", details.GetProperty("draft"))
            : await _assistant.AskAsync(HttpMethod.Post, "/routines", details.GetProperty("draft")),
        "deleteRoutine" => await _assistant.AskAsync(HttpMethod.Delete, $"/routines/{details.GetProperty("id").GetString()}"),
        "storage" => await _assistant.AskAsync(HttpMethod.Get, "/chat/storage"),
        "limit" => await _assistant.AskAsync(HttpMethod.Put, "/chat/storage", new { limit = details.GetProperty("limit").GetInt64() }),
        "card" => await _assistant.AskAsync(HttpMethod.Get, "/card"),
        "release" => await _assistant.AskAsync(HttpMethod.Post, "/card/release"),
        "lean" => await _assistant.AskAsync(HttpMethod.Post, "/card/lean"),
        "endHold" => await _assistant.AskAsync(HttpMethod.Delete, "/card/hold"),
        "backup" => _backups.State,
        "backupFolder" => await ChooseFolderAsync(),
        "backupOff" => ChooseFolder(null),
        "backupNow" => new { problem = await _backups.SaveAsync(default), state = _backups.State },
        "restore" => await RestoreAsync(details.GetProperty("name").GetString()!),
        "helpPrograms" => new { known = HelpPrograms.Known, starting = HelpPrograms.DockerStarting },
        "startup" => Installation.Exists ? new { on = Installation.StartsWithWindows } : null,
        "setStartup" => new { on = Installation.StartsWithWindows = details.GetProperty("on").GetBoolean() },
        "startProgram" => HelpPrograms.Start(details.GetProperty("problem").GetString()!),
        "disk" => new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)!) is var disk ? new { name = disk.Name.TrimEnd('\\'), free = disk.AvailableFreeSpace } : null,
        _ => await base.AskedAsync(what, details),
    };

    private BackupState ChooseFolder(string? folder)
    {
        _backups.Choose(folder);
        return _backups.State;
    }

    /// <returns>Null when the user has closed the window of Windows without a choice.</returns>
    private Task<BackupState?> ChooseFolderAsync()
    {
        var chosen = new TaskCompletionSource<BackupState?>();
        // The page must not wait inside its own message until this window is closed.
        BeginInvoke(() =>
        {
            using var dialog = new FolderBrowserDialog { Description = "Folder na kopie zapasowe V", UseDescriptionForTitle = true, InitialDirectory = _backups.State.Folder ?? "" };
            chosen.SetResult(dialog.ShowDialog(this) == DialogResult.OK ? ChooseFolder(dialog.SelectedPath) : null);
        });
        return chosen.Task;
    }

    private async Task<object> RestoreAsync(string name)
    {
        var problem = await _backups.RestoreAsync(name, default);
        if (problem is null)
            _assistant.Forget();
        return new { problem };
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Dismiss();
        }
        base.OnFormClosing(e);
    }

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(nint window, int command);

    [DllImport("user32.dll")]
    private static extern bool IsZoomed(nint window);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetricsForDpi(int index, int dpi);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern nint SendMessage(nint window, int message, nint wParam, nint lParam);
}
