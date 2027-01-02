using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Web.WebView2.Core;
using ProjectV.Client;

namespace ProjectV.Desktop;

/// <summary>A window whose whole content is one page from ProjectV.Web. The page and the window talk only with messages.</summary>
internal abstract class WebWindow(string page, bool seeThrough) : Form
{
    // The ending .example never goes to the network, and the files come from the folder of the program.
    private const string Host = "v.example";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private readonly TaskCompletionSource _ready = new();
    private CoreWebView2Controller? _controller;

    public event Action<string>? Command;
    public event Action<string, ConsentAnswer>? Answered;
    /// <summary>With the text that the user has not finished, if any.</summary>
    public event Action<string?>? WindowWanted;
    public event Action? StopWanted;
    public event Action<bool>? PauseWanted;

    /// <summary>Number of a waiting command and its new place. Null removes it.</summary>
    public event Action<long, int?>? MoveWanted;

    /// <summary>Undo everything that was done for one answer.</summary>
    public event Action<string>? UndoWanted;

    /// <summary>The user closed a notice, with the number of the button or null.</summary>
    public event Action<string, int?>? NoticeClosed;

    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;
            if (seeThrough)
                parameters.ExStyle |= 0x00200000 | 0x00000080; // WS_EX_NOREDIRECTIONBITMAP: only the page is visible; WS_EX_TOOLWINDOW: not in Alt + Tab
            return parameters;
        }
    }

    /// <summary>Loads the page while the window is hidden, so that it can appear at once.</summary>
    public async Task LoadAsync(CoreWebView2Environment browser)
    {
        _controller = await browser.CreateCoreWebView2ControllerAsync(Handle);
        if (seeThrough)
            _controller.DefaultBackgroundColor = Color.Transparent;
        _controller.Bounds = new Rectangle(Point.Empty, ClientSize);

        var web = _controller.CoreWebView2;
        web.Settings.AreDefaultContextMenusEnabled = false;
        web.Settings.AreBrowserAcceleratorKeysEnabled = false;
        web.Settings.IsZoomControlEnabled = false;
        web.Settings.IsStatusBarEnabled = false;
        web.Settings.IsGeneralAutofillEnabled = false;
        web.Settings.IsNonClientRegionSupportEnabled = true; // app-region: the page says which part moves the window
        web.SetVirtualHostNameToFolderMapping(Host, Path.Combine(AppContext.BaseDirectory, "web"), CoreWebView2HostResourceAccessKind.Deny);
        web.NavigationStarting += (_, e) => e.Cancel = new Uri(e.Uri).Host != Host;
        web.NewWindowRequested += (_, e) => e.Handled = true;
        web.ProcessFailed += (_, e) =>
        {
            // The page alone can be loaded again. The end of the whole browser is handled by DesktopApp.
            if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited)
                web.Reload();
        };
        web.WebMessageReceived += (_, e) => Receive(JsonDocument.Parse(e.WebMessageAsJson).RootElement);
        web.Navigate($"https://{Host}/{page}");
        await _ready.Task.WaitAsync(TimeSpan.FromSeconds(30));
        _controller.IsVisible = Seen;
    }

    /// <summary>Hides the window. Nothing that V does stops.</summary>
    public virtual void Dismiss()
    {
        if (!Visible)
            return;
        Send(new { kind = "hidden" });
        Hide();
    }

    /// <summary>Called after every loading of the page, also after its failure.</summary>
    protected virtual void OnReady()
    {
    }

    /// <summary>The page has drawn its content and knows how high it is.</summary>
    protected virtual void OnContentSize(int height)
    {
    }

    /// <summary>A button or an edge of the frame that the page draws.</summary>
    protected virtual void OnFrame(string action)
    {
    }

    /// <summary>The mouse moves the window by something on the page. At the start the page says how far from the upper edge it was pressed.</summary>
    protected virtual void OnDrag(int? grabbed)
    {
    }

    /// <summary>The page remembers this place from before. Null for the usual one.</summary>
    protected virtual void OnPlace(double? y)
    {
    }

    /// <summary>The page needs some data.</summary>
    protected virtual Task<object?> AskedAsync(string what, JsonElement details) => throw new NotSupportedException(what);

    private async void Tell(JsonElement message)
    {
        // The exception of a page that asks for something unknown should be seen during work on it.
        var value = await AskedAsync(message.GetProperty("what").GetString()!, message.GetProperty("details"));
        if (!IsDisposed)
            Send(new { kind = "told", id = message.GetProperty("id").GetInt32(), value });
    }

    protected void Send(object message) => _controller?.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(message, Json));

    protected void FocusPage() => _controller?.MoveFocus(CoreWebView2MoveFocusReason.Programmatic);

    /// <summary>Sizes in the code are for 100% scale.</summary>
    protected int Scaled(int size) => size * DeviceDpi / 96;

    private bool Seen => Visible && WindowState != FormWindowState.Minimized;

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        FitPage(); // the size could have changed while the window was hidden, e.g. on a screen with another scale
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        FitPage();
    }

    private void FitPage()
    {
        if (_controller is null)
            return;
        if (Seen)
            _controller.Bounds = new Rectangle(Point.Empty, ClientSize);
        _controller.IsVisible = Seen; // a hidden page does not draw and does not use the graphics card
    }

    protected override void OnMove(EventArgs e)
    {
        base.OnMove(e);
        _controller?.NotifyParentWindowPositionChanged();
    }

    private void Receive(JsonElement message)
    {
        string Text(string name) => message.GetProperty(name).GetString()!;
        switch (Text("kind"))
        {
            case "ready":
                OnReady();
                _ready.TrySetResult();
                break;
            case "size":
                OnContentSize(message.GetProperty("height").GetInt32());
                break;
            case "command":
                Command?.Invoke(Text("text"));
                break;
            case "answer":
                Answered?.Invoke(Text("actionId"), Enum.Parse<ConsentAnswer>(Text("answer"), ignoreCase: true));
                break;
            case "notice":
                NoticeClosed?.Invoke(Text("id"), message.GetProperty("action") is { ValueKind: JsonValueKind.Number } action ? action.GetInt32() : null);
                break;
            case "ask":
                Tell(message);
                break;
            case "stop":
                StopWanted?.Invoke();
                break;
            case "pause":
                PauseWanted?.Invoke(message.GetProperty("pause").GetBoolean());
                break;
            case "move":
                MoveWanted?.Invoke(message.GetProperty("number").GetInt64(), message.GetProperty("place") is { ValueKind: JsonValueKind.Number } place ? place.GetInt32() : null);
                break;
            case "undo":
                UndoWanted?.Invoke(Text("group"));
                break;
            case "window":
                WindowWanted?.Invoke(message.TryGetProperty("draft", out var draft) ? draft.GetString() : null);
                break;
            case "frame":
                OnFrame(Text("do"));
                break;
            case "drag":
                OnDrag(message.TryGetProperty("grabbed", out var grabbed) ? grabbed.GetInt32() : null);
                break;
            case "place":
                OnPlace(message.TryGetProperty("y", out var y) && y.ValueKind == JsonValueKind.Number ? y.GetDouble() : null);
                break;
            case "hide":
                Dismiss();
                break;
        }
    }
}
