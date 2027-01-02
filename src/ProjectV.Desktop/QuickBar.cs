using System.Runtime.InteropServices;
using System.Text.Json;
using ProjectV.Client;
using ChatQuestion = ProjectV.Contracts.ChatQuestion; // the whole namespace also has a Message, like Windows Forms

namespace ProjectV.Desktop;

/// <summary>The bar under Win + Alt + V. Only for typing: the answer comes as a notification.</summary>
internal sealed class QuickBar : WebWindow
{
    private const int HotKeyMessage = 0x0312, HotKeyId = 1;

    private readonly Assistant _assistant;
    private ChatQuestion? _question;
    private double? _place; // part of the height that the window can use; null for the usual place
    private int _grabbed; // from the mouse to the upper edge

    public QuickBar(Assistant assistant) : base("bar.html", seeThrough: true)
    {
        _assistant = assistant;
        Text = "V: szybki pasek";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        Place(Screen.PrimaryScreen!);
    }

    /// <returns>False when another program has this shortcut.</returns>
    public bool RegisterShortcut() => RegisterHotKey(Handle, HotKeyId, 0x0001 | 0x0008 | 0x4000, 'V'); // Alt, Win, no repeat

    public void Open()
    {
        Place(Screen.FromPoint(Cursor.Position)); // the screen in use
        Show();
        Activate();
        FocusPage();
        Send(new { kind = "show", held = GetAsyncKeyState(0x0D) < 0 }); // Enter
    }

    /// <summary>Enter in the empty bar agrees to this question. Null when nothing waits.</summary>
    public void SetQuestion(ChatQuestion? question)
    {
        if (question?.ActionId == _question?.ActionId)
            return;
        _question = question;
        OnReady();
    }

    protected override void OnReady() => Send(new { kind = "question", question = _question });

    protected override async Task<object?> AskedAsync(string what, JsonElement details) =>
        what switch
        {
            "typing" => await _assistant.TypingAsync(),
            "place" => _place,
            _ => await base.AskedAsync(what, details),
        };

    protected override void OnPlace(double? y)
    {
        _place = y;
        Place(Screen.FromHandle(Handle));
    }

    /// <summary>Only up and down. The window is as wide as the screen, and the page moves the bar in it to the sides.</summary>
    protected override void OnDrag(bool start)
    {
        if (!Visible)
            return;
        if (start)
            _grabbed = Cursor.Position.Y - Top;
        var area = Screen.FromHandle(Handle).WorkingArea;
        var free = Math.Max(area.Height - Height, 1);
        var top = Math.Clamp(Cursor.Position.Y - _grabbed - area.Top, 0, free);
        Top = area.Top + top;
        _place = (double)top / free;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == HotKeyMessage)
        {
            if (Visible)
                Dismiss();
            else
                Open();
        }
        base.WndProc(ref m);
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        Dismiss();
    }

    /// <summary>The size depends on the scale of the screen, which is known only after the window is there.</summary>
    private void Place(Screen screen)
    {
        var area = screen.WorkingArea;
        Bounds = new Rectangle(area.Left, area.Top + area.Height / 4, area.Width, Height);
        var height = Scaled(86);
        var top = _place is { } place ? (int)Math.Round(Math.Clamp(place, 0, 1) * Math.Max(area.Height - height, 0)) : area.Height / 4;
        Bounds = new Rectangle(area.Left, area.Top + top, area.Width, height);
    }

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);
}
